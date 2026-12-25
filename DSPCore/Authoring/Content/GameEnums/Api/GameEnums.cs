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

    /// <summary>按建筑物品编号和配方编号检查加工能力。Checks compatibility by building item ID and recipe ID.</summary>
    public static bool CanMachineUseRecipe(int machineItemId, int recipeId) =>
        RecipeTypeRuntime.CanMachineUseRecipe(machineItemId, recipeId);

    /// <summary>按配方编号读取真实加工类别。Looks up the actual category of a recipe by ID.</summary>
    public static bool TryGetRecipeType(int recipeId, out RecipeType type) =>
        RecipeTypeRuntime.TryResolveRecipeType(recipeId, out type);

    /// <summary>按建筑物品编号读取制造台声明的类别快照。Gets a snapshot of the categories declared by an assembler item.</summary>
    public static bool TryGetAssemblerRecipeTypes(int machineItemId, out IReadOnlyList<RecipeType> types) =>
        RecipeTypeRuntime.TryGetAssemblerRecipeTypes(machineItemId, out types);

    /// <summary>按物品编号查询其自定义物品类别的限定稳定键。Looks up the qualified custom item type key by item ID.</summary>
    public static bool TryGetItemTypeId(int itemId, out string id)
    {
        if (ItemTypeRuntime.TryGetItemType(itemId, out var type))
        {
            id = type.Id;
            return true;
        }
        id = string.Empty;
        return false;
    }

    /// <summary>
    /// 获取所有自定义配方类型。
    /// Gets all custom recipe types.
    /// </summary>
    /// <returns>配方类型描述集合。Recipe type descriptors.</returns>
    internal static IReadOnlyCollection<RecipeTypeDescriptor> GetRecipeTypes()
    {
        return DspCore.GameEnums.GetRecipeTypes();
    }

    /// <summary>
    /// 获取所有自定义物品类型。
    /// Gets all custom item types.
    /// </summary>
    /// <returns>物品类型描述集合。Item type descriptors.</returns>
    internal static IReadOnlyCollection<ItemTypeDescriptor> GetItemTypes()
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
    internal static bool TryGetItemType(string id, out ItemTypeDescriptor descriptor)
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
    internal static bool TryGetItemTypeByValue(int enumValue, out ItemTypeDescriptor descriptor)
    {
        return DspCore.GameEnums.TryGetItemTypeByValue(enumValue, out descriptor);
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
    /// 尝试获取物品所属的自定义物品类型。
    /// Tries to get the custom item type that owns an item.
    /// </summary>
    /// <param name="itemId">物品 ID。Item ID.</param>
    /// <param name="descriptor">物品类型描述。Item type descriptor.</param>
    /// <returns>找到声明时返回 true。Returns true when a declaration is found.</returns>
    internal static bool TryGetItemTypeForItem(int itemId, out ItemTypeDescriptor descriptor)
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
    internal static bool TryGetRecipeTypeForRecipe(int recipeId, out RecipeTypeDescriptor descriptor)
    {
        return RecipeTypeRuntime.TryGetRecipeType(recipeId, out descriptor);
    }
}

