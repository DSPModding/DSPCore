namespace DSPCore;

using System;
using System.Collections.Generic;

/// <summary>表示一个原版加工类别或已登记的自定义类别。Identifies a native or registered custom recipe category.</summary>
public readonly record struct RecipeType
{
    /// <summary>自定义类别的限定稳定键，原版类别为空。Gets the qualified stable key for a custom category or null for a native one.</summary>
    public string? Id { get; }

    /// <summary>原版加工类别，自定义类别返回 None。Gets the native recipe type or None for a custom category.</summary>
    public ERecipeType Native { get; }

    internal RecipeType(string id) => Id = id;
    internal RecipeType(ERecipeType native) => Native = native;

    /// <summary>将原版类别或已登记的独立枚举值转换为建筑和配方共用的类别。Converts a native or registered dedicated value to a category for buildings and recipes.</summary>
    public static implicit operator RecipeType(ERecipeType type)
    {
        if (DspCore.GameEnums.TryResolveCategory((int)type, out var category)) return category;
        throw new ArgumentOutOfRangeException(nameof(type));
    }

    internal void Validate()
    {
        if (Id == null ? Native == ERecipeType.None : !DspCore.GameEnums.HasRecipeType(Id))
            throw new ArgumentException("A registered or native recipe type is required.");
    }
}

/// <summary>
/// 描述一个自定义配方类型。
/// Describes a custom recipe type.
/// </summary>
internal sealed record RecipeTypeDescriptor
{
    internal RecipeTypeDescriptor(string Id, string OwnerModGuid, string DisplayName,
        IReadOnlyCollection<int>? RecipeIds = null,
        IReadOnlyCollection<int>? AssemblerItemIds = null, int? customEnumValue = null)
    {
        GameEnumRegistry.ValidateRecipeEnumValue(customEnumValue, nameof(customEnumValue));
        this.Id = Id;
        this.OwnerModGuid = OwnerModGuid;
        this.DisplayName = DisplayName;
        this.RecipeIds = RecipeIds;
        this.AssemblerItemIds = AssemblerItemIds;
        CustomEnumValue = customEnumValue;
    }

    /// <summary>类型标识。Gets the type ID.</summary>
    public string Id { get; internal init; }

    /// <summary>所属模组的 GUID。Gets the owning mod GUID.</summary>
    public string OwnerModGuid { get; internal init; }

    /// <summary>类型显示名称。Gets the type display name.</summary>
    public string DisplayName { get; internal init; }

    /// <summary>关联配方编号。Gets the assigned recipe IDs.</summary>
    public IReadOnlyCollection<int>? RecipeIds { get; internal init; }

    /// <summary>可用的制作器物品编号。Gets the supported assembler item IDs.</summary>
    public IReadOnlyCollection<int>? AssemblerItemIds { get; internal init; }

    /// <summary>指定的游戏枚举值。Gets the optional game enum value.</summary>
    public int? CustomEnumValue { get; internal init; }
}
