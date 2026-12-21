using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>设置堆叠修饰器的物品筛选和生效条件。Configures item filters and activation for a stack modifier.</summary>
public sealed class StackModifierOptions
{
    internal StackModifierOptions() { }
    /// <summary>限定物品编号。Restricts the item ID.</summary>
    public int? ItemId { get; set; }
    /// <summary>限定物品类型。Restricts the item type.</summary>
    public EItemType? ItemType { get; set; }
    /// <summary>附加物品筛选条件。Applies an additional item filter.</summary>
    public Func<ItemProto, bool>? Predicate { get; set; }
    /// <summary>刷新时判断是否启用，默认启用。Evaluated on refresh and enabled by default.</summary>
    public Func<bool>? IsEnabled { get; set; }
}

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
    /// <param name="modifier">计算方式和数值。Calculation kind and value.</param>
    /// <param name="configure">设置可选条件。Configures optional filters.</param>
    public static void RegisterStackModifier(this ModContext mod, string id, StackScope scope,
        (StackModifierKind Kind, double Value) modifier, Action<StackModifierOptions>? configure = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        var options = new StackModifierOptions();
        configure?.Invoke(options);
        DspCore.Stacks.Register(id, mod.Guid, scope, modifier.Kind, modifier.Value, options.ItemId, options.ItemType, options.Predicate, options.IsEnabled);
    }

    /// <summary>
    /// 重新求值启用条件和生效顺序，配置项变化或运行期开关切换后调用。
    /// Re-evaluates enabled conditions and effective order after option or runtime toggles change.
    /// </summary>
    public static void RefreshStacks(this ModContext mod)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        Refresh();
    }

    internal static void Refresh()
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
    public static int GetStackCapacity(this ItemProto proto, StackScope scope)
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
