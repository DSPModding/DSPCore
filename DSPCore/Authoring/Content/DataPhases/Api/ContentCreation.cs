using System;

namespace DSPCore;

internal static class TextIconTag
{
    internal static string Require(string tag)
    {
        if (tag == null) throw new ArgumentNullException(nameof(tag));
        if (tag.Length is < 1 or > 6) throw new ArgumentException("Icon tags require 1–6 ASCII letters or digits.", nameof(tag));
        foreach (var c in tag)
            if (c is not (>= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9'))
                throw new ArgumentException("Icon tags accept only ASCII letters and digits.", nameof(tag));
        return tag;
    }
}

/// <summary>将物品和数量配对，供配方与研究消耗使用。Pairs an item with its quantity for recipes and research costs.</summary>
public readonly struct ItemAmount
{
    internal readonly int Id;
    internal readonly string? Key;
    internal readonly int Count;
    internal readonly ItemProto? Product;

    /// <summary>使用游戏物品编号。Uses a game item ID.</summary>
    public ItemAmount(int itemId, int count = 1)
    {
        if (itemId is <= 0 or >= 12000) throw new ArgumentOutOfRangeException(nameof(itemId));
        if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
        Id = itemId;
        Count = count;
    }

    /// <summary>引用本模组或跨模组的稳定物品键。References a local or qualified stable item key.</summary>
    public ItemAmount(string key, int count = 1)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("An item key is required.", nameof(key));
        if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
        Key = key.Trim();
        Count = count;
    }

    /// <summary>使用已登记物品。Uses a registered item.</summary>
    public ItemAmount(ItemProto item, int count = 1) : this(item?.ID ?? throw new ArgumentNullException(nameof(item)), count) => Product = item;

    /// <summary>直接引用构建器创建的物品。References the item created by a builder.</summary>
    public ItemAmount(ItemProtoBuilder item, int count = 1) : this(item?.Proto ?? throw new ArgumentNullException(nameof(item)), count) { }

    internal static void Validate(ItemAmount[] entries, string parameter)
    {
        if (entries == null) throw new ArgumentNullException(parameter);
        if (entries.Length == 0) throw new ArgumentException("At least one item is required.", parameter);
        foreach (var entry in entries)
            if (entry.Count <= 0) throw new ArgumentException("An item amount is uninitialized.", parameter);
    }
}

/// <summary>固定研究消耗，区分每哈希点数与物品总量。Defines a fixed research cost in points per hash or total items.</summary>
public sealed class ResearchCost
{
    private readonly ItemAmount[] items;
    private readonly long hashes;

    private ResearchCost(long hashes, ItemAmount[] items)
    {
        this.hashes = hashes;
        this.items = items;
    }

    /// <summary>指定哈希总量和每哈希消耗点数，每件物品有 3600 点。Uses total hashes and points per hash with 3600 points per item.</summary>
    public static ResearchCost Hash(long hashes, params ItemAmount[] points)
    {
        if (hashes <= 0) throw new ArgumentOutOfRangeException(nameof(hashes));
        ItemAmount.Validate(points, nameof(points));
        foreach (var entry in points)
            if (hashes > long.MaxValue / entry.Count) throw new ArgumentOutOfRangeException(nameof(hashes));
        return new ResearchCost(hashes, (ItemAmount[])points.Clone());
    }

    /// <summary>按每秒 60 哈希和物品总量换算，不能精确表示时拒绝。Converts total items at 60 hashes per second and rejects inexact costs.</summary>
    public static ResearchCost Seconds(int seconds, params ItemAmount[] totals)
    {
        if (seconds <= 0) throw new ArgumentOutOfRangeException(nameof(seconds));
        ItemAmount.Validate(totals, nameof(totals));
        var hashes = 60L * seconds;
        var points = new ItemAmount[totals.Length];
        for (int i = 0; i < totals.Length; i++)
        {
            var item = totals[i];
            long total = 3600L * item.Count;
            if (total % hashes != 0 || total / hashes > int.MaxValue)
                throw new ArgumentException($"Cost at index {i} cannot be represented as whole points per hash in {seconds} seconds.", nameof(totals));
            int rate = (int)(total / hashes);
            points[i] = item.Key == null ? new ItemAmount(item.Id, rate) : new ItemAmount(item.Key, rate);
        }
        return new ResearchCost(hashes, points);
    }

    internal void Apply(TechProtoBuilder tech)
    {
        tech.HashNeeded(hashes);
        foreach (var item in items)
            if (item.Key == null) tech.Matrix(item.Id, item.Count);
            else tech.Matrix(item.Key, item.Count);
    }
}

public sealed partial class ProtoPhaseContext
{
    /// <summary>创建指定格位的物品，零格位显式隐藏。Creates an item in the supplied grid cell, with zero explicitly hiding it.</summary>
    public ItemProtoBuilder CreateItem(ProtoStableId stableId, EItemType type, int stackSize, string iconPath, string iconTag, int gridIndex)
    {
        ValidateItem(type, stackSize, iconPath, iconTag, gridIndex);
        return CreateItem(stableId).Type(type).StackSize(stackSize).IconTag(iconTag).Icon(iconPath)
            .Configure(item => item.GridIndex = gridIndex);
    }

