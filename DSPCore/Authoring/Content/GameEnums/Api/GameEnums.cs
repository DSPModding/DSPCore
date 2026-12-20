using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者侧原版游戏枚举扩展入口。
/// Author-facing entry point for vanilla game enum extensions.
/// </summary>
public static class GameEnums
{
    /// <summary>
    /// DSPCore 预留的自定义配方类型枚举值。
    /// Reserved custom recipe type enum value injected by DSPCore.
    /// </summary>
    public const int CustomRecipeTypeValue = 20;

    /// <summary>
    /// DSPCore 预留的自定义物品类型枚举值。
    /// Reserved custom item type enum value injected by DSPCore.
    /// </summary>
    public const int CustomItemTypeValue = 100;

    /// <summary>
    /// DSPCore 预留的自定义弹药类型枚举值。
    /// Reserved custom ammo type enum value injected by DSPCore.
    /// </summary>
    public const int CustomAmmoTypeValue = 100;

    /// <summary>
    /// 注册一个自定义配方类型。
    /// Registers a custom recipe type.
    /// </summary>
    /// <param name="id">配方类型 ID。Recipe type ID.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="displayName">显示名称。Display name.</param>
    /// <param name="recipeIds">归属此类型的配方 ID。Recipe IDs that belong to this type.</param>
    /// <param name="assemblerItemIds">支持此类型的制作器物品 ID。Assembler item IDs that support this type.</param>
    public static void RegisterRecipeType(
        string id,
        string ownerModGuid,
        string displayName,
        IReadOnlyCollection<int>? recipeIds,
        IReadOnlyCollection<int>? assemblerItemIds)
    {
        RegisterRecipeType(new RecipeTypeDescriptor(id, ownerModGuid, displayName, recipeIds, assemblerItemIds));
    }

    /// <summary>登记可指定独立数值的配方类型，默认使用 20。Registers a distinct recipe type value, defaulting to 20.</summary>
    public static void RegisterRecipeType(string id, string ownerModGuid, string displayName,
        IReadOnlyCollection<int>? recipeIds = null, IReadOnlyCollection<int>? assemblerItemIds = null, int? customEnumValue = null) =>
        RegisterRecipeType(new RecipeTypeDescriptor(id, ownerModGuid, displayName, recipeIds, assemblerItemIds, customEnumValue));

    /// <summary>
    /// 注册一个机器配方类型匹配器，让指定机器类型接受额外的配方枚举值；返回的句柄释放后可注销。
    /// Registers a machine recipe type matcher so a machine type accepts extra recipe enum values; dispose the returned handle to remove it.
    /// </summary>
    /// <param name="machineType">机器自身的配方类型值。Machine recipe type value.</param>
    /// <param name="accepts">判断机器是否接受给定配方类型。Decides whether the machine accepts a recipe type.</param>
    /// <returns>注销句柄。Removal handle.</returns>
    public static System.IDisposable RegisterRecipeTypeMatcher(ERecipeType machineType, System.Func<ERecipeType, bool> accepts)
    {
        return DspCore.GameEnums.RegisterRecipeTypeMatcher(machineType, accepts);
    }

    /// <summary>
    /// 检查机器配方类型是否接受指定配方类型，包含精确匹配和已注册匹配器。
    /// Checks whether a machine recipe type accepts a recipe type, including exact matches and registered matchers.
    /// </summary>
    /// <param name="machineType">机器自身的配方类型值。Machine recipe type value.</param>
    /// <param name="recipeType">配方类型值。Recipe type value.</param>
    /// <returns>接受时返回 true。Returns true when accepted.</returns>
    public static bool CanMachineTypeUseRecipeType(ERecipeType machineType, ERecipeType recipeType)
    {
        return RecipeTypeRuntime.CanMachineTypeUseRecipeType(machineType, recipeType);
    }

    /// <summary>
    /// 注册一个自定义配方类型。
    /// Registers a custom recipe type.
    /// </summary>
    /// <param name="descriptor">配方类型描述。Recipe type descriptor.</param>
    public static void RegisterRecipeType(RecipeTypeDescriptor descriptor)
    {
        DspCore.GameEnums.Register(descriptor);
    }

