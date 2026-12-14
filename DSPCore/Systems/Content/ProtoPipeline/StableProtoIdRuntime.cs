using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;

namespace DSPCore;

internal static class StableProtoIdRuntime
{
    internal const int SafeCustomIdStart = 9000;
    internal const int MaxVanillaProtoId = 11999;
    internal const int MaxSignalProtoId = 999;
    private const string MappingRelativePath = "DSPCore/StableProtoIds.tsv";
    private static readonly object SyncRoot = new();
    private static readonly Dictionary<string, int> Persisted = new(StringComparer.Ordinal);
    private static readonly Dictionary<(ProtoKind, int), string> Reserved = new();
    private static readonly Dictionary<string, ProtoIdEntry> Assigned = new(StringComparer.Ordinal);
    private static readonly Dictionary<(ProtoKind, int), ProtoIdEntry> Reverse = new();
    private static readonly Dictionary<(ProtoKind, int), ProtoIdEntry> Active = new();
    private static readonly Dictionary<ProtoKind, HashSet<int>> LdbIds = new();
    internal static readonly List<LegacyProtoId> Legacy = new();
    internal static IProtoIdAssignmentPolicy Policy { get; set; } = new ProtoIdAllocationPolicy();
    private static ProtoIdSnapshot? snapshot;
    private static bool loaded, dirty;
    private static int batchDepth;

    public static void Initialize() => DspCore.Saves.Register("DSPCore.StableProtoIds", new StableProtoIdSaveHandler(), CoreLoadOrder.Preload);

    internal static ProtoIdSnapshot Snapshot
    {
        get { lock (SyncRoot) return snapshot ??= new ProtoIdSnapshot(Active.Values); }
    }

    internal static ProtoIdEntry? ResolveAlias(ProtoIdEntry saved)
    {
        lock (SyncRoot)
        {
            if (!Assigned.TryGetValue(Key(saved.Kind, saved.OwnerModGuid, saved.StableKey), out var assigned)) return null;
            return Snapshot.Find(assigned.Identity);
        }
    }

    internal static void RegisterLegacy(LegacyProtoId entry)
    {
        ProtoIdSnapshot.CheckName(entry.Migration);
        ProtoIdSnapshot.CheckName(entry.StableKey);
        if (entry.ItemKey != null) ProtoIdSnapshot.CheckName(entry.ItemKey);
        if (entry.SavedId <= 0 || GetMaxSafeId(entry.Kind) == 0) throw new ArgumentOutOfRangeException(nameof(entry));
        if (Legacy.Contains(entry)) return;
        if (Legacy.Any(e => e.Kind == entry.Kind && e.Migration == entry.Migration && e.SavedId == entry.SavedId && e.ItemKey == entry.ItemKey && e.OwnerModGuid == entry.OwnerModGuid))
            throw new InvalidOperationException($"Ambiguous legacy mapping for {entry}.");
        Legacy.Add(entry);
    }

    public static void BeginBatch() { lock (SyncRoot) batchDepth++; }

    public static void EndBatch()
    {
        lock (SyncRoot)
        {
            if (batchDepth > 0 && --batchDepth > 0) return;
            LdbIds.Clear();
            FlushIfDirty();
        }
    }

    public static void FlushIfDirty()
    {
        lock (SyncRoot)
        {
            if (!dirty) return;
            string path = Path.Combine(Paths.ConfigPath, MappingRelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            SaveRuntime.WriteAtomically(path, stream =>
            {
                using var writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, true);
                writer.WriteLine("# kind\townerModGuid\tstableKey\truntimeId");
                foreach (var pair in Persisted.OrderBy(p => p.Key, StringComparer.Ordinal))
                    writer.WriteLine(pair.Key + "\t" + pair.Value.ToString(CultureInfo.InvariantCulture));
            });
            dirty = false;
        }
    }

    public static bool TryResolveId(ProtoKind kind, string ownerModGuid, string stableKey, out int runtimeId)
    {
        lock (SyncRoot)
        {
            runtimeId = 0;
            if (string.IsNullOrWhiteSpace(ownerModGuid) || string.IsNullOrWhiteSpace(stableKey) ||
                !Assigned.TryGetValue(Key(kind, ownerModGuid, stableKey), out var entry)) return false;
            runtimeId = entry.RuntimeId;
            return true;
        }
    }

    public static bool TryGetStableKey(ProtoKind kind, int runtimeId, out string ownerModGuid, out string stableKey)
    {
        lock (SyncRoot)
        {
            Reverse.TryGetValue((kind, runtimeId), out var entry);
            ownerModGuid = entry?.OwnerModGuid ?? string.Empty;
            stableKey = entry?.StableKey ?? string.Empty;
            return entry != null;
        }
    }