    /// <summary>创建格位为零的隐藏物品，可按需追加图标和标签。Creates a hidden item at grid index zero with an optional icon and tag.</summary>
    public ItemProtoBuilder CreateHiddenItem(ProtoStableId stableId, EItemType type, int stackSize)
    {
        ValidateItem(type, stackSize, null, null, 0, hidden: true);
        return CreateItem(stableId).Type(type).StackSize(stackSize).Configure(item => item.GridIndex = 0);
    }

    /// <summary>用独立预制体和物品展示信息创建建筑。Creates a building from a prefab and its item presentation.</summary>
    public ItemProtoBuilder CreateBuilding(ProtoStableId stableId, string prefabPath, int stackSize, string iconPath, string iconTag, int gridIndex)
    {
        ValidateItem(EItemType.Production, stackSize, iconPath, iconTag, gridIndex);
        return CreateBuilding(stableId, prefabPath).StackSize(stackSize).IconTag(iconTag).Icon(iconPath)
            .Configure(item => item.GridIndex = gridIndex);
    }

    internal static void ValidateItem(EItemType type, int stackSize, string? iconPath, string? iconTag, int gridIndex, bool hidden = false)
    {
        if ((int)type is <= 0 or GameEnums.CustomItemTypeValue ||
            !Enum.IsDefined(typeof(EItemType), type) && !DspCore.GameEnums.TryGetItemTypeByValue((int)type, out _))
            throw new ArgumentOutOfRangeException(nameof(type));
        if (stackSize <= 0) throw new ArgumentOutOfRangeException(nameof(stackSize));
        if ((!hidden || !string.IsNullOrEmpty(iconPath)) && string.IsNullOrWhiteSpace(iconPath))
            throw new ArgumentException("An icon path is required.", nameof(iconPath));
        if (!hidden || !string.IsNullOrEmpty(iconTag)) TextIconTag.Require(iconTag!);
        if (gridIndex != 0 && (gridIndex < 1101 || gridIndex / 100 % 10 == 0 || gridIndex % 100 == 0))
            throw new ArgumentOutOfRangeException(nameof(gridIndex));
    }

    /// <summary>按原料和产物数组创建配方，以稳定键命名并默认继承首产物格位。Creates a recipe named by its stable key and defaults to its first product’s grid cell.</summary>
    public RecipeProtoBuilder CreateRecipe(ProtoStableId stableId, RecipeType type, double seconds, ItemAmount[] inputs, ItemAmount[] outputs)
    {
        ProtoRegistrationRuntime.CheckContext(this);
        type.Validate();
        int ticks = RecipeProtoBuilder.ToTicks(seconds);
        ItemAmount.Validate(inputs, nameof(inputs));
        ItemAmount.Validate(outputs, nameof(outputs));
        if (type.Native == ERecipeType.Fractionate && (inputs.Length != 1 || outputs.Length != 1))
            throw new ArgumentException("Fractionation requires exactly one input and one output.");
        // The vanilla execution tables need a native basis until the validated category is projected.
        var recipe = CreateRecipe(stableId, type.Id == null ? type.Native : ERecipeType.Assemble, ticks);
        ProtoBuilderResolutionRuntime.Stage(recipe.Proto);
        if (type.Id != null) recipe.RecipeType(type.Id);
        foreach (var input in inputs)
            if (input.Key == null) recipe.Input(input.Id, input.Count);
            else recipe.Input(input.Key, input.Count);
        foreach (var output in outputs)
            if (output.Key == null) recipe.Output(output.Id, output.Count);
            else recipe.Output(output.Key, output.Count);
        var first = outputs[0];
        var product = first.Product ?? (first.Key == null ? Access.FindItem(first.Id) : TryGetItem(first.Key, out var item) ? item : null);
        if (product != null) recipe.InheritPresentation(product);
        else ProtoBuilderResolutionRuntime.Defer(recipe.Proto, () =>
        {
            if (recipe.Proto.Results.Length == 0 || LDB.items.Select(recipe.Proto.Results[0]) is not { } resolved) return;
            if (recipe.Proto.GridIndex == 0 && !recipe.ExplicitGrid) recipe.Proto.GridIndex = resolved.GridIndex;
            if (string.IsNullOrEmpty(recipe.Proto.Description)) recipe.Proto.Description = resolved.Description;
            if (string.IsNullOrEmpty(recipe.Proto.IconTag)) recipe.Proto.IconTag = resolved.IconTag;
        });
        return recipe;
    }

    /// <summary>创建有明确研究消耗的科技，名称键默认为稳定键。Creates a technology with an explicit research cost and its stable key as the default name key.</summary>
    public TechProtoBuilder CreateTech(ProtoStableId stableId, ResearchCost cost)
    {
        ProtoRegistrationRuntime.CheckContext(this);
        if (cost == null) throw new ArgumentNullException(nameof(cost));
        var tech = CreateTech(stableId);
        ProtoBuilderResolutionRuntime.Stage(tech.Proto);
        cost.Apply(tech);
        return tech;
    }
}
