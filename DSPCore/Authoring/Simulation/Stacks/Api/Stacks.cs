using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 物品堆叠能力的短入口。
/// Short entry point for item stack capabilities.
/// </summary>
public static class Stacks
{
    /// <summary>
    /// 注册一个堆叠修饰器，在下一次刷新时生效。
    /// Registers a stack modifier that takes effect on the next refresh.
    /// </summary>
    /// <param name="mod">已绑定的模组。Bound mod.</param>
    /// <param name="id">模组内唯一 ID。Mod-unique ID.</param>
    /// <param name="scope">生效容器范围。Effective container scope.</param>
    /// <param name="kind">计算方式。Calculation kind.</param>
    /// <param name="value">计算数值。Numeric value.</param>
    /// <param name="itemId">可选物品 ID 限定。Optional item ID restriction.</param>
    /// <param name="itemType">可选物品类型限定。Optional item type restriction.</param>
    /// <param name="predicate">可选物品自定义条件。Optional custom item condition.</param>
    /// <param name="isEnabled">可选启用条件，刷新时求值。Optional enabled condition evaluated on refresh.</param>
    public static void StackModifier(
        this ModContext mod,
        string id,
        StackScope scope,
        StackModifierKind kind,
        double value,
        int? itemId = null,
        EItemType? itemType = null,
        Func<ItemProto, bool>? predicate = null,
        Func<bool>? isEnabled = null)
    {
        DspCore.Stacks.Register(id, mod?.Guid ?? throw new ArgumentNullException(nameof(mod)), scope, kind, value, itemId, itemType, predicate, isEnabled);
    }

    /// <summary>
    /// 重新求值启用条件和生效顺序，配置项变化或运行期开关切换后调用。
    /// Re-evaluates enabled conditions and effective order after option or runtime toggles change.
    /// </summary>
    public static void Refresh()
    {
        DspCore.Stacks.Refresh();
    }

    /// <summary>
    /// 计算指定物品的有效堆叠容量，用于界面提示或作者自检。
    /// Computes the effective stack capacity of an item for UI hints or author checks.
    /// </summary>
    /// <param name="proto">物品 Proto。Item proto.</param>
    /// <param name="scope">目标容器范围。Target container scope.</param>
    /// <returns>有效容量。Effective capacity.</returns>
    public static int GetCapacity(ItemProto proto, StackScope scope)
    {
        return DspCore.Stacks.ResolveCapacity(proto, scope);
    }

    /// <summary>
    /// 返回按生效顺序排列的修改器描述行。
    /// Returns modifier description lines in effective order.
    /// </summary>
    /// <returns>描述行。Description lines.</returns>
    public static IReadOnlyList<string> Describe()
    {
        return DspCore.Stacks.Describe();
    }
}
