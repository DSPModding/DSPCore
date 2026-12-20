using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者侧建造栏入口。
/// Author-facing build bar entry point.
/// </summary>
public static class BuildBar
{
    /// <summary>
    /// 按原版分类（1–9）声明已有物品，加载结束时按模组分组排布。
    /// Declares an existing item in vanilla category 1–9 for grouped placement at the end of loading.
    /// </summary>
    public static bool AddToBuildBar(this ModContext mod, int category, ItemProto item) =>
        mod != null && DspCore.BuildBar.DeclareItem(mod.Guid, category, item);

    /// <summary>为指定物品编号请求固定槽位并返回冲突详情。Requests a fixed slot for an item ID and returns the conflict details.</summary>
    public static BuildBarBindResult BindQuickBarWithResult(this ModContext mod, int category, int row, int index,
        int itemId, BuildBarConflictPolicy conflictPolicy = BuildBarConflictPolicy.KeepExisting)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        return DspCore.BuildBar.BindQuickBarWithResult(category, row, index, itemId, conflictPolicy);
    }

    /// <summary>
    /// 获取所有建造栏绑定。
    /// Gets all build bar bindings.
    /// </summary>
    public static IReadOnlyDictionary<BuildBarSlot, int> GetAll()
    {
        return DspCore.BuildBar.GetAll();
    }

    /// <summary>
    /// 设置玩家自定义建造栏覆盖；itemId 为 0 时表示玩家显式清空槽位。
    /// Sets a player-defined build bar override; itemId 0 explicitly empties the slot.
    /// </summary>
    /// <param name="category">建造栏分类，从 1 开始。Build bar category, starting from 1.</param>
    /// <param name="row">建造栏行号，从 1 开始。Build bar row, starting from 1.</param>
    /// <param name="index">按钮索引，从 1 开始。Button index, starting from 1.</param>
    /// <param name="itemId">物品 ID；传 0 表示玩家显式清空该槽位。Item id; pass 0 to explicitly empty this slot.</param>
    /// <returns>覆盖被接受时返回 true。Returns true when the override is accepted.</returns>
    public static bool SetPlayerOverride(int category, int row, int index, int itemId)
    {
        return DspCore.BuildBar.SetPlayerOverride(category, row, index, itemId);
    }

    /// <summary>
    /// 设置玩家自定义建造栏覆盖；itemId 为 0 时表示玩家显式清空槽位。
    /// Sets a player-defined build bar override; itemId 0 explicitly empties the slot.
    /// </summary>
    public static bool SetPlayerOverride(BuildBarSlot slot, int itemId)
    {
        return DspCore.BuildBar.SetPlayerOverride(slot, itemId);
    }

    /// <summary>
    /// 清除一个玩家自定义建造栏覆盖。
    /// Clears a player-defined build bar override.
    /// </summary>
    public static bool ClearPlayerOverride(BuildBarSlot slot)
    {
        return DspCore.BuildBar.ClearPlayerOverride(slot);
    }

    /// <summary>
    /// 获取作者默认绑定叠加玩家覆盖后的有效建造栏绑定。
    /// Gets effective build bar bindings after applying player overrides on top of author defaults.
    /// </summary>
    public static IReadOnlyDictionary<BuildBarSlot, int> GetEffectiveBindings()
    {
        return DspCore.BuildBar.GetEffectiveBindings();
    }
}
