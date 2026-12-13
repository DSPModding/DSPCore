using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BepInEx;

namespace DSPCore;

internal static class StableProtoIdRuntime
{
    internal const int SafeCustomIdStart = 9000;
    internal const int MaxVanillaProtoId = 11999;
    internal const int MaxSignalProtoId = 59999;
    private const int MinFallbackId = 100;
    private const string MappingRelativePath = "DSPCore/StableProtoIds.tsv";
    private static readonly object SyncRoot = new();
    private static readonly Dictionary<string, int> Mappings = new(StringComparer.Ordinal);
    private static readonly Dictionary<(ProtoKind Kind, int RuntimeId), (string OwnerModGuid, string StableKey)> ReverseMappings = new();
    private static Dictionary<ProtoKind, HashSet<int>>? batchLdbIdsByKind;
    private static Dictionary<ProtoKind, int>? batchNextCandidateByKind;
    private static bool loaded;
    private static bool dirty;
    private static int batchDepth;

    public static void Initialize()
    {
        DspCore.Saves.Register("DSPCore.StableProtoIds", new StableProtoIdSaveHandler(), CoreLoadOrder.Preload);
    }

    public static void BeginBatch()
    {
        lock (SyncRoot)
        {
            if (batchDepth == 0)
            {
                batchLdbIdsByKind = new Dictionary<ProtoKind, HashSet<int>>();
                batchNextCandidateByKind = new Dictionary<ProtoKind, int>();
            }

            batchDepth++;
        }
    }

    public static void EndBatch()
    {
        lock (SyncRoot)
        {
            if (batchDepth > 0)
            {
                batchDepth--;
            }

            if (batchDepth == 0)
            {
                batchLdbIdsByKind = null;
                batchNextCandidateByKind = null;
                if (dirty)
                {
                    SaveUnlocked();
                }
            }
        }
    }

    public static void FlushIfDirty()
    {
        lock (SyncRoot)
        {
            if (dirty)
            {
                SaveUnlocked();
            }
        }
    }

