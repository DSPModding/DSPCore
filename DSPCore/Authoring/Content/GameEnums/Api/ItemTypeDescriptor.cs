namespace DSPCore;

using System.Collections.Generic;

/// <summary>
/// 描述一个自定义物品类型。
/// Describes a custom item type.
/// </summary>
/// <param name="Id">物品类型 ID。Item type id.</param>
/// <param name="OwnerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
/// <param name="DisplayName">显示名称。Display name.</param>
/// <param name="ItemIds">归属此类型的物品 ID。Item ids that belong to this type.</param>
public sealed record ItemTypeDescriptor(
    string Id,
    string OwnerModGuid,
    string DisplayName,
    IReadOnlyCollection<int>? ItemIds)
{
    /// <summary>指定独立的物品数值，省略时使用 100。Selects a distinct item value, defaulting to 100.</summary>
    /// <param name="Id">类型 ID。Type ID.</param>
    /// <param name="OwnerModGuid">所属模组。Owning mod.</param>
    /// <param name="DisplayName">显示名称。Display name.</param>
    /// <param name="ItemIds">物品编号。Item IDs.</param>
    /// <param name="customEnumValue">自定义 EItemType 值（12..255）；留空使用 100。Custom EItemType value (12..255); defaults to 100 when omitted.</param>
    public ItemTypeDescriptor(string Id, string OwnerModGuid, string DisplayName, IReadOnlyCollection<int>? ItemIds = null,
        int? customEnumValue = null)
        : this(Id, OwnerModGuid, DisplayName, ItemIds)
    {
        GameEnumRegistry.ValidateItemEnumValue(customEnumValue, nameof(customEnumValue));
        CustomEnumValue = customEnumValue;
    }

    /// <summary>获取可选的游戏物品类型数值。Gets the optional numeric item type.</summary>
    public int? CustomEnumValue { get; init; }
}
