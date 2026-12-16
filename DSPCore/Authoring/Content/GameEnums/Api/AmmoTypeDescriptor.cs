using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 描述一个自定义弹药类型及其归属物品。
/// Describes a custom ammo type and the items that belong to it.
/// </summary>
/// <param name="Id">弹药类型稳定 ID。Stable ammo type ID.</param>
/// <param name="OwnerModGuid">所属模组 GUID。Owning mod GUID.</param>
/// <param name="DisplayName">显示名称或本地化键。Display name or localization key.</param>
/// <param name="ItemIds">归属此弹药类型的物品 ID 集合。Item IDs assigned to this ammo type.</param>
/// <param name="CustomEnumValue">可选独立 EAmmoType 枚举字节值（7..255）；留空则使用 100。Optional distinct EAmmoType byte value (7..255); defaults to 100.</param>
public sealed record AmmoTypeDescriptor(
    string Id,
    string OwnerModGuid,
    string DisplayName,
    IReadOnlyCollection<int>? ItemIds = null,
    int? CustomEnumValue = null);
