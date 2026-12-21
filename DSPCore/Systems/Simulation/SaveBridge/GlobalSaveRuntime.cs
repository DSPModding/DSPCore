using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;

namespace DSPCore;

internal static class GlobalSaveRuntime
{
    private const int SaveFileVersion = 1;
    private const string RelativePath = "DSPCore/GlobalSaves.dspcore";
    private static readonly Encoding Utf8 = new UTF8Encoding();
    private static readonly Dictionary<string, byte[]> Blocks = new(StringComparer.Ordinal);
    private static bool loaded;
    private static bool loadFailed;
    private static readonly HashSet<string> FailedImports = new(StringComparer.Ordinal);

    private static int importDepth;
    private static bool saveRequested;
    private static bool saving;
    private static int ownerThread;

    internal static void CheckThread()
    {
        int thread = System.Threading.Volatile.Read(ref ownerThread);
        if (thread != 0 && thread != Environment.CurrentManagedThreadId)
            throw new InvalidOperationException("Global save operations must run on the game thread.");
    }

    public static void Initialize()
    {
        System.Threading.Interlocked.CompareExchange(ref ownerThread, Environment.CurrentManagedThreadId, 0);
        CheckThread();
        if (importDepth != 0 || saving) return;
        importDepth++;
        try
        {
            Load();
            foreach (var registration in OrderedRegistrations())
            {
                if (DspCore.GlobalSaves.IsCurrent(registration)) ImportOrInitialize(registration);
            }
        }
        finally { FinishImport(); }
    }

    internal static void BindIfReady(SaveRegistration registration)
    {
        if (!loaded) return;
        importDepth++;
        try { ImportOrInitialize(registration); }
        finally { FinishImport(); }
    }

    private static void FinishImport()
    {
        if (--importDepth != 0 || !saveRequested) return;
        saveRequested = false;
        Save();
    }

    public static void Save()
    {
        CheckThread();
        if (!loaded || loadFailed || saving) return;
        if (importDepth != 0)
        {
            saveRequested = true;
            return;
        }
        saving = true;
        try { SaveLoadedBlocks(); }
        finally { saving = false; }
    }

