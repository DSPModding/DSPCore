using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;

namespace DSPCore;

internal interface IOptionalSaveHandler : ICoreSaveHandler
{
    bool HasData { get; }
}

internal static class SaveRuntime
{
    private const int SaveFileVersion = 1;
    private const string SaveExt = ".dspcore";
    private const string LegacySaveExt = ".moddsv";
    internal const int MaxModGuidBytes = 1024;
    private static readonly Encoding Utf8 = new UTF8Encoding();
    private static FileStream? currentLoadStream;
    private static readonly Dictionary<string, SaveEntry> SaveEntries = new(StringComparer.Ordinal);
    private static long headerEnd;
    private static readonly Dictionary<string, byte[]> PendingLegacyBlocks = new(StringComparer.Ordinal);

    public static void OnNewGame()
    {
        CloseLoadStream();
        Lifecycle.RaiseNewGame();
        foreach (var registration in OrderedRegistrations())
        {
            if (Multiplayer.IsClient && MultiplayerRuntime.ShouldSkipIntoOtherSaveOnClient(registration.ModGuid))
            {
                continue;
            }

            SafeIntoOtherSave(registration);
        }

        if (Multiplayer.IsClient)
        {
            MultiplayerRuntime.FlushPendingJoinStates();
        }
        else
        {
            MultiplayerRuntime.ClearJoinStates();
        }

        RefreshSimulationModifiers();
    }

    public static void OnSave(string saveName)
    {
        var registrations = OrderedRegistrations().Where(r => r.Handler is not IOptionalSaveHandler optional || optional.HasData).ToArray();
        if (registrations.Length == 0)
        {
            return;
        }

        var path = GetSavePath(saveName);
        try
        {
            WriteAtomically(path, stream => WriteSidecar(stream, registrations));
        }
        catch (Exception ex)
        {
            ReportFileError($"save {saveName}", ex);
        }
    }

