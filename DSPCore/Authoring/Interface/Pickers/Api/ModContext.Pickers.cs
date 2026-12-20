using System;

namespace DSPCore;

/// <summary>为当前模组配置原版选择器。Configures vanilla pickers for the bound mod.</summary>
public static class PickerExtensions
{
    /// <summary>开始配置一次物品选择。Starts configuring an item selection.</summary>
    public static PickerSelection<ItemProto> PickItem(this ModContext mod) =>
        new(mod?.Guid ?? throw new ArgumentNullException(nameof(mod)), PickerKind.Item);

    /// <summary>开始配置一次配方选择。Starts configuring a recipe selection.</summary>
    public static PickerSelection<RecipeProto> PickRecipe(this ModContext mod) =>
        new(mod?.Guid ?? throw new ArgumentNullException(nameof(mod)), PickerKind.Recipe);

    /// <summary>选择原版编码的信号 ID，取消时返回空值。Selects an encoded vanilla signal ID, returning null on cancellation.</summary>
    public static PickerSelection<int?> PickSignal(this ModContext mod) =>
        new(mod?.Guid ?? throw new ArgumentNullException(nameof(mod)), PickerKind.Signal);
}