    private static void SaveLoadedBlocks()
    {
        var registrations = OrderedRegistrations().ToArray();
        var path = GetPath();
        try
        {
            // Keep file-only blocks and the last good value when a handler fails to export.
            var writtenBlocks = new Dictionary<string, byte[]>(Blocks, StringComparer.Ordinal);
            foreach (var registration in registrations)
            {
                if (!DspCore.GlobalSaves.IsCurrent(registration) || FailedImports.Contains(registration.ModGuid)) continue;
                try
                {
                    using var buffer = new MemoryStream();
                    using (var blockWriter = new BinaryWriter(buffer, Utf8, true))
                    {
                        registration.Handler.Export(blockWriter);
                    }

                    if (DspCore.GlobalSaves.IsCurrent(registration)) writtenBlocks[registration.ModGuid] = buffer.ToArray();
                }
                catch (Exception ex)
                {
                    DspCore.Errors.ReportException(registration.ModGuid, ex);
                    DspCore.Logger?.LogError($"{registration.ModGuid} global save export failed: {ex}");
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            SaveRuntime.WriteAtomically(path, stream =>
            {
                using var writer = new BinaryWriter(stream, Utf8, true);
                writer.Write('D');
                writer.Write('S');
                writer.Write('P');
                writer.Write('G');
                writer.Write(SaveFileVersion);
                writer.Write(writtenBlocks.Count);
                foreach (var block in writtenBlocks.OrderBy(item => item.Key, StringComparer.Ordinal))
                {
                    writer.Write(block.Key);
                    writer.Write(block.Value.Length);
                    writer.Write(block.Value);
                }
            });

            Blocks.Clear();
            foreach (var block in writtenBlocks)
            {
                Blocks[block.Key] = block.Value;
            }
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException("DSPCore.GlobalSaveRuntime", ex);
            DspCore.Logger?.LogError($"DSPCore global save failed: {ex}");
        }
    }

    public static GlobalSaveOverview CreateOverview()
    {
        CheckThread();
        var registered = OrderedRegistrations()
            .Select(registration =>
            {
                Blocks.TryGetValue(registration.ModGuid, out var data);
                return new GlobalSaveBlockSnapshot(
                    registration.ModGuid,
                    IsRegistered: true,
                    IsLoadedFromFile: data != null,
                    ByteCount: data?.Length ?? 0);
            })
            .ToList();

        var registeredIds = new HashSet<string>(registered.Select(item => item.ModGuid), StringComparer.Ordinal);
        foreach (var block in Blocks.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            if (registeredIds.Contains(block.Key))
            {
                continue;
            }

            registered.Add(new GlobalSaveBlockSnapshot(
                block.Key,
                IsRegistered: false,
                IsLoadedFromFile: true,
                ByteCount: block.Value.Length));
        }

        return new GlobalSaveOverview(
            GetPath(),
            loaded,
            registered.Count(item => item.IsRegistered),
            Blocks.Count,
            registered);
    }

    private static void Load()
    {
        loaded = true;
        loadFailed = false;
        FailedImports.Clear();
        Blocks.Clear();
        var path = GetPath();
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var reader = new BinaryReader(stream, Utf8, true);
            if (reader.ReadChar() != 'D' || reader.ReadChar() != 'S' || reader.ReadChar() != 'P' || reader.ReadChar() != 'G')
            {
                throw new InvalidDataException("DSPCore global save header is invalid.");
            }

            var version = reader.ReadInt32();
            if (version != SaveFileVersion)
            {
                throw new InvalidDataException($"Unsupported DSPCore global save version {version}.");
            }

            var count = reader.ReadInt32();
            if (count < 0) throw new InvalidDataException("Negative global save block count.");
            for (var i = 0; i < count; i++)
            {
                var modGuid = reader.ReadString();
                Blocks.Add(modGuid, SaveBlockFormat.ReadPayload(reader));
            }
            if (stream.Position != stream.Length) throw new InvalidDataException("Unexpected trailing global save data.");
        }
        catch (Exception ex)
        {
            loadFailed = true;
            DspCore.Errors.ReportException("DSPCore.GlobalSaveRuntime", ex);
            DspCore.Logger?.LogError($"DSPCore global save load failed. Keeping the original file. {ex}");
            Blocks.Clear();
        }
    }

    private static void ImportOrInitialize(SaveRegistration registration)
    {
        if (!Blocks.TryGetValue(registration.ModGuid, out var data))
        {
            SafeInitialize(registration);
            return;
        }

        try
        {
            using var stream = new MemoryStream(data);
            using var reader = new BinaryReader(stream, Utf8);
            registration.Handler.Import(reader);
            if (DspCore.GlobalSaves.IsCurrent(registration)) FailedImports.Remove(registration.ModGuid);
        }
        catch (Exception ex)
        {
            if (DspCore.GlobalSaves.IsCurrent(registration)) FailedImports.Add(registration.ModGuid);
            DspCore.Errors.ReportException(registration.ModGuid, ex);
            DspCore.Logger?.LogError($"{registration.ModGuid} global save import failed: {ex}");
            SafeInitialize(registration);
        }
    }

    private static void SafeInitialize(SaveRegistration registration)
    {
        try
        {
            registration.Handler.IntoOtherSave();
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(registration.ModGuid, ex);
            DspCore.Logger?.LogError($"{registration.ModGuid} global save initialize failed: {ex}");
        }
    }

    private static IEnumerable<SaveRegistration> OrderedRegistrations()
    {
        return DspCore.GlobalSaves.GetAll().OrderBy(item => item.ModGuid, StringComparer.Ordinal);
    }

    private static string GetPath()
    {
        return Path.Combine(Paths.ConfigPath, RelativePath);
    }
}

internal sealed record GlobalSaveOverview(
    string Path,
    bool IsLoaded,
    int RegisteredCount,
    int FileBlockCount,
    IReadOnlyList<GlobalSaveBlockSnapshot> Blocks);

internal sealed record GlobalSaveBlockSnapshot(
    string ModGuid,
    bool IsRegistered,
    bool IsLoadedFromFile,
    int ByteCount);