    internal static void WriteAtomically(string path, Action<FileStream> write)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(stream);
                stream.Flush(true);
            }

            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static void WriteSidecar(FileStream stream, SaveRegistration[] registrations)
    {
        using var writer = new BinaryWriter(stream, Utf8, true);
        writer.Write('D');
        writer.Write('S');
        writer.Write('P');
        writer.Write('C');
        writer.Write(SaveFileVersion);
        writer.Write(registrations.Length);

        var headerPositions = new long[registrations.Length];
        for (var i = 0; i < registrations.Length; i++)
        {
            writer.Write(registrations[i].ModGuid);
            headerPositions[i] = stream.Position;
            writer.Write(0L);
            writer.Write(0L);
        }

        using var buffer = new MemoryStream(4096);
        for (var i = 0; i < registrations.Length; i++)
        {
            var registration = registrations[i];
            try
            {
                buffer.SetLength(0);
                buffer.Position = 0;
                using var blockWriter = new BinaryWriter(buffer, Utf8, true);
                registration.Handler.Export(blockWriter);
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(registration.ModGuid, ex);
                DspCore.Logger?.LogError($"{registration.ModGuid} save export failed: {ex}");
                // Zero offsets mean missing. Successful empty exports still have a valid offset.
                continue;
            }

            var begin = stream.Position;
            stream.Write(buffer.GetBuffer(), 0, (int)buffer.Length);
            var end = stream.Position;
            stream.Position = headerPositions[i];
            writer.Write(begin);
            writer.Write(end);
            stream.Position = end;
        }
    }

    // A lifecycle block contains records from many mods. Discard only the failed record.
    internal static byte[]? CaptureLifecycleRecord(string id, Action<BinaryWriter> export)
    {
        try
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream)) export(writer);
            return stream.ToArray();
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(id, ex);
            DspCore.Logger?.LogError($"{id} save export failed: {ex}");
            return null;
        }
    }

    private static void ReportFileError(string operation, Exception ex)
    {
        DspCore.Errors.ReportException("DSPCore.SaveRuntime", ex);
        DspCore.Logger?.LogError($"DSPCore sidecar {operation} failed: {ex}");
    }

    public static void OnAutoSave()
    {
        try
        {
            RotateAutoSave(GameSave.AutoSave2, GameSave.AutoSave3);
            RotateAutoSave(GameSave.AutoSave1, GameSave.AutoSave2);
            RotateAutoSave(GameSave.AutoSave0, GameSave.AutoSave1);
            RotateAutoSave(GameSave.AutoSaveTmp, GameSave.AutoSave0);
        }
        catch (Exception ex)
        {
            ReportFileError("autosave rotation", ex);
        }
    }

    public static bool OnPreLoad(string saveName)
    {
        CloseLoadStream();
        Exception? headerError = null;
        try
        {
            var path = GetSavePath(saveName);
            if (File.Exists(path))
            {
                currentLoadStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                LoadHeader(currentLoadStream);
            }
        }
        catch (Exception ex)
        {
            headerError = ex;
            CloseLoadStream();
            ReportFileError($"preload {saveName}", ex);
        }

        try
        {
            string path = GameSave.SavePath(saveName);
            var saved = ProtoIdSaveRuntime.ReadFooter(path);
            if (saved == null && headerError != null && File.Exists(path))
                throw new InvalidDataException("无法读取原型身份侧车。", headerError);
            ProtoIdSaveRuntime.Validate(saved ?? ReadIdentityBlock());
            ProtoIdRemapPlanner.Start();
            Lifecycle.RaiseBeforeLoad(saveName);
            try { if (headerError == null) PrepareLegacyBlocks(saveName); }
            catch (Exception ex) { ProtoIdRemapPlanner.InspectionFailed(ex); ReportFileError($"legacy preload {saveName}", ex); }
            ProtoIdSaveRuntime.Pending = ProtoIdRemapPlanner.Finish(ProtoIdSaveRuntime.Pending);
            ProtoIdLoadContext.Begin(ProtoIdSaveRuntime.Pending);
        }
        catch (Exception ex)
        {
            CloseLoadStream();
            string message = $"已阻止载入存档 {saveName}。{ex.Message}";
            DspCore.Logger?.LogError(message);
            DspCore.Diagnostics.Error("DSPCore", "proto.stableId.loadBlocked", message, saveName);
            return false;
        }

        CallImports(CoreLoadOrder.Preload);
        return true;
    }

    private static ProtoIdSnapshot? ReadIdentityBlock()
    {
        if (currentLoadStream == null || !SaveEntries.TryGetValue(ProtoIdSaveRuntime.BlockId, out var entry)) return null;
        if (entry.Begin < headerEnd || entry.End <= entry.Begin || entry.End > currentLoadStream.Length ||
            entry.End - entry.Begin > ProtoIdSnapshot.MaxBytes + sizeof(int)) throw new InvalidDataException("Invalid stable ID sidecar range.");
        currentLoadStream.Position = entry.Begin;
        var data = new byte[entry.End - entry.Begin];
        ReadExact(currentLoadStream, data, 0, data.Length);
        using var reader = new BinaryReader(new MemoryStream(data, false));
        return ProtoIdSaveRuntime.ReadSidecar(reader);
    }

    public static void OnPostLoad()
    {
        try
        {
            CallImports(CoreLoadOrder.Postload);
            ProtoIdLoadContext.Notify();
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException("DSPCore.SaveRuntime", ex);
            DspCore.Logger?.LogError($"DSPCore sidecar postload failed: {ex}");
        }
        finally
        {
            try { Lifecycle.RaiseAfterLoad(); RefreshSimulationModifiers(); }
            finally { CloseLoadStream(); }
        }
    }

    private static void RefreshSimulationModifiers()
    {
        Stacks.Refresh();
        Proliferators.Refresh();
    }

    public static void OnDeleteSave(string saveName)
    {
        try
        {
            File.Delete(GetSavePath(saveName));
            Lifecycle.RaiseSaveDeleted(saveName);
        }
        catch (Exception ex)
        {
            ReportFileError($"delete {saveName}", ex);
        }
    }

    private static IEnumerable<SaveRegistration> OrderedRegistrations()
    {
        return DspCore.Saves.GetAll().OrderBy(item => item.LoadOrder).ThenBy(item => item.ModGuid, StringComparer.Ordinal);
    }

    private static string GetSavePath(string saveName)
    {
        return Path.ChangeExtension(GameSave.SavePath(saveName), SaveExt);
    }

    private static string GetLegacySavePath(string saveName)
    {
        return Path.ChangeExtension(GameSave.SavePath(saveName), LegacySaveExt);
    }

    private static void RotateAutoSave(string fromName, string toName)
    {
        var from = GetSavePath(fromName);
        var to = GetSavePath(toName);
        File.Delete(to);
        if (File.Exists(from)) File.Move(from, to);
    }

    private static void LoadHeader(FileStream stream)
    {
        using var reader = new BinaryReader(stream, Utf8, true);
        if (reader.ReadChar() != 'D' || reader.ReadChar() != 'S' || reader.ReadChar() != 'P' || reader.ReadChar() != 'C')
        {
            throw new InvalidDataException("DSPCore sidecar save header is invalid.");
        }

        var version = reader.ReadInt32();
        if (version > SaveFileVersion)
        {
            DspCore.Logger?.LogWarning($"DSPCore sidecar save version {version} is newer than runtime version {SaveFileVersion}.");
        }

        var count = reader.ReadInt32();
        if (count < 0 || count > (stream.Length - stream.Position) / 17)
        {
            throw new InvalidDataException("Invalid sidecar directory size.");
        }

        for (var i = 0; i < count; i++)
        {
            var modGuid = LegacyModSaveReader.ReadBoundedString(reader, stream, stream.Length, MaxModGuidBytes);
            var begin = reader.ReadInt64();
            var end = reader.ReadInt64();
            SaveEntries.Add(modGuid, new SaveEntry(begin, end));
        }

        headerEnd = stream.Position;
    }

    private static void CallImports(CoreLoadOrder loadOrder)
    {
        foreach (var registration in OrderedRegistrations().Where(item => item.LoadOrder == loadOrder))
        {
            if (currentLoadStream == null || !SaveEntries.TryGetValue(registration.ModGuid, out var entry))
            {
                // 原生 .dspcore 没有该模块时，才允许旧 DSPModSave 侧车兜底。
                if (!TryImportLegacy(registration))
                {
                    SafeIntoOtherSave(registration);
                }

                continue;
            }

            // 原生导出失败时保留目录占位，阻止更早的旧档覆盖本次状态。
            if (entry.Begin == 0 && entry.End == 0)
            {
                SafeIntoOtherSave(registration);
                continue;
            }

            try
            {
                if (entry.Begin < headerEnd || entry.End < entry.Begin || entry.End > currentLoadStream.Length
                    || entry.End - entry.Begin > int.MaxValue)
                {
                    throw new InvalidDataException($"Invalid sidecar range {entry.Begin}..{entry.End} for {registration.ModGuid}.");
                }

                currentLoadStream.Position = entry.Begin;
                var data = new byte[entry.End - entry.Begin];
                ReadExact(currentLoadStream, data, 0, data.Length);
                using var stream = new MemoryStream(data, false);
                using var reader = new BinaryReader(stream, Utf8);
                registration.Handler.Import(reader);
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(registration.ModGuid, ex);
                DspCore.Logger?.LogError($"{registration.ModGuid} save import failed: {ex}");
                SafeIntoOtherSave(registration);
            }
        }
    }

    private static void SafeIntoOtherSave(SaveRegistration registration)
    {
        try
        {
            registration.Handler.IntoOtherSave();
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(registration.ModGuid, ex);
            DspCore.Logger?.LogError($"{registration.ModGuid} IntoOtherSave failed: {ex}");
        }
    }

    private static void ReadExact(Stream stream, byte[] buffer, int offset, int count)
    {
        var remaining = count;
        var cursor = offset;
        while (remaining > 0)
        {
            var read = stream.Read(buffer, cursor, remaining);
            if (read <= 0)
            {
                throw new EndOfStreamException($"Unexpected end of DSPCore sidecar save stream ({count - remaining}/{count} bytes read).");
            }

            cursor += read;
            remaining -= read;
        }
    }

    internal static void CloseLoadStream()
    {
        ProtoIdLoadContext.Clear();
        ProtoIdSaveRuntime.Pending = null;
        ProtoIdSaveRuntime.Overrides = null;
        var stream = currentLoadStream;
        currentLoadStream = null;
        SaveEntries.Clear();
        headerEnd = 0;
        stream?.Dispose();
        PendingLegacyBlocks.Clear();
    }

    private static void PrepareLegacyBlocks(string saveName)
    {
        var missing = OrderedRegistrations().Where(item => item.LegacyDspModSaveImport != null
            && !SaveEntries.ContainsKey(item.ModGuid)).ToArray();
        if (missing.Length == 0) return;
        using var legacy = LegacyModSaveReader.TryOpen(GetLegacySavePath(saveName));
        if (legacy == null) return;

        foreach (var registration in missing)
        {
            var options = registration.LegacyDspModSaveImport!;
            var key = string.IsNullOrWhiteSpace(options.FileKey) ? registration.ModGuid : options.FileKey!;
            if (!legacy.TryReadBlock(key, options.MaxBlockBytes, out var data)) continue;
            try
            {
                if (options.BeforeGameImport != null)
                {
                    using var stream = new MemoryStream(data, false);
                    using var reader = new BinaryReader(stream, Utf8);
                    options.BeforeGameImport(reader);
                }
                PendingLegacyBlocks[registration.ModGuid] = data;
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(registration.ModGuid, ex);
                ProtoIdRemapPlanner.InspectionFailed(ex);
                DspCore.Logger?.LogError($"{registration.ModGuid} legacy save inspection failed: {ex}");
            }
        }
    }

    private static bool TryImportLegacy(SaveRegistration registration)
    {
        var options = registration.LegacyDspModSaveImport;
        if (options == null || !PendingLegacyBlocks.TryGetValue(registration.ModGuid, out var data)) return false;
        PendingLegacyBlocks.Remove(registration.ModGuid);
        try
        {
            using var stream = new MemoryStream(data, false);
            using var reader = new BinaryReader(stream, Utf8);
            options.Import(reader);
            DspCore.Logger?.LogInfo($"{registration.ModGuid} imported its missing save block from the legacy DSPModSave file.");
            return true;
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(registration.ModGuid, ex);
            DspCore.Logger?.LogError($"{registration.ModGuid} legacy DSPModSave import failed: {ex}");
            return false;
        }
    }

    private readonly struct SaveEntry
    {
        public SaveEntry(long begin, long end)
        {
            Begin = begin;
            End = end;
        }

        public long Begin { get; }

        public long End { get; }
    }
}

