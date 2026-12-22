namespace DSPCore;

using System.Collections.Generic;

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