    /// <summary>
    /// 注册一个自定义物品类型，可指定独立的 EItemType 数值（12..255），省略时使用 100。
    /// Registers a custom item type with an optional distinct EItemType value (12..255), defaulting to 100.
    /// </summary>
    /// <param name="id">物品类型 ID。Item type ID.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="displayName">显示名称。Display name.</param>
    /// <param name="itemIds">归属此类型的物品 ID。Item IDs that belong to this type.</param>
    /// <param name="customEnumValue">自定义 EItemType 值（12..255）；留空使用 100。Custom EItemType value (12..255); defaults to 100 when omitted.</param>
    public static void RegisterItemType(
        string id,
        string ownerModGuid,
        string displayName,
        IReadOnlyCollection<int>? itemIds = null,
        int? customEnumValue = null)
    {
        RegisterItemType(new ItemTypeDescriptor(id, ownerModGuid, displayName, itemIds, customEnumValue));
    }

    /// <summary>
    /// 注册一个自定义物品类型。
    /// Registers a custom item type.
    /// </summary>
    /// <param name="descriptor">物品类型描述。Item type descriptor.</param>
    public static void RegisterItemType(ItemTypeDescriptor descriptor)
    {
        DspCore.GameEnums.Register(descriptor);
    }

    /// <summary>
    /// 获取所有自定义配方类型。
    /// Gets all custom recipe types.
    /// </summary>
    /// <returns>配方类型描述集合。Recipe type descriptors.</returns>
    public static IReadOnlyCollection<RecipeTypeDescriptor> GetRecipeTypes()
    {
        return DspCore.GameEnums.GetRecipeTypes();
    }

    /// <summary>
    /// 获取所有自定义物品类型。
    /// Gets all custom item types.
    /// </summary>
    /// <returns>物品类型描述集合。Item type descriptors.</returns>
    public static IReadOnlyCollection<ItemTypeDescriptor> GetItemTypes()
    {
        return DspCore.GameEnums.GetItemTypes();
    }

    /// <summary>
    /// 按注册记录 ID 查询自定义物品类型，不分配内存。
    /// Looks up a registered custom item type by record ID without allocating.
    /// </summary>
    /// <param name="id">物品类型 ID。Item type ID.</param>
    /// <param name="descriptor">命中的物品类型描述。Matched item type descriptor.</param>
    /// <returns>找到注册记录时返回 true。Returns true when a registered record exists.</returns>
    public static bool TryGetItemType(string id, out ItemTypeDescriptor descriptor)
    {
        return DspCore.GameEnums.TryGetItemType(id, out descriptor);
    }

    /// <summary>
    /// 按游戏物品类型数值查询最后登记的自定义物品类型，不分配内存。
    /// Looks up the last registered custom item type for a game item type value without allocating.
    /// </summary>
    /// <param name="enumValue">游戏物品类型数值；省略独立数值的记录落在 100。Game item type value; records without a distinct value land on 100.</param>
    /// <param name="descriptor">命中的物品类型描述。Matched item type descriptor.</param>
    /// <returns>找到注册记录时返回 true。Returns true when a registered record exists.</returns>
    public static bool TryGetItemTypeByValue(int enumValue, out ItemTypeDescriptor descriptor)
    {
        return DspCore.GameEnums.TryGetItemTypeByValue(enumValue, out descriptor);
    }

    /// <summary>
    /// 获取或分配配方类型运行时 ID。
    /// Gets or assigns a runtime ID for a recipe type.
    /// </summary>
    /// <param name="id">配方类型 ID。Recipe type ID.</param>
    /// <returns>运行时 ID。Runtime ID.</returns>
    public static int GetOrAssignRecipeTypeRuntimeId(string id)
    {
        return DspCore.GameEnums.GetOrAssignRecipeTypeRuntimeId(id);
    }

    /// <summary>
    /// 获取或分配物品类型运行时 ID。
    /// Gets or assigns a runtime ID for an item type.
    /// </summary>
    /// <param name="id">物品类型 ID。Item type ID.</param>
    /// <returns>运行时 ID。Runtime ID.</returns>
    public static int GetOrAssignItemTypeRuntimeId(string id)
    {
        return DspCore.GameEnums.GetOrAssignItemTypeRuntimeId(id);
    }

    /// <summary>
    /// 检查指定制作器实体是否可使用指定配方。
    /// Checks whether an assembler entity can use a recipe.
    /// </summary>
    /// <param name="assemblerEntityId">制作器实体 ID。Assembler entity ID.</param>
    /// <param name="recipeId">配方 ID。Recipe ID.</param>
    /// <returns>允许使用时返回 true。Returns true when allowed.</returns>
    public static bool CanAssemblerUseRecipe(int assemblerEntityId, int recipeId)
    {
        return RecipeTypeRuntime.CanAssemblerUseRecipe(assemblerEntityId, recipeId);
    }

