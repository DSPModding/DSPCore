using System.Collections.Generic;

namespace DSPCore;

public static partial class ModExtensions
{
    /// <summary>
    /// 按原版分类（1–9）声明已有物品，加载结束时按模组分组排布。
    /// Declares an existing item in vanilla category 1–9 for grouped placement at the end of loading.
    /// </summary>
    public static bool RegisterBuildBarItem(this ModContext mod, int category, ItemProto item) =>
        mod != null && DspCore.BuildBar.DeclareItem(mod.Guid, category, item);

    /// <summary>
    /// 为已有物品请求固定槽位；冲突或参数非法时返回 false 并记录诊断。
    /// Requests a fixed slot for an existing item; returns false and records a diagnostic on conflict or invalid arguments.
    /// </summary>
    public static bool BindBuildBar(this ModContext mod, BuildBarSlot slot,
        int itemId, BuildBarConflictPolicy conflictPolicy = BuildBarConflictPolicy.KeepExisting)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        var result = DspCore.BuildBar.BindQuickBarWithResult(slot, itemId, conflictPolicy);
        if (result.Applied) return true;
        mod.Warn("buildbar.bind.failed",
            $"Build bar {result.Slot.Category}/{result.Slot.Row}/{result.Slot.Index}: {result.Status} " +
            $"(requested {result.RequestedItemId}, existing {result.ExistingItemId}).");
        return false;
    }
}

internal static class BuildBar
{
    /// <summary>
    /// 获取所有建造栏绑定；仅内部查询使用。
    /// Gets all build bar bindings; internal queries only.
    /// </summary>
    internal static IReadOnlyDictionary<BuildBarSlot, int> GetAll()
    {
        return DspCore.BuildBar.GetAll();
    }

    /// <summary>
    /// 设置玩家自定义建造栏覆盖；itemId 为 0 时表示玩家显式清空槽位，仅内部玩家交互使用。
    /// Sets a player-defined build bar override; itemId 0 explicitly empties the slot, internal player interactions only.
    /// </summary>
    internal static bool SetPlayerOverride(this BuildBarSlot slot, int itemId)
    {
        return DspCore.BuildBar.SetPlayerOverride(slot, itemId);
    }

    /// <summary>
    /// 清除一个玩家自定义建造栏覆盖；仅内部玩家交互使用。
    /// Clears a player-defined build bar override; internal player interactions only.
    /// </summary>
    internal static bool ClearPlayerOverride(this BuildBarSlot slot)
    {
        return DspCore.BuildBar.ClearPlayerOverride(slot);
    }

    /// <summary>
    /// 获取作者默认绑定叠加玩家覆盖后的有效建造栏绑定；仅内部查询使用。
    /// Gets effective build bar bindings after applying player overrides on top of author defaults; internal queries only.
    /// </summary>
    internal static IReadOnlyDictionary<BuildBarSlot, int> GetEffectiveBindings()
    {
        return DspCore.BuildBar.GetEffectiveBindings();
    }
}