public static partial class ModExtensions
{
    /// <summary>
    /// 注册一个机器配方类型匹配器，让指定机器类型接受额外的配方枚举值；返回的句柄释放后可注销。
    /// Registers a machine recipe type matcher so a machine type accepts extra recipe enum values; dispose the returned handle to remove it.
    /// </summary>
    /// <param name="mod">已绑定的模组。The bound mod.</param>
    /// <param name="machineType">机器自身的配方类型值。Machine recipe type value.</param>
    /// <param name="accepts">判断机器是否接受给定配方类型。Decides whether the machine accepts a recipe type.</param>
    /// <returns>注销句柄。Removal handle.</returns>
    public static System.IDisposable RegisterRecipeTypeMatcher(this ModContext mod, ERecipeType machineType, System.Func<ERecipeType, bool> accepts)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        return DspCore.GameEnums.RegisterRecipeTypeMatcher(machineType, accepts);
    }

    /// <summary>获取或分配配方类型的运行时编号。Gets or assigns a runtime ID for a recipe type.</summary>
    public static int GetOrAssignRecipeTypeRuntimeId(this ModContext mod, string id)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        return DspCore.GameEnums.GetOrAssignRecipeTypeRuntimeId(mod.LocalKey(id));
    }

    /// <summary>获取或分配物品类型的运行时编号。Gets or assigns a runtime ID for an item type.</summary>
    public static int GetOrAssignItemTypeRuntimeId(this ModContext mod, string id)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        return DspCore.GameEnums.GetOrAssignItemTypeRuntimeId(mod.LocalKey(id));
    }

    /// <summary>登记本模组的加工类别，同键重复登记返回同一类别。Registers a recipe category and reuses the same category for a repeated key.</summary>
    public static RecipeType RegisterRecipeType(this ModContext mod, string id)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        ProtoRegistrationRuntime.CheckRegistrationPhase(CoreDataPhase.Data, false, mod.Guid, id);
        var key = mod.LocalKey(id);
        if (!DspCore.GameEnums.HasRecipeType(key))
            DspCore.GameEnums.Register(new RecipeTypeDescriptor(key, mod.Guid, id));
        return new RecipeType(key);
    }

    /// <summary>按本地键或跨模组限定键读取已登记的配方类别。Gets a registered recipe category by local or qualified key.</summary>
    public static RecipeType GetRecipeType(this ModContext mod, string id)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        if (string.IsNullOrWhiteSpace(id)) throw new System.ArgumentException("A recipe type key is required.", nameof(id));
        var key = id.Contains(":") ? id.Trim() : mod.LocalKey(id);
        if (!DspCore.GameEnums.HasRecipeType(key)) throw new System.InvalidOperationException($"Unknown recipe type '{key}'.");
        return new RecipeType(key);
    }

    internal static void RegisterRecipeType(this ModContext mod, string id, string displayName, System.Action<RecipeTypeOptions>? configure = null)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        var options = new RecipeTypeOptions();
        configure?.Invoke(options);
        DspCore.GameEnums.Register(new RecipeTypeDescriptor(mod.LocalKey(id), mod.Guid, displayName, options.RecipeIds, options.AssemblerItemIds, options.CustomEnumValue));
    }

    /// <summary>登记本模组的物品类型。Registers an item type for this mod.</summary>
    public static void RegisterItemType(this ModContext mod, string id, string displayName, System.Action<ItemTypeOptions>? configure = null)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        ProtoRegistrationRuntime.CheckRegistrationPhase(CoreDataPhase.Data, false, mod.Guid, id);
        var options = new ItemTypeOptions();
        configure?.Invoke(options);
        DspCore.GameEnums.Register(new ItemTypeDescriptor(mod.LocalKey(id), mod.Guid, displayName, options.ItemIds, options.CustomEnumValue));
    }
}

/// <summary>设置配方类型的成员、机器和枚举值。Configures recipe membership, machines and the enum value.</summary>
internal sealed class RecipeTypeOptions
{
    internal RecipeTypeOptions() { }

    /// <summary>此类型的配方编号。Gets or sets the recipe IDs for this type.</summary>
    public IReadOnlyCollection<int>? RecipeIds { get; set; }

    /// <summary>允许使用此类型的机器物品编号。Gets or sets the machine item IDs allowed to use this type.</summary>
    public IReadOnlyCollection<int>? AssemblerItemIds { get; set; }

    /// <summary>自定义枚举值，默认使用预留值 20。Gets or sets the custom enum value, defaulting to the reserved value 20.</summary>
    public int? CustomEnumValue { get; set; }
}

/// <summary>设置物品类型的成员和枚举值。Configures item membership and the enum value.</summary>
public sealed class ItemTypeOptions
{
    internal ItemTypeOptions() { }

    /// <summary>此类型的物品编号。Gets or sets the item IDs for this type.</summary>
    public IReadOnlyCollection<int>? ItemIds { get; set; }

    /// <summary>自定义枚举值，默认使用预留值 100。Gets or sets the custom enum value, defaulting to the reserved value 100.</summary>
    public int? CustomEnumValue { get; set; }
}