    public static bool TryResolveId(ProtoKind kind, string ownerModGuid, string stableKey, out int runtimeId)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid) || string.IsNullOrWhiteSpace(stableKey))
        {
            runtimeId = 0;
            return false;
        }

        lock (SyncRoot)
        {
            EnsureLoadedUnlocked();
            var key = MakeKey(kind, ownerModGuid, stableKey);
            if (Mappings.TryGetValue(key, out var mapped) && IsValidRuntimeId(kind, mapped))
            {
                runtimeId = mapped;
                return true;
            }

            runtimeId = 0;
            return false;
        }
    }

    public static bool TryGetStableKey(ProtoKind kind, int runtimeId, out string ownerModGuid, out string stableKey)
    {
        lock (SyncRoot)
        {
            EnsureLoadedUnlocked();
            if (ReverseMappings.TryGetValue((kind, runtimeId), out var entry))
            {
                ownerModGuid = entry.OwnerModGuid;
                stableKey = entry.StableKey;
                return true;
            }

            ownerModGuid = string.Empty;
            stableKey = string.Empty;
            return false;
        }
    }

    public static IReadOnlyList<StableProtoMappingRecord> GetMappingsSnapshot()
    {
        lock (SyncRoot)
        {
            EnsureLoadedUnlocked();
            var result = new List<StableProtoMappingRecord>(Mappings.Count);
            foreach (var pair in Mappings.OrderBy(item => item.Key, StringComparer.Ordinal))
            {
                if (TryParseKey(pair.Key, out var kind, out var ownerModGuid, out var stableKey))
                {
                    result.Add(new StableProtoMappingRecord(kind, ownerModGuid, stableKey, pair.Value));
                }
            }

            return result;
        }
    }

    public static void Resolve(IReadOnlyList<ProtoRegistrationEntry> entries, IReadOnlyCollection<int> existingIds)
    {
        lock (SyncRoot)
        {
            EnsureLoadedUnlocked();
            var used = new HashSet<int>(existingIds.Where(id => id > 0));
            var claimedStableKeys = new Dictionary<string, ProtoRegistrationEntry>(StringComparer.Ordinal);

            foreach (var entry in entries)
            {
                if (entry.Proto is not Proto proto || entry.StableId == null)
                {
                    continue;
                }

                var key = MakeKey(entry.Kind, entry.OwnerModGuid, entry.StableId.Key);
                if (claimedStableKeys.TryGetValue(key, out var previous))
                {
                    throw new InvalidOperationException(
                        $"Stable proto key {key} is registered more than once by {previous.OwnerModGuid} and {entry.OwnerModGuid}.");
                }

                claimedStableKeys[key] = entry;
                var resolved = ResolveOneUnlocked(entry, proto, key, used);
                proto.ID = resolved;
                used.Add(resolved);
            }

            if (dirty && batchDepth == 0)
            {
                SaveUnlocked();
            }
        }
    }

    public static int ResolveForRegistration(
        ProtoKind kind,
        string ownerModGuid,
        ProtoStableId stableId,
        int currentId,
        IReadOnlyCollection<int> registeredIds)
    {
        lock (SyncRoot)
        {
            EnsureLoadedUnlocked();
            var ldbUsed = GetOrBuildLdbUsedUnlocked(kind);
            var registeredUsed = registeredIds as HashSet<int>;
            if (registeredUsed == null)
            {
                registeredUsed = new HashSet<int>();
                foreach (var id in registeredIds)
                {
                    if (id > 0)
                    {
                        registeredUsed.Add(id);
                    }
                }
            }

            var key = MakeKey(kind, ownerModGuid, stableId.Key);
            if (Mappings.TryGetValue(key, out var mapped) && IsValidRuntimeId(kind, mapped) && !IsUsed(mapped, ldbUsed, registeredUsed))
            {
                IndexReverseUnlocked(kind, ownerModGuid, stableId.Key, mapped);
                return mapped;
            }

            if (mapped > 0 && !IsValidRuntimeId(kind, mapped))
            {
                DspCore.Logger?.LogWarning(
                    $"Stable proto key {key} had out-of-range runtime ID {mapped} (max safe ID for {kind} is {GetMaxSafeId(kind)}); reallocating.");
            }

            foreach (var alias in stableId.Aliases)
            {
                var aliasKey = MakeKey(kind, ownerModGuid, alias);
                if (Mappings.TryGetValue(aliasKey, out mapped) && IsValidRuntimeId(kind, mapped) && !IsUsed(mapped, ldbUsed, registeredUsed))
                {
                    SetMappingUnlocked(kind, ownerModGuid, stableId.Key, mapped);
                    if (batchDepth == 0)
                    {
                        SaveUnlocked();
                    }

                    return mapped;
                }
            }

            var preferred = stableId.PreferredId > 0 ? stableId.PreferredId : currentId;
            var resolved = IsAvailable(kind, preferred, ldbUsed, registeredUsed)
                ? preferred
                : Allocate(kind, ldbUsed, registeredUsed);

            if (preferred > 0 && !IsValidRuntimeId(kind, preferred))
            {
                DspCore.Logger?.LogWarning(
                    $"Preferred ID {preferred} for stable proto {key} exceeds safe vanilla limit {GetMaxSafeId(kind)}; allocated {resolved} instead.");
            }

            SetMappingUnlocked(kind, ownerModGuid, stableId.Key, resolved);
            if (batchDepth == 0)
            {
                SaveUnlocked();
            }

            return resolved;
        }
    }

    private static int ResolveOneUnlocked(ProtoRegistrationEntry entry, Proto proto, string key, HashSet<int> used)
    {
        var kind = entry.Kind;
        if (Mappings.TryGetValue(key, out var mapped) && mapped > 0)
        {
            if (!IsValidRuntimeId(kind, mapped))
            {
                DspCore.Logger?.LogWarning(
                    $"Stable proto key {key} had out-of-range runtime ID {mapped} (max safe ID for {kind} is {GetMaxSafeId(kind)}); reallocating.");
            }
            else if (used.Contains(mapped))
            {
                throw new InvalidOperationException($"Stable proto key {key} maps to occupied runtime ID {mapped}.");
            }
            else
            {
                IndexReverseUnlocked(kind, entry.OwnerModGuid, entry.StableId!.Key, mapped);
                return mapped;
            }
        }

        foreach (var alias in entry.StableId!.Aliases)
        {
            var aliasKey = MakeKey(kind, entry.OwnerModGuid, alias);
            if (Mappings.TryGetValue(aliasKey, out mapped) && mapped > 0)
            {
                if (!IsValidRuntimeId(kind, mapped))
                {
                    DspCore.Logger?.LogWarning(
                        $"Stable proto alias {aliasKey} had out-of-range runtime ID {mapped}; ignoring stale alias ID.");
                    continue;
                }

                if (used.Contains(mapped))
                {
                    throw new InvalidOperationException($"Stable proto alias {aliasKey} maps to occupied runtime ID {mapped}.");
                }

                SetMappingUnlocked(kind, entry.OwnerModGuid, entry.StableId.Key, mapped);
                return mapped;
            }
        }

        var preferred = entry.StableId.PreferredId > 0 ? entry.StableId.PreferredId : proto.ID;
        var resolved = IsAvailable(kind, preferred, used, null)
            ? preferred
            : Allocate(kind, used);
        SetMappingUnlocked(kind, entry.OwnerModGuid, entry.StableId.Key, resolved);
        return resolved;
    }

    internal static int GetMaxSafeId(ProtoKind kind)
    {
        return kind == ProtoKind.Signal ? MaxSignalProtoId : MaxVanillaProtoId;
    }

    internal static bool IsValidRuntimeId(ProtoKind kind, int id)
    {
        return id > 0 && id <= GetMaxSafeId(kind);
    }

    // Reserve persisted identities even when their owners register later in the batch.
    private static bool IsAvailable(ProtoKind kind, int id, HashSet<int> primary, HashSet<int>? secondary)
    {
        return IsValidRuntimeId(kind, id) && !ReverseMappings.ContainsKey((kind, id)) && !IsUsed(id, primary, secondary);
    }

    private static bool IsUsed(int candidate, HashSet<int> primary, HashSet<int>? secondary)
    {
        return primary.Contains(candidate) || (secondary != null && secondary.Contains(candidate));
    }

    private static HashSet<int> GetOrBuildLdbUsedUnlocked(ProtoKind kind)
    {
        if (batchLdbIdsByKind != null && batchLdbIdsByKind.TryGetValue(kind, out var cached))
        {
            return cached;
        }

        var used = new HashSet<int>();
        AddLoadedLdbIds(kind, used);
        if (batchLdbIdsByKind != null)
        {
            batchLdbIdsByKind[kind] = used;
        }

        return used;
    }

    private static int Allocate(ProtoKind kind, HashSet<int> primaryUsed, HashSet<int>? secondaryUsed = null)
    {
        var maxSafeId = GetMaxSafeId(kind);
        int startCandidate;
        if (batchNextCandidateByKind != null && batchNextCandidateByKind.TryGetValue(kind, out var cachedCandidate))
        {
            startCandidate = cachedCandidate;
        }
        else
        {
            var highestInCustomRange = SafeCustomIdStart - 1;
            foreach (var existing in primaryUsed)
            {
                if (existing >= SafeCustomIdStart && existing <= maxSafeId && existing > highestInCustomRange)
                {
                    highestInCustomRange = existing;
                }
            }

            if (secondaryUsed != null)
            {
                foreach (var existing in secondaryUsed)
                {
                    if (existing >= SafeCustomIdStart && existing <= maxSafeId && existing > highestInCustomRange)
                    {
                        highestInCustomRange = existing;
                    }
                }
            }

            startCandidate = highestInCustomRange + 1;
        }

        for (var candidate = startCandidate; candidate <= maxSafeId; candidate++)
        {
            if (IsAvailable(kind, candidate, primaryUsed, secondaryUsed))
            {
                if (batchNextCandidateByKind != null)
                {
                    batchNextCandidateByKind[kind] = candidate + 1;
                }

                return candidate;
            }
        }

        for (var candidate = SafeCustomIdStart; candidate < startCandidate && candidate <= maxSafeId; candidate++)
        {
            if (IsAvailable(kind, candidate, primaryUsed, secondaryUsed))
            {
                if (batchNextCandidateByKind != null)
                {
                    batchNextCandidateByKind[kind] = candidate + 1;
                }

                return candidate;
            }
        }

        for (var candidate = SafeCustomIdStart - 1; candidate >= MinFallbackId; candidate--)
        {
            if (IsAvailable(kind, candidate, primaryUsed, secondaryUsed))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            $"No available runtime IDs remain for {kind} within DSP safe limit 1..{maxSafeId}.");
    }

    private static void AddLoadedLdbIds(ProtoKind kind, HashSet<int> used)
    {
        switch (kind)
        {
            case ProtoKind.Item:
                CollectIds(LDB.items?.dataArray, used);
                break;
            case ProtoKind.Recipe:
                CollectIds(LDB.recipes?.dataArray, used);
                break;
            case ProtoKind.Tech:
                CollectIds(LDB.techs?.dataArray, used);
                break;
            case ProtoKind.Tutorial:
                CollectIds(LDB.tutorial?.dataArray, used);
                break;
            case ProtoKind.Signal:
                CollectIds(LDB.signals?.dataArray, used);
                break;
        }
    }

    private static void CollectIds<T>(T[]? protos, HashSet<int> used)
        where T : Proto
    {
        if (protos == null)
        {
            return;
        }

        for (var i = 0; i < protos.Length; i++)
        {
            var proto = protos[i];
            if (proto != null && proto.ID > 0)
            {
                used.Add(proto.ID);
            }
        }
    }

    private static void SetMappingUnlocked(ProtoKind kind, string ownerModGuid, string stableKey, int runtimeId)
    {
        var key = MakeKey(kind, ownerModGuid, stableKey);
        if (Mappings.TryGetValue(key, out var oldId) && oldId != runtimeId
            && ReverseMappings.TryGetValue((kind, oldId), out var old)
            && old.OwnerModGuid == ownerModGuid.Trim() && old.StableKey == stableKey.Trim())
        {
            ReverseMappings.Remove((kind, oldId));
        }

        Mappings[key] = runtimeId;
        IndexReverseUnlocked(kind, ownerModGuid, stableKey, runtimeId);
        dirty = true;
    }

    private static void IndexReverseUnlocked(ProtoKind kind, string ownerModGuid, string stableKey, int runtimeId)
    {
        ReverseMappings[(kind, runtimeId)] = (ownerModGuid.Trim(), stableKey.Trim());
    }

    private static string MakeKey(ProtoKind kind, string ownerModGuid, string stableKey)
    {
        return kind + "\t" + ownerModGuid.Trim() + "\t" + stableKey.Trim();
    }

    private static bool TryParseKey(string key, out ProtoKind kind, out string ownerModGuid, out string stableKey)
    {
        var parts = key.Split('\t');
        if (parts.Length >= 3 && Enum.TryParse(parts[0], out kind))
        {
            ownerModGuid = parts[1];
            stableKey = parts[2];
            return true;
        }

        kind = ProtoKind.Unknown;
        ownerModGuid = string.Empty;
        stableKey = string.Empty;
        return false;
    }

    private static void EnsureLoadedUnlocked()
    {
        if (loaded)
        {
            return;
        }

        loaded = true;
        var path = GetPath();
        if (!File.Exists(path))
        {
            return;
        }

        foreach (var line in File.ReadAllLines(path))
        {
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
            {
                continue;
            }

            var parts = line.Split('\t');
            if (parts.Length < 4 || !int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
            {
                continue;
            }

            var key = parts[0] + "\t" + parts[1] + "\t" + parts[2];
            Mappings[key] = id;
            if (Enum.TryParse<ProtoKind>(parts[0], out var kind) && IsValidRuntimeId(kind, id))
            {
                ReverseMappings[(kind, id)] = (parts[1], parts[2]);
            }
        }
    }

    private static void SaveUnlocked()
    {
        var path = GetPath();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var lines = new List<string> { "# kind\townerModGuid\tstableKey\truntimeId" };
        lines.AddRange(Mappings
            .OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => pair.Key + "\t" + pair.Value.ToString(CultureInfo.InvariantCulture)));
        File.WriteAllLines(path, lines);
        dirty = false;
    }

    private static string GetPath()
    {
        return Path.Combine(Paths.ConfigPath, MappingRelativePath);
    }

    internal static void ResetForTests()
    {
        lock (SyncRoot)
        {
            Mappings.Clear();
            ReverseMappings.Clear();
            batchLdbIdsByKind = null;
            batchNextCandidateByKind = null;
            loaded = false;
            dirty = false;
            batchDepth = 0;
        }
    }

    private sealed class StableProtoIdSaveHandler : ICoreSaveHandler
    {
        private const int SaveVersion = 1;

        public void Export(BinaryWriter writer)
        {
            var records = GetMappingsSnapshot();
            writer.Write(SaveVersion);
            writer.Write(records.Count);
            for (var i = 0; i < records.Count; i++)
            {
                var record = records[i];
                writer.Write((int)record.Kind);
                writer.Write(record.OwnerModGuid);
                writer.Write(record.StableKey);
                writer.Write(record.RuntimeId);
            }
        }

        public void Import(BinaryReader reader)
        {
            var version = reader.ReadInt32();
            if (version > SaveVersion)
            {
                DspCore.Logger?.LogWarning($"DSPCore stable proto ID save version {version} is newer than runtime version {SaveVersion}.");
            }

            var count = reader.ReadInt32();
            var mismatches = 0;
            for (var i = 0; i < count; i++)
            {
                var kind = (ProtoKind)reader.ReadInt32();
                var ownerModGuid = reader.ReadString();
                var stableKey = reader.ReadString();
                var savedId = reader.ReadInt32();
                if (TryResolveId(kind, ownerModGuid, stableKey, out var currentId) && currentId != savedId)
                {
                    mismatches++;
                    var subject = $"{kind}:{ownerModGuid}:{stableKey} saveId={savedId} runtimeId={currentId}";
                    DspCore.Logger?.LogWarning($"Save stable proto ID mismatch: {subject}");
                    DspCore.Diagnostics.Warn(
                        ownerModGuid,
                        "proto.stableId.saveMismatch",
                        "Loaded save recorded a different runtime ID for a stable proto key than the current profile mapping.",
                        subject);
                }
            }

            if (mismatches > 0)
            {
                DspCore.Logger?.LogWarning($"Detected {mismatches} stable proto ID mapping mismatch(es) while loading save. Ensure the profile uses the matching DSPCore/StableProtoIds.tsv.");
            }
        }

        public void IntoOtherSave()
        {
        }
    }
}

internal readonly record struct StableProtoMappingRecord(
    ProtoKind Kind,
    string OwnerModGuid,
    string StableKey,
    int RuntimeId);
