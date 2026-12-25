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
    internal static readonly object SyncRoot = new();
    private static Dictionary<string, int> Persisted = new(StringComparer.Ordinal);
    private static Dictionary<(ProtoKind, int), string> Reserved = new();
    private static Dictionary<string, List<string>> LoadedVariants = new(StringComparer.Ordinal);
    private static readonly Dictionary<ProtoIdEntry, KeyValuePair<string, int>[]> PreviousMappings = new();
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
        if (entry == null) throw new ArgumentNullException(nameof(entry));
        if (entry.Kind == ProtoKind.Vein) throw new NotSupportedException("Legacy vein IDs cannot be remapped safely.");
        ProtoIdSnapshot.CheckName(entry.Migration);
        ProtoIdSnapshot.CheckName(entry.StableKey);
        if (entry.ItemKey != null) ProtoIdSnapshot.CheckName(entry.ItemKey);
        int max = GetMaxSafeId(entry.Kind);
        if (max == 0 || entry.SavedId <= 0 || entry.SavedId > max) throw new ArgumentOutOfRangeException(nameof(entry));
        lock (SyncRoot)
        {
            ProtoRegistrationRuntime.CheckRegistrationPhase(CoreDataPhase.Data, callback: false, entry.OwnerModGuid, entry.StableKey);
            if (Legacy.Contains(entry)) return;
            if (Legacy.Any(e => e.Kind == entry.Kind && e.Migration == entry.Migration && e.SavedId == entry.SavedId && e.ItemKey == entry.ItemKey && e.OwnerModGuid == entry.OwnerModGuid))
                throw new InvalidOperationException($"Ambiguous legacy mapping for {entry}.");
            if (Legacy.Any(e => e.Kind == entry.Kind && e.Migration == entry.Migration && e.StableKey == entry.StableKey && e.ItemKey == entry.ItemKey && e.OwnerModGuid == entry.OwnerModGuid))
                throw new InvalidOperationException($"Conflicting legacy mapping for {entry}.");
            Legacy.Add(entry);
        }
    }

    internal static LegacyProtoId[] GetLegacySnapshot()
    {
        lock (SyncRoot) return Legacy.ToArray();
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
            if (dirty) WriteMappings(Persisted);
        }
    }

    private static void WriteMappings(IEnumerable<KeyValuePair<string, int>> mappings)
    {
        string path = Path.Combine(Paths.ConfigPath, MappingRelativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        SaveRuntime.WriteAtomically(path, stream =>
        {
            using var writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, true);
            writer.WriteLine("# kind\townerModGuid\tstableKey\truntimeId");
            foreach (var pair in mappings.OrderBy(p => p.Key, StringComparer.Ordinal))
                writer.WriteLine(pair.Key + "\t" + pair.Value.ToString(CultureInfo.InvariantCulture));
        });
        dirty = false;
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
    internal static bool IsValidRuntimeId(ProtoKind kind, int id) => id > 0 && id <= GetMaxSafeId(kind) &&
        (kind != ProtoKind.Vein || id >= VeinRegistry.VanillaVeinTypeCount);
    private static string Key(ProtoKind kind, string owner, string key) => kind + "\t" + owner.Trim() + "\t" + key.Trim();

    internal static string ValidateOwner(string ownerModGuid)
    {
        if (ownerModGuid == null) throw new ArgumentNullException(nameof(ownerModGuid));
        string owner = ownerModGuid.Trim();
        if (ownerModGuid.Any(char.IsControl)) throw new InvalidDataException("Invalid control character in proto owner.");
        ProtoIdSnapshot.CheckName(owner);
        return owner;
    }

    public static int ResolveForRegistration(ProtoKind kind, string ownerModGuid, ProtoStableId stableId,
        int currentId, IReadOnlyCollection<int> registeredIds, int count = 1)
    {
        lock (SyncRoot)
        {
            string owner = ValidateOwner(ownerModGuid);
            int max = GetMaxSafeId(kind);
            if (count < 1 || count > max || (kind != ProtoKind.Model && count != 1)) throw new ArgumentOutOfRangeException(nameof(count));
            EnsureLoaded();
            string Variant(string name, int i) => Key(kind, owner, "#variant/" + i.ToString(CultureInfo.InvariantCulture) + "/" + name);
            var names = new HashSet<string>(StringComparer.Ordinal);
            var oldSlots = new HashSet<string>(StringComparer.Ordinal);
            foreach (var name in new[] { stableId.Key }.Concat(stableId.Aliases))
            {
                ProtoIdSnapshot.CheckName(name);
                if (name.StartsWith("#fixed/", StringComparison.Ordinal) || name.StartsWith("#variant/", StringComparison.Ordinal)) throw new ArgumentException("Reserved stable key prefix #fixed/ or #variant/.");
                var primary = Key(kind, owner, name);
                if (!names.Add(primary)) continue;
                if (Persisted.ContainsKey(primary)) oldSlots.Add(primary);
                if (LoadedVariants.TryGetValue(primary, out var variants)) oldSlots.UnionWith(variants);
            }
            string key = Key(kind, owner, stableId.Key);
            if (Assigned.TryGetValue(key, out var previous) && previous.StableKey == stableId.Key && previous.Count == count &&
                !names.Any(n => Assigned.TryGetValue(n, out var other) && other != previous))
            {
                for (int i = previous.RuntimeId; i < previous.RuntimeId + count; i++)
                    if (registeredIds.Contains(i) || (kind == ProtoKind.Model && DspCore.Models.Contains(i)))
                        throw new InvalidOperationException($"Reused {kind} ID {i} for {owner}:{stableId.Key} is already claimed.");
                return previous.RuntimeId;
            }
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
                        (Reserved.TryGetValue((kind, i), out var holder) && !oldSlots.Contains(holder))) return false;
                }
                return true;
            }

            int id = 0;
            foreach (string name in new[] { stableId.Key }.Concat(stableId.Aliases))
            {
                if (!Persisted.TryGetValue(Key(kind, owner, name), out int old)) continue;
                if (Available(old)) { id = old; break; }
                if (kind == ProtoKind.Vein)
                    throw new InvalidOperationException($"Saved vein ID {old} for {owner}:{name} is invalid or occupied. Restore StableProtoIds.tsv.");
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

            // Logging or the assignment policy may have reentered registration while probing.
            if (names.Any(Assigned.ContainsKey)) throw new InvalidOperationException($"Stable identity claimed while assigning {kind} {owner}:{stableId.Key}.");
            var entry = new ProtoIdEntry(kind, owner, stableId.Key, id, count);
            var slots = new Dictionary<string, int>(StringComparer.Ordinal) { [key] = id };
            for (int i = 1; i < count; i++) slots.Add(Variant(stableId.Key, i), id + i);
            bool changed = oldSlots.Count != slots.Count || slots.Any(p => !Persisted.TryGetValue(p.Key, out int old) || old != p.Value);

            // Immediate writes publish the proposed delta before touching any live index.
            // A batch has already returned IDs to callers; a failed flush leaves dirty set for retry.
            if (batchDepth == 0 && (changed || dirty))
                WriteMappings(Persisted.Where(p => !oldSlots.Contains(p.Key)).Concat(slots));
            else if (changed) dirty = true;

            if (changed) PreviousMappings[entry] = oldSlots.Select(name => new KeyValuePair<string, int>(name, Persisted[name])).ToArray();
            foreach (string name in oldSlots)
            {
                int old = Persisted[name];
                if (Reserved.TryGetValue((kind, old), out var holder) && holder == name) Reserved.Remove((kind, old));
                Persisted.Remove(name);
            }
            foreach (var slot in slots)
            {
                Persisted.Add(slot.Key, slot.Value);
                Reserved[(kind, slot.Value)] = slot.Key;
                Reverse.Add((kind, slot.Value), entry);
            }
            foreach (string name in names)
            {
                LoadedVariants.Remove(name);
                Assigned.Add(name, entry);
            }
            return id;
        }
    }

    // 注册时已向调用方返回编号。最终写入只能确认它，重新分配会使已建立的引用失效。
    internal static void Validate(ProtoRegistrationEntry entry, int id, bool exists, bool variant)
    {
        if (entry.Kind == ProtoKind.Unknown) return;
        if (!IsValidRuntimeId(entry.Kind, id) || (!exists && ProtoIdAllocationPolicy.Reserved(entry.Kind, id))) throw new InvalidOperationException($"Invalid {entry.Kind} ID {id} for {entry.OwnerModGuid}.");
        if (entry.StableId != null && (exists || !TryResolveId(entry.Kind, entry.OwnerModGuid, entry.StableId.Key, out int expected) || expected != id))
            throw new InvalidOperationException($"Stable {entry.Kind} {entry.OwnerModGuid}:{entry.StableId.Key} lost its assigned ID {id}.");
        if (!exists && entry.StableId == null)
        {
            lock (SyncRoot)
            {
                // Secondary models in a stable range are registered with fixed IDs by CloneModels.
                if (Reverse.TryGetValue((entry.Kind, id), out var assigned) &&
                    (!variant || assigned.RuntimeId == id || assigned.OwnerModGuid != entry.OwnerModGuid))
                    throw new InvalidOperationException($"{entry.Kind} ID {id} from {entry.OwnerModGuid} is assigned to {assigned.OwnerModGuid}:{assigned.StableKey}.");
            }
        }
    }

    // Restore historical reservations on failure. New keys and every newly allocated model
    // variant must disappear from both runtime lookup and the next mapping file.
    internal static void Discard(ProtoRegistrationEntry entry)
    {
        if (entry.StableId is not { } stable) return;
        lock (SyncRoot)
        {
            if (!Assigned.TryGetValue(Key(entry.Kind, entry.OwnerModGuid, stable.Key), out var assigned) ||
                assigned.OwnerModGuid != entry.OwnerModGuid || assigned.StableKey != stable.Key) return;
            Assigned.Remove(Key(entry.Kind, entry.OwnerModGuid, stable.Key));
            foreach (var alias in stable.Aliases) Assigned.Remove(Key(entry.Kind, entry.OwnerModGuid, alias));
            for (int offset = 0; offset < assigned.Count; offset++)
                Reverse.Remove((entry.Kind, assigned.RuntimeId + offset));
            if (PreviousMappings.TryGetValue(assigned, out var previous))
            {
                PreviousMappings.Remove(assigned);
                for (int i = 0; i < assigned.Count; i++)
                {
                    var slot = (assigned.Kind, assigned.RuntimeId + i);
                    if (!Reserved.TryGetValue(slot, out var name)) continue;
                    Reserved.Remove(slot);
                    Persisted.Remove(name);
                }
                foreach (var row in previous)
                {
                    Persisted[row.Key] = row.Value;
                    var slot = (assigned.Kind, row.Value);
                    if (IsValidRuntimeId(assigned.Kind, row.Value) && !Reserved.ContainsKey(slot)) Reserved.Add(slot, row.Key);
                    if (assigned.Kind == ProtoKind.Model) IndexVariant(LoadedVariants, assigned.OwnerModGuid, row.Key);
                }
                dirty = true;
            }
            else if (assigned.Count > 1)
            {
                for (int i = 1; i < assigned.Count; i++)
                    IndexVariant(LoadedVariants, assigned.OwnerModGuid, Reserved[(assigned.Kind, assigned.RuntimeId + i)]);
            }
        }
    }

    internal static void Activate(ProtoKind kind, int id, string owner, string binding = "", bool useAssignment = true)
    {
        if (kind == ProtoKind.Unknown) return;
        owner = ValidateOwner(owner);
        ProtoIdSnapshot.CheckBinding(binding);
        if (!IsValidRuntimeId(kind, id)) throw new ArgumentOutOfRangeException(nameof(id));
        lock (SyncRoot)
        {
            var entry = useAssignment && Reverse.TryGetValue((kind, id), out var assigned) ? assigned :
                new ProtoIdEntry(kind, owner, "#fixed/" + id.ToString(CultureInfo.InvariantCulture), id);
            if (id != entry.RuntimeId) return;
            PreviousMappings.Remove(entry);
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
            ProtoKind.Vein => LDB.veins?.dataArray,
            ProtoKind.Model => LDB.models?.dataArray,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var used = new HashSet<int>();
        if (array != null) foreach (var proto in array) if (proto != null) used.Add(proto.ID);
        if (batchDepth > 0) LdbIds.Add(kind, used);
        return used;
    }

    private static void IndexVariant(Dictionary<string, List<string>> variants, string owner, string key)
    {
        const string prefix = "#variant/";
        string name = key.Substring(key.LastIndexOf('\t') + 1);
        if (!name.StartsWith(prefix, StringComparison.Ordinal)) return;
        int separator = name.IndexOf('/', prefix.Length);
        if (separator <= prefix.Length || separator >= name.Length - 1) return;
        string primary = Key(ProtoKind.Model, owner, name.Substring(separator + 1));
        if (!variants.TryGetValue(primary, out var rows)) variants.Add(primary, rows = new List<string>());
        rows.Add(key);
    }

    private static void EnsureLoaded()
    {
        if (loaded) return;
        var persisted = new Dictionary<string, int>(StringComparer.Ordinal);
        var reserved = new Dictionary<(ProtoKind, int), string>();
        var variants = new Dictionary<string, List<string>>(StringComparer.Ordinal);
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
                if (persisted.ContainsKey(key)) throw new InvalidDataException($"Duplicate stable key {key} in {path}.");
                persisted.Add(key, id);
                // Older renames could leave a sparse tail with no primary row. Index it once by its full key.
                if (kind == ProtoKind.Model) IndexVariant(variants, parts[1], key);
                if (!IsValidRuntimeId(kind, id)) continue;
                if (reserved.ContainsKey((kind, id))) DspCore.Logger?.LogWarning($"Multiple historical keys reserve {kind} {id}.");
                else reserved.Add((kind, id), key);
            }
        }
        Persisted = persisted;
        LoadedVariants = variants;
        Reserved = reserved;
        loaded = true;
    }

    internal static void ResetForTests()
    {
        lock (SyncRoot)
        {
            Persisted.Clear(); Reserved.Clear(); Assigned.Clear(); Reverse.Clear(); Active.Clear(); LdbIds.Clear(); Legacy.Clear();
            LoadedVariants.Clear();
            PreviousMappings.Clear();
            snapshot = null;
            loaded = dirty = false;
            batchDepth = 0;
            Policy = new ProtoIdAllocationPolicy();
        }
    }

    private sealed class StableProtoIdSaveHandler : IOptionalSaveHandler
    {
        public bool HasData { get { lock (SyncRoot) return Active.Count != 0; } }

        public void Export(BinaryWriter writer)
        {
            writer.Write(2);
            Snapshot.Write(writer);
        }

        public void Import(BinaryReader reader)
        {
            if (ProtoIdSaveRuntime.Pending != null) return;
            var saved = ProtoIdSaveRuntime.ReadSidecar(reader);
            foreach (var e in saved.Entries)
                if (TryResolveId(e.Kind, e.OwnerModGuid, e.StableKey, out int current) && current != e.RuntimeId)
                    DspCore.Diagnostics.Warn(e.OwnerModGuid, "proto.stableId.saveMismatch", "Saved proto ID differs from this profile.", $"{e.Kind} {e.StableKey} {e.RuntimeId} -> {current}");
        }

        public void IntoOtherSave() { }
    }
}