internal static class SaveRuntimePatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameData), nameof(GameData.NewGame))]
    internal static void GameDataNewGame(bool __result)
    {
        if (__result) SaveRuntime.OnNewGame();
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GameData), nameof(GameData.Destroy))]
    internal static void GameDataDestroy(GameData __instance)
    {
        if (!ReferenceEquals(__instance, GameMain.data)) return;
        MegaStructureSync.Teardown();
        MultiplayerRuntime.ClearPlanetLoads();
        MultiplayerRuntime.ClearJoinStates();
        SaveRuntime.CloseLoadStream();
        EntityLifecycleRuntime.ClearAllState();
        PlanetLifecycleRuntime.ClearAllState();
        GalaxyLifecycleRuntime.ClearAllState();
        RecipeTypeRuntime.ClearCurrentAssembler();
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.SaveCurrentGame))]
    private static void BeforeSaveCurrentGame(string saveName)
    {
        if (GameMain.data != null) Lifecycle.RaiseBeforeSave(saveName);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.SaveCurrentGame))]
    private static void SaveCurrentGame(bool __result, string saveName)
    {
        if (__result)
        {
            SaveRuntime.OnSave(saveName);
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.AutoSave))]
    private static void AutoSave(bool __result)
    {
        if (__result)
        {
            SaveRuntime.OnAutoSave();
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.LoadCurrentGame))]
    internal static bool PreLoadCurrentGame(string saveName, ref bool __result)
    {
        if (SaveRuntime.OnPreLoad(saveName)) return true;
        __result = false;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.ReadHeaderAndDescAndProperty))]
    internal static void SuspendForHeader(out ProtoIdRemapTable? __state)
    {
        __state = ProtoIdLoadContext.Current;
        ProtoIdLoadContext.Current = null;
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.ReadHeaderAndDescAndProperty))]
    internal static void RestoreAfterHeader(ProtoIdRemapTable? __state) => ProtoIdLoadContext.Current = __state;

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.SaveCurrentGame))]
    private static IEnumerable<CodeInstruction> WriteProtoIds(IEnumerable<CodeInstruction> instructions) => ProtoIdSaveRuntime.InsertFooter(instructions);

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.LoadCurrentGame))]
    private static void PostLoadCurrentGame(bool __result)
    {
        if (__result)
        {
            SaveRuntime.OnPostLoad();
        }
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(GameSave), nameof(GameSave.LoadCurrentGame))]
    internal static void FinalizeLoadCurrentGame()
    {
        // Postload only runs on success. A false result or an exception must release the same handle.
        SaveRuntime.CloseLoadStream();
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIGameSaveEntry), "DeleteSaveFile")]
    internal static void PreDeleteSaveFile(UIGameSaveEntry __instance, out string __state)
    {
        // The original refreshes the list and may reuse this entry before the postfix runs.
        __state = __instance.saveName;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIGameSaveEntry), "DeleteSaveFile")]
    internal static void PostDeleteSaveFile(string __state)
    {
        SaveRuntime.OnDeleteSave(__state);
    }
}

#pragma warning restore CS0618
