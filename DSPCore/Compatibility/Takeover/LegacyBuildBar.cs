using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

internal static class LegacyBuildBar
{
    private const string Lower = LegacyPluginGuids.LdbTool;
    private const string Upper = LegacyPluginGuids.BuildBarTool;

    // Before VFPreload the original dictionary resolves repeated writes and late item IDs.
    internal static bool SetBuildBar(int __0, int __1, int __2, bool ___Finshed)
    {
        if (!___Finshed) return true;
        try
        {
            var pending = new List<(BuildBarSlot Slot, int Id)>();
            if (!CollectLower(pending, __0, __1, __2)) return true;
            Project(pending);
            TakeoverRegistry.Default.Routed(Lower, "SetBuildBar -> row 1", "buildBar");
            return false;
        }
        catch (Exception ex) { TakeoverRegistry.Default.Fallback(Lower, ex.Message, "buildBar"); return true; }
    }

    internal static void Flush(Dictionary<int, Dictionary<int, int>> ___BuildBarDict)
    {
        try
        {
            var accepted = new List<(BuildBarSlot Slot, int Id)>();
            foreach (var category in ___BuildBarDict.ToArray())
            foreach (var pair in category.Value.ToArray())
                CollectLower(accepted, category.Key, pair.Key, pair.Value);
            if (accepted.Count == 0) return;
            Project(accepted);
            foreach (var (slot, item) in accepted)
                if (___BuildBarDict.TryGetValue(slot.Category, out var row) && row.TryGetValue(slot.Index, out var id) && id == item)
                    row.Remove(slot.Index);
            TakeoverRegistry.Default.Routed(Lower, "SetBuildBar queue -> row 1", "buildBar");
        }
        catch (Exception ex) { TakeoverRegistry.Default.Fallback(Lower, ex.Message, "buildBar"); }
    }

    private static bool CollectLower(List<(BuildBarSlot Slot, int Id)> pending, int category, int index, int item)
    {
        var slot = new BuildBarSlot(category, 1, index);
        if (category <= 12 && BuildBarRuntime.CanProjectDefault(slot) && item is > 0 and < 12000 &&
            LDB.items.Select(item) is { } proto && proto.BuildIndex % 100 is not (>= 20 and <= 32))
        {
            pending.Add((slot, item));
            return true;
        }
        TakeoverRegistry.Default.Fallback(Lower, $"SetBuildBar {category}/{index}: unsupported, missing or occupied", "buildBar");
        return false;
    }

    private static bool ValidItem(int id) => id > 0 && id < 12000 && LDB.items.Select(id) != null;

    private static void Project(List<(BuildBarSlot Slot, int Id)> pending)
    {
        var applied = new List<BuildBarBindResult>(pending.Count);
        try
        {
            foreach (var (slot, item) in pending)
            {
                var result = DspCore.BuildBar.BindQuickBarWithResult(slot, item);
                if (!result.Applied) throw new InvalidOperationException($"Build bar {slot} is {result.Status}");
                applied.Add(result);
            }
            BuildBarRuntime.Apply();
            var defaults = DspCore.BuildBar.GetAll();
            foreach (var (slot, item) in pending)
                if (!defaults.TryGetValue(slot, out var id) || id != item || !BuildBarRuntime.IsProjected(slot))
                    throw new InvalidOperationException($"Build bar projection unavailable for {slot}");
        }
        catch
        {
            foreach (var result in applied) DspCore.BuildBar.UndoNewBinding(result);
            throw;
        }
    }

    // PostLoadData turns queued IDs into a second UI for the entire category. Never split
    // a category between renderers. Keep the original IDs for subsequent duplicate checks.
    internal static void BeforePostLoad(ref int[,] ___protoIds, ItemProto[,] ___protos, bool[] ___extendedCategories,
        bool ___forceShowAllButtons, bool ___RebindBuildBarCompatibility, out (int[,] Original, int[,] Filtered)? __state)
    {
        __state = null;
        try
        {
            if (___forceShowAllButtons || ___RebindBuildBarCompatibility || ___protoIds.GetLength(0) != 16 ||
                ___protoIds.GetLength(1) != 13 || ___protos.GetLength(0) != 16 || ___protos.GetLength(1) != 13 ||
                ___extendedCategories.Length != 16)
            {
                TakeoverRegistry.Default.Fallback(Upper, "PostLoadData: custom UI or unexpected table", "buildBar");
                return;
            }
            var blocked = (bool[])___extendedCategories.Clone();
            foreach (var item in LDB.items.dataArray)
            {
                if (item == null || item.BuildIndex <= 0) continue;
                var category = item.BuildIndex / 100;
                if (category < blocked.Length && item.BuildIndex % 100 is >= 20 and <= 32) blocked[category] = true;
            }
            var defaults = DspCore.BuildBar.GetAll();
            int[,]? filtered = null;
            var accepted = new List<(BuildBarSlot Slot, int Id)>();
            for (var category = 1; category <= 12; category++)
            {
                var supported = !blocked[category] && category <= BuildBarRegistry.MaxExtendedCategory;
                var pending = new List<(BuildBarSlot Slot, int Id)>();
                for (var index = 0; index <= 12; index++)
                {
                    if (___protos[category, index] != null) supported = false;
                    var id = ___protoIds[category, index];
                    if (id <= 0) continue;
                    var slot = new BuildBarSlot(category, 2, index);
                    if (index is < 1 or > 10 || !BuildBarRuntime.CanProjectDefault(slot) || !ValidItem(id) ||
                        (defaults.TryGetValue(slot, out var existing) && existing != id)) supported = false;
                    pending.Add((slot, id));
                }
                if (pending.Count == 0) continue;
                if (!supported)
                {
                    TakeoverRegistry.Default.Fallback(Upper, $"PostLoadData: unsupported or occupied category {category}", "buildBar");
                    continue;
                }
                filtered ??= (int[,])___protoIds.Clone();
                foreach (var entry in pending)
                {
                    accepted.Add(entry);
                    filtered[category, entry.Slot.Index] = 0;
                }
            }
            if (filtered == null) return;
            Project(accepted);
            __state = (___protoIds, filtered);
            ___protoIds = filtered;
            TakeoverRegistry.Default.Routed(Upper, "PostLoadData -> row 2", "buildBar");
        }
        catch (Exception ex) { TakeoverRegistry.Default.Fallback(Upper, ex.Message, "buildBar"); }
    }

    internal static void AfterPostLoad(ref int[,] ___protoIds, (int[,] Original, int[,] Filtered)? __state)
    {
        if (__state is not { } state || !ReferenceEquals(___protoIds, state.Filtered)) return;
        for (var category = 0; category < 16; category++)
        for (var index = 0; index < 13; index++)
            if (state.Original[category, index] == 0 && state.Filtered[category, index] > 0)
                state.Original[category, index] = state.Filtered[category, index];
        ___protoIds = state.Original;
    }
}