    /// <summary>
    /// 把物品原型标记为 DSPCore 自定义物品类型。
    /// Marks an item proto as the DSPCore custom item type.
    /// </summary>
    /// <param name="item">物品原型。Item proto.</param>
    public static void SetCustomItemType(ItemProto item)
    {
        if (item != null)
        {
            item.Type = (EItemType)CustomItemTypeValue;
        }
    }

    /// <summary>
    /// 判断物品原型是否使用 DSPCore 自定义物品类型。
    /// Checks whether an item proto uses the DSPCore custom item type.
    /// </summary>
    /// <param name="item">物品原型。Item proto.</param>
    /// <returns>使用自定义物品类型时返回 true。Returns true when the item uses the custom item type.</returns>
    public static bool IsCustomItemType(ItemProto item)
    {
        return item != null && ((int)item.Type == CustomItemTypeValue ||
            (ItemTypeRuntime.TryGetItemType(item.ID, out var registered) && registered.CustomEnumValue == (int)item.Type));
    }

    /// <summary>
    /// 尝试获取物品所属的自定义物品类型。
    /// Tries to get the custom item type that owns an item.
    /// </summary>
    /// <param name="itemId">物品 ID。Item ID.</param>
    /// <param name="descriptor">物品类型描述。Item type descriptor.</param>
    /// <returns>找到声明时返回 true。Returns true when a declaration is found.</returns>
    public static bool TryGetItemTypeForItem(int itemId, out ItemTypeDescriptor descriptor)
    {
        return ItemTypeRuntime.TryGetItemType(itemId, out descriptor);
    }

    /// <summary>
    /// 尝试获取配方所属的自定义配方类型。
    /// Tries to get the custom recipe type that owns a recipe.
    /// </summary>
    /// <param name="recipeId">配方 ID。Recipe ID.</param>
    /// <param name="descriptor">配方类型描述。Recipe type descriptor.</param>
    /// <returns>找到声明时返回 true。Returns true when a declaration is found.</returns>
    public static bool TryGetRecipeTypeForRecipe(int recipeId, out RecipeTypeDescriptor descriptor)
    {
        return RecipeTypeRuntime.TryGetRecipeType(recipeId, out descriptor);
    }

    /// <summary>
    /// 注册一个自定义弹药类型，可选指定独立 EAmmoType 枚举字节值（7..255）。
    /// Registers a custom ammo type with an optional distinct EAmmoType byte value (7..255).
    /// </summary>
    public static void RegisterAmmoType(
        string id,
        string ownerModGuid,
        string displayName,
        IReadOnlyCollection<int>? itemIds = null,
        int? customEnumValue = null)
    {
        DspCore.GameEnums.Register(new AmmoTypeDescriptor(id, ownerModGuid, displayName, itemIds, customEnumValue));
    }

    /// <summary>
    /// 注册一个自定义弹药类型描述。
    /// Registers a custom ammo type descriptor.
    /// </summary>
    public static void RegisterAmmoType(AmmoTypeDescriptor descriptor)
    {
        DspCore.GameEnums.Register(descriptor);
    }

    /// <summary>
    /// 获取所有自定义弹药类型。
    /// Gets all custom ammo types.
    /// </summary>
    public static IReadOnlyCollection<AmmoTypeDescriptor> GetAmmoTypes()
    {
        return DspCore.GameEnums.GetAmmoTypes();
    }

    /// <summary>
    /// 尝试获取物品所属的自定义弹药类型。
    /// Tries to get the custom ammo type that owns an item.
    /// </summary>
    public static bool TryGetAmmoTypeForItem(int itemId, out AmmoTypeDescriptor descriptor)
    {
        return AmmoTypeRuntime.TryGetAmmoType(itemId, out descriptor);
    }
}

/// <summary>为绑定的模组声明游戏类型。Declares game types for the bound mod.</summary>
public static class ModGameEnumExtensions
{
    /// <summary>登记本模组的配方类型及适用机器。Registers a recipe type and its allowed machines for this mod.</summary>
    public static void RegisterRecipeType(this ModContext mod, string id, string displayName,
        IReadOnlyCollection<int>? recipeIds = null, IReadOnlyCollection<int>? assemblerItemIds = null, int? customEnumValue = null)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        GameEnums.RegisterRecipeType(id, mod.Guid, displayName, recipeIds, assemblerItemIds, customEnumValue);
    }

    /// <summary>登记本模组的物品类型。Registers an item type for this mod.</summary>
    public static void RegisterItemType(this ModContext mod, string id, string displayName,
        IReadOnlyCollection<int>? itemIds = null, int? customEnumValue = null)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        GameEnums.RegisterItemType(id, mod.Guid, displayName, itemIds, customEnumValue);
    }
}
