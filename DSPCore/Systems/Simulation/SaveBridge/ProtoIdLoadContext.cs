using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DSPCore;

// GameSave.LoadCurrentGame 同步读入世界。列表加载也会调用 GamePrefsData 和 GameHistoryData。
internal static class ProtoIdLoadContext
{
    [ThreadStatic] internal static ProtoIdRemapTable? Current;
    [ThreadStatic] private static bool notified;
    internal static string? Unavailable { get; set; } = "原型导入补丁尚未完成安装";

    internal static void Begin(ProtoIdRemapTable? map)
    {
        if (map?.HasChanges == true && Unavailable != null) throw new InvalidDataException($"无法安全转换存档编号。{Unavailable}");
        Current = map?.HasChanges == true ? map : null;
        notified = false;
    }

    internal static void Notify()
    {
        if (Current == null || notified) return;
        notified = true;
        DspCore.Saves.NotifyRemapped(Current);
    }

    internal static void Clear()
    {
        Current = null;
        notified = false;
        ProtoIdRemapPlanner.End();
    }
}

internal static class ProtoIdRemapPlanner
{
    [ThreadStatic] private static HashSet<(string Owner, string Format)>? formats;
    [ThreadStatic] private static Exception? failure;
    [ThreadStatic] private static int activationCount;

    internal static void Start() => formats = new();
    internal static void End() { formats = null; failure = null; activationCount = 0; }

    internal static void Activate(string owner, string format)
    {
        if (formats == null) throw new InvalidOperationException("Legacy mappings can only be enabled before game import.");
        if (!StableProtoIdRuntime.GetLegacySnapshot().Any(e => e.OwnerModGuid == owner && e.Migration == format))
        {
            failure = new InvalidDataException($"Unknown legacy mapping {owner}/{format}.");
            throw failure;
        }
        formats.Add((owner, format));
        activationCount++; // Repeating an activation still identifies this callback as an inspector.
    }

    internal static void Inspect<T>(string? owner, Action<T> inspect, T value)
    {
        int before = activationCount;
        try { inspect(value); }
        catch (Exception ex)
        {
            if (activationCount != before || (owner != null && StableProtoIdRuntime.GetLegacySnapshot().Any(e => e.OwnerModGuid == owner)))
                failure ??= ex;
            throw;
        }
    }

    internal static ProtoIdRemapTable? Finish(ProtoIdRemapTable? initial)
    {
        try
        {
            if (failure != null) throw new InvalidDataException("历史编号来源检查失败。", failure);
            if (formats == null || formats.Count == 0) return initial;
            var current = ProtoIds.GetSnapshot();
            var entries = initial?.Saved.Entries.ToList() ?? new List<ProtoIdEntry>();
            var rules = StableProtoIdRuntime.GetLegacySnapshot().Where(e => formats.Contains((e.OwnerModGuid, e.Migration))).ToArray();
            ProtoIdEntry Target(ProtoKind kind, string owner, string key) => current.Find((kind, owner, key)) ??
                StableProtoIdRuntime.ResolveAlias(new ProtoIdEntry(kind, owner, key, 1)) ??
                throw new InvalidDataException($"Missing legacy target {kind} {owner}:{key}.");
            // Index by current identity, retaining the original names and numbers in the saved snapshot.
            var savedIds = entries.ToDictionary(e => Target(e.Kind, e.OwnerModGuid, e.StableKey).Identity, e => e.RuntimeId);
            foreach (var rule in rules.Where(e => e.ItemKey == null))
            {
                var target = Target(rule.Kind, rule.OwnerModGuid, rule.StableKey);
                if (savedIds.TryGetValue(target.Identity, out int existing))
                {
                    if (existing == rule.SavedId) continue;
                    throw new InvalidDataException($"Conflicting legacy IDs for {target.Identity}: {existing} and {rule.SavedId}.");
                }
                savedIds.Add(target.Identity, rule.SavedId);
                entries.Add(target with { RuntimeId = rule.SavedId });
            }
            var saved = new ProtoIdSnapshot(entries);
            var models = new Dictionary<(int Item, int Model), int>();
            foreach (var rule in rules.Where(e => e.ItemKey != null))
            {
                var item = Target(ProtoKind.Item, rule.OwnerModGuid, rule.ItemKey!);
                var model = Target(ProtoKind.Model, rule.OwnerModGuid, rule.StableKey);
                if (!savedIds.TryGetValue(item.Identity, out int oldItem))
                {
                    oldItem = item.RuntimeId;
                    if (saved.Find(ProtoKind.Item, oldItem) != null)
                        throw new InvalidDataException($"Conflicting legacy building item {oldItem}.");
                }
                if (rule.SavedId > ProtoIdAllocationPolicy.Maximum(ProtoKind.Model) - model.Count + 1)
                    throw new InvalidDataException($"Invalid legacy model range {rule.SavedId} + {model.Count}.");
                for (int i = 0; i < model.Count; i++)
                {
                    var key = (oldItem, rule.SavedId + i);
                    int target = model.RuntimeId + i;
                    if (models.TryGetValue(key, out int existing) && existing != target)
                        throw new InvalidDataException($"Conflicting legacy building models for {key}: {existing} and {target}.");
                    models[key] = target;
                }
            }
            return new ProtoIdRemapTable(saved, current, StableProtoIdRuntime.ResolveAlias, models);
        }
        finally { End(); }
    }
}
