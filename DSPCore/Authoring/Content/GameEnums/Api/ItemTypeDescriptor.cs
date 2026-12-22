namespace DSPCore;

using System.Collections.Generic;

/// <summary>
/// 描述一个自定义物品类型。
/// Describes a custom item type.
/// </summary>
internal sealed record ItemTypeDescriptor
{
    internal ItemTypeDescriptor(string Id, string OwnerModGuid, string DisplayName,
        IReadOnlyCollection<int>? ItemIds = null, int? customEnumValue = null)
    {
        GameEnumRegistry.ValidateItemEnumValue(customEnumValue, nameof(customEnumValue));
        this.Id = Id;
        this.OwnerModGuid = OwnerModGuid;
        this.DisplayName = DisplayName;
        this.ItemIds = ItemIds;
        CustomEnumValue = customEnumValue;
    }

    /// <summary>类型标识。Gets the type ID.</summary>
    public string Id { get; internal init; }

    /// <summary>所属模组的 GUID。Gets the owning mod GUID.</summary>
    public string OwnerModGuid { get; internal init; }

    /// <summary>类型显示名称。Gets the type display name.</summary>
    public string DisplayName { get; internal init; }

    /// <summary>关联物品编号。Gets the assigned item IDs.</summary>
    public IReadOnlyCollection<int>? ItemIds { get; internal init; }

    /// <summary>指定的游戏枚举值。Gets the optional game enum value.</summary>
    public int? CustomEnumValue { get; internal init; }
}
