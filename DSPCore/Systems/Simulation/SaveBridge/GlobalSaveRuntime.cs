using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using BepInEx;

namespace DSPCore;

internal static class GlobalSaveRuntime
{
    // Keep the DSPG directory layout so old blocks can be copied without decoding their payloads.
    private const int Magic = 0x47505344;
    private const int Version = 1;
    private static readonly HashSet<string> Active = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> FailedReads = new(StringComparer.OrdinalIgnoreCase);
    private static int ownerThread;

    internal static void BindGameThread() => Interlocked.CompareExchange(ref ownerThread, Environment.CurrentManagedThreadId, 0);

    private static string Enter(string owner)
    {
        if (Volatile.Read(ref ownerThread) != Environment.CurrentManagedThreadId)
            throw new InvalidOperationException("Global data operations must run on the game thread.");
        if (string.IsNullOrWhiteSpace(owner) || owner.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            owner == "." || owner == ".." || Encoding.UTF8.GetByteCount(owner) > SaveRuntime.MaxModGuidBytes)
            throw new ArgumentException("Invalid global data file name.", nameof(owner));
        var path = Path.Combine(Paths.ConfigPath, "DSPCore", "GlobalData", owner + ".dspcore");
        if (!Active.Add(path)) throw new InvalidOperationException($"Recursive global data operation for {owner}.");
        return path;
    }

    internal static void Load(string owner, Action<BinaryReader?> load)
    {
        if (load == null) throw new ArgumentNullException(nameof(load));
        var path = Enter(owner);
        try
        {
            var data = Read(path, owner, single: true);
            if (data == null) data = Read(Path.Combine(Paths.ConfigPath, "DSPCore", "GlobalSaves.dspcore"), owner, single: false);
            using var reader = data == null ? null : new BinaryReader(new MemoryStream(data, false));
            load(reader);
            FailedReads.Remove(path);
        }
        catch
        {
            FailedReads.Add(path);
            throw;
        }
        finally { Active.Remove(path); }
    }

    internal static void Save(string owner, Action<BinaryWriter> save)
    {
        if (save == null) throw new ArgumentNullException(nameof(save));
        var path = Enter(owner);
        try
        {
            if (FailedReads.Contains(path)) throw new InvalidOperationException($"Reload global data for {owner} before saving.");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // Avoid overwriting a different owner on case-insensitive filesystems.
            Read(path, owner, single: true, validateOnly: true);
            using var buffer = new MemoryStream();
            using (var writer = new BinaryWriter(buffer, Encoding.UTF8, true)) save(writer);
            SaveRuntime.WriteAtomically(path, stream =>
            {
                using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
                writer.Write(Magic);
                writer.Write(Version);
                writer.Write(1);
                writer.Write(owner);
                writer.Write(checked((int)buffer.Length));
                writer.Write(buffer.GetBuffer(), 0, (int)buffer.Length);
            });
        }
        finally { Active.Remove(path); }
    }

    private static byte[]? Read(string path, string owner, bool single, bool validateOnly = false)
    {
        FileStream stream;
        try { stream = File.OpenRead(path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        using (stream)
        using (var reader = new BinaryReader(stream))
        {
            if (stream.Length < 12 || reader.ReadInt32() != Magic || reader.ReadInt32() != Version)
                throw new InvalidDataException($"Invalid global data file: {path}");
            int count = reader.ReadInt32();
            if (count < 0 || count > SaveBlockFormat.MaximumSaveBlockCount || (single && count != 1))
                throw new InvalidDataException($"Invalid global data block count: {count}.");
            byte[]? payload = null;
            var seen = single ? null : new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
            {
                string id = LegacyModSaveReader.ReadBoundedString(reader, stream, stream.Length, SaveRuntime.MaxModGuidBytes);
                if ((single && id != owner) || seen?.Add(id) == false)
                    throw new InvalidDataException($"Unexpected global data owner: {id}.");
                if (!validateOnly && id == owner) payload = SaveBlockFormat.ReadPayload(reader);
                else
                {
                    int length = reader.ReadInt32();
                    if (length < 0 || length > stream.Length - stream.Position) throw new InvalidDataException("Invalid global data length.");
                    stream.Position += length;
                }
            }
            if (stream.Position != stream.Length) throw new InvalidDataException("Unexpected trailing global data.");
            return payload;
        }
    }
}
