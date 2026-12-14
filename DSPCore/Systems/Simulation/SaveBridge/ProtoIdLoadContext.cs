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

    internal static void Start() => formats = new();
    internal static void End() { formats = null; failure = null; }

    internal static void Activate(string owner, string format)
    {
        if (formats == null) throw new InvalidOperationException("Legacy mappings can only be enabled before game import.");
        if (!StableProtoIdRuntime.Legacy.Any(e => e.OwnerModGuid == owner && e.Migration == format))
        {
            failure = new InvalidDataException($"Unknown legacy mapping {owner}/{format}.");
            throw failure;
        }
        formats.Add((owner, format));
    }

    internal static void InspectionFailed(Exception ex)
    {
        if (formats?.Count > 0) failure = ex;
    }

    internal static ProtoIdRemapTable? Finish(ProtoIdRemapTable? initial)
    {
        try
        {
            if (failure != null) throw new InvalidDataException("历史编号来源检查失败。", failure);
            if (formats == null || formats.Count == 0) return initial;
            var current = ProtoIds.GetSnapshot();
            var entries = initial?.Saved.Entries.ToList() ?? new List<ProtoIdEntry>();
            var rules = StableProtoIdRuntime.Legacy.Where(e => formats.Contains((e.OwnerModGuid, e.Migration))).ToArray();
            ProtoIdEntry Target(ProtoKind kind, string owner, string key) => current.Find((kind, owner, key)) ??
                StableProtoIdRuntime.ResolveAlias(new ProtoIdEntry(kind, owner, key, 1)) ??
                throw new InvalidDataException($"Missing legacy target {kind} {owner}:{key}.");
            foreach (var rule in rules.Where(e => e.ItemKey == null))
            {
                var target = Target(rule.Kind, rule.OwnerModGuid, rule.StableKey);
                var existing = entries.FirstOrDefault(e => e.Identity == target.Identity);
                if (existing != null && existing.RuntimeId == rule.SavedId) continue;
                entries.Add(target with { RuntimeId = rule.SavedId });
            }
            var saved = new ProtoIdSnapshot(entries);
            var models = new Dictionary<(int Item, int Model), int>();
            foreach (var rule in rules.Where(e => e.ItemKey != null))
            {
                var item = Target(ProtoKind.Item, rule.OwnerModGuid, rule.ItemKey!);
                var model = Target(ProtoKind.Model, rule.OwnerModGuid, rule.StableKey);
                int oldItem = entries.FirstOrDefault(e => e.Identity == item.Identity)?.RuntimeId ?? item.RuntimeId;
                if (saved.Find(ProtoKind.Item, oldItem) is { } occupant && occupant.Identity != item.Identity)
                    throw new InvalidDataException($"Conflicting legacy building item {oldItem}.");
                if (rule.SavedId != model.RuntimeId) models.Add((oldItem, rule.SavedId), model.RuntimeId);
            }
            return new ProtoIdRemapTable(saved, current, StableProtoIdRuntime.ResolveAlias, models);
        }
        finally { End(); }
    }
}