    internal static int GetMaxSafeId(ProtoKind kind) => ProtoIdAllocationPolicy.Maximum(kind);
    internal static bool IsValidRuntimeId(ProtoKind kind, int id) => id > 0 && id <= GetMaxSafeId(kind);
    private static string Key(ProtoKind kind, string owner, string key) => kind + "\t" + owner.Trim() + "\t" + key.Trim();

    public static int ResolveForRegistration(ProtoKind kind, string ownerModGuid, ProtoStableId stableId,
        int currentId, IReadOnlyCollection<int> registeredIds, int count = 1)
    {
        lock (SyncRoot)
        {
            string owner = ownerModGuid.Trim();
            ProtoIdSnapshot.CheckName(owner);
            int max = GetMaxSafeId(kind);
            if (count < 1 || count > max || (kind != ProtoKind.Model && count != 1)) throw new ArgumentOutOfRangeException(nameof(count));
            EnsureLoaded();
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var name in new[] { stableId.Key }.Concat(stableId.Aliases))
            {
                ProtoIdSnapshot.CheckName(name);
                if (name.StartsWith("#fixed/", StringComparison.Ordinal) || name.StartsWith("#variant/", StringComparison.Ordinal)) throw new ArgumentException("Reserved stable key prefix #fixed/ or #variant/.");
                names.Add(Key(kind, owner, name));
                for (int i = 1; i < count; i++) names.Add(Key(kind, owner, "#variant/" + i.ToString(CultureInfo.InvariantCulture) + "/" + name));
            }
            string key = Key(kind, owner, stableId.Key);
            if (Assigned.TryGetValue(key, out var previous) && previous.StableKey == stableId.Key &&
                previous.Count == count && !registeredIds.Contains(previous.RuntimeId)) return previous.RuntimeId;
            if (names.Any(Assigned.ContainsKey)) throw new InvalidOperationException($"Duplicate stable identity or alias {kind} {owner}:{stableId.Key}.");

            var used = GetLdbIds(kind);
            var registered = registeredIds as HashSet<int> ?? new HashSet<int>(registeredIds);
            bool Available(int start)
            {
                if (start <= 0 || start > max - count + 1) return false;
                for (int i = start; i < start + count; i++)
                {
                    if (used.Contains(i) || registered.Contains(i) || Reverse.ContainsKey((kind, i)) ||
                        ProtoIdAllocationPolicy.Reserved(kind, i) ||
                        (kind == ProtoKind.Model && DspCore.Models.Contains(i)) ||
                        (Reserved.TryGetValue((kind, i), out var holder) && !names.Contains(holder))) return false;
                }
                return true;
            }

            int id = 0;
            foreach (string name in new[] { stableId.Key }.Concat(stableId.Aliases))
            {
                if (!Persisted.TryGetValue(Key(kind, owner, name), out int old)) continue;
                if (Available(old)) { id = old; break; }
                DspCore.Logger?.LogWarning($"Reallocating occupied or invalid {kind} {owner}:{name} ({old}).");
            }
            int preferred = stableId.PreferredId > 0 ? stableId.PreferredId : currentId;
            if (id == 0 && Available(preferred)) id = preferred;
            if (id == 0)
            {
                if (preferred > 0) DspCore.Logger?.LogWarning($"Preferred {kind} ID {preferred} unavailable for {owner}:{stableId.Key}.");
                id = Policy.Assign(kind, owner, stableId.Key, count, Available);
                if (!Available(id)) throw new InvalidOperationException($"Assignment policy returned occupied {kind} {id}.");
            }

            var entry = new ProtoIdEntry(kind, owner, stableId.Key, id, count);
            foreach (string name in names)
            {
                if (!name.Contains("\t#variant/")) Assigned.Add(name, entry);
                if (Persisted.TryGetValue(name, out int old) && (name != key || old != id))
                {
                    if (Reserved.TryGetValue((kind, old), out var holder) && holder == name) Reserved.Remove((kind, old));
                    Persisted.Remove(name);
                    dirty = true;
                }
            }
            for (int i = 0; i < count; i++)
            {
                Reverse.Add((kind, id + i), entry);
                // 每个变体都占一行，旧版 TSV 读取器也能为晚注册的模型保留整段。
                string slotKey = i == 0 ? key : Key(kind, owner, "#variant/" + i.ToString(CultureInfo.InvariantCulture) + "/" + stableId.Key);
                if (!Persisted.TryGetValue(slotKey, out int old) || old != id + i) dirty = true;
                Persisted[slotKey] = id + i;
                Reserved[(kind, id + i)] = slotKey;
            }
            if (batchDepth == 0) FlushIfDirty();
            return id;
        }
    }

    // 注册时已向调用方返回编号。最终写入只能确认它，重新分配会使已建立的引用失效。
    internal static void Validate(ProtoRegistrationEntry entry, int id, bool exists)
    {
        if (entry.Kind == ProtoKind.Unknown) return;
        if (!IsValidRuntimeId(entry.Kind, id) || (!exists && ProtoIdAllocationPolicy.Reserved(entry.Kind, id))) throw new InvalidOperationException($"Invalid {entry.Kind} ID {id} for {entry.OwnerModGuid}.");
        if (entry.StableId != null && (exists || !TryResolveId(entry.Kind, entry.OwnerModGuid, entry.StableId.Key, out int expected) || expected != id))
            throw new InvalidOperationException($"Stable {entry.Kind} {entry.OwnerModGuid}:{entry.StableId.Key} lost its assigned ID {id}.");
    }

    internal static void Activate(ProtoKind kind, int id, string owner, string binding = "")
    {
        if (kind == ProtoKind.Unknown) return;
        lock (SyncRoot)
        {
            var entry = Reverse.TryGetValue((kind, id), out var assigned) ? assigned :
                new ProtoIdEntry(kind, owner.Trim(), "#fixed/" + id.ToString(CultureInfo.InvariantCulture), id);
            if (id != entry.RuntimeId) return;
            Active[(kind, id)] = entry with { Binding = binding };
            snapshot = null;
        }
    }

    private static HashSet<int> GetLdbIds(ProtoKind kind)
    {
        if (LdbIds.TryGetValue(kind, out var cached)) return cached;
        Proto[]? array = kind switch
        {
            ProtoKind.Item => LDB.items?.dataArray,
            ProtoKind.Recipe => LDB.recipes?.dataArray,
            ProtoKind.Tech => LDB.techs?.dataArray,
            ProtoKind.Tutorial => LDB.tutorial?.dataArray,
            ProtoKind.Signal => LDB.signals?.dataArray,
            ProtoKind.Model => LDB.models?.dataArray,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var used = new HashSet<int>();
        if (array != null) foreach (var proto in array) if (proto != null) used.Add(proto.ID);
        if (batchDepth > 0) LdbIds.Add(kind, used);
        return used;
    }

    private static void EnsureLoaded()
    {
        if (loaded) return;
        string path = Path.Combine(Paths.ConfigPath, MappingRelativePath);
        if (File.Exists(path))
        {
            foreach (string line in File.ReadAllLines(path))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal)) continue;
                var parts = line.Split('\t');
                if (parts.Length != 4 || !Enum.TryParse(parts[0], out ProtoKind kind) || GetMaxSafeId(kind) == 0 ||
                    !int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                {
                    DspCore.Logger?.LogWarning($"Invalid stable proto mapping in {path}: {line}");
                    continue;
                }
                var key = Key(kind, parts[1], parts[2]);
                if (Persisted.ContainsKey(key)) throw new InvalidDataException($"Duplicate stable key {key} in {path}.");
                Persisted.Add(key, id);
                if (!IsValidRuntimeId(kind, id)) continue;
                if (Reserved.ContainsKey((kind, id))) DspCore.Logger?.LogWarning($"Multiple historical keys reserve {kind} {id}.");
                else Reserved.Add((kind, id), key);
            }
        }
        loaded = true;
    }

    internal static void ResetForTests()
    {
        lock (SyncRoot)
        {
            Persisted.Clear(); Reserved.Clear(); Assigned.Clear(); Reverse.Clear(); Active.Clear(); LdbIds.Clear(); Legacy.Clear();
            snapshot = null;
            loaded = dirty = false;
            batchDepth = 0;
            Policy = new ProtoIdAllocationPolicy();
        }
    }

    private sealed class StableProtoIdSaveHandler : ICoreSaveHandler
    {
        public void Export(BinaryWriter writer)
        {
            var entries = Snapshot.Entries;
            writer.Write(1);
            writer.Write(entries.Count);
            foreach (var e in entries)
            {
                writer.Write((int)e.Kind);
                writer.Write(e.OwnerModGuid);
                writer.Write(e.StableKey);
                writer.Write(e.RuntimeId);
            }
        }

        public void Import(BinaryReader reader)
        {
            if (reader.ReadInt32() != 1) throw new InvalidDataException("Invalid stable ID block.");
            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                var kind = (ProtoKind)reader.ReadInt32();
                string owner = reader.ReadString(), key = reader.ReadString();
                int id = reader.ReadInt32();
                if (TryResolveId(kind, owner, key, out int current) && current != id)
                    DspCore.Diagnostics.Warn(owner, "proto.stableId.saveMismatch", "Saved proto ID differs from this profile.", $"{kind} {key} {id} -> {current}");
            }
        }

        public void IntoOtherSave() { }
    }
}
