using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 管理游戏枚举扩展声明。
/// Manages game enum extension declarations.
/// </summary>
public class GameEnumRegistry
{
    private readonly Dictionary<string, RecipeTypeDescriptor> recipeTypes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<int>> builderRecipeIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ItemTypeDescriptor> itemTypes = new(StringComparer.Ordinal);
    private readonly Dictionary<int, ItemTypeDescriptor> itemTypesByValue = new();
    private readonly List<ItemTypeDescriptor> itemTypeOrder = new();
    private readonly Dictionary<string, AmmoTypeDescriptor> ammoTypes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> recipeTypeRuntimeIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> itemTypeRuntimeIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> ammoTypeRuntimeIds = new(StringComparer.Ordinal);
    private readonly RecipeTypeMatcherRegistration[]?[] recipeTypeMatchers = new RecipeTypeMatcherRegistration[]?[256];
    private readonly object recipeTypeMatcherGate = new();

    /// <summary>
    /// 注册一个自定义配方类型。
    /// Registers a custom recipe type.
    /// </summary>
    /// <param name="descriptor">配方类型描述。Recipe type descriptor.</param>
    public void Register(RecipeTypeDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }
        ValidateRecipeEnumValue(descriptor.CustomEnumValue, nameof(descriptor));
        builderRecipeIds.Remove(descriptor.Id);
        recipeTypes[descriptor.Id] = descriptor;
    }

    internal void BindRecipe(string id, string owner, string displayName, int recipeId, int[] assemblerItemIds)
    {
        BindRecipe(id, owner, displayName, recipeId, assemblerItemIds, null);
    }

    internal void BindRecipe(string id, string owner, string displayName, int recipeId, int[] assemblerItemIds, int? customEnumValue)
    {
        ValidateRecipeEnumValue(customEnumValue, nameof(customEnumValue));
        // Builders contribute individual recipes. A direct Register still replaces the whole declaration.
        recipeTypes.TryGetValue(id, out var previous);
        if (!builderRecipeIds.TryGetValue(id, out var ids) || previous?.OwnerModGuid != owner)
        {
            ids = previous?.OwnerModGuid == owner && previous.RecipeIds != null
                ? new HashSet<int>(previous.RecipeIds)
                : new HashSet<int>();
            builderRecipeIds[id] = ids;
        }

        ids.Add(recipeId);
        recipeTypes[id] = new RecipeTypeDescriptor(id, owner, displayName, ids, assemblerItemIds)
        {
            CustomEnumValue = customEnumValue ?? previous?.CustomEnumValue
        };
    }

    /// <summary>
    /// 注册一个机器配方类型匹配器；同一机器类型的多个匹配器按注册顺序组合，任一匹配器接受即放行，释放返回值只注销本次登记。
    /// Registers a machine recipe type matcher; multiple matchers for one machine type combine in registration order and any accepting matcher admits the recipe, while disposing the handle removes only that registration.
    /// </summary>
    /// <param name="machineType">机器自身的配方类型值。Machine recipe type value.</param>
    /// <param name="accepts">判断机器是否接受给定配方类型。Decides whether the machine accepts a recipe type.</param>
    /// <returns>注销句柄。Removal handle.</returns>
    public IDisposable RegisterRecipeTypeMatcher(ERecipeType machineType, Func<ERecipeType, bool> accepts)
    {
        if (machineType == ERecipeType.None)
        {
            throw new ArgumentOutOfRangeException(nameof(machineType), "Machine recipe type must not be None.");
        }
        if (accepts == null)
        {
            throw new ArgumentNullException(nameof(accepts));
        }

        var registration = new RecipeTypeMatcherRegistration(this, machineType, accepts);
        AddRecipeTypeMatcher(registration);
        DspCore.Production.NotifyChanged();
        return registration;
    }

    internal RecipeTypeMatcherRegistration[]? GetRecipeTypeMatchers(ERecipeType machineType)
    {
        return System.Threading.Volatile.Read(ref recipeTypeMatchers[(byte)machineType]);
    }

    private void AddRecipeTypeMatcher(RecipeTypeMatcherRegistration registration)
    {
        var slot = (byte)registration.MachineType;
        lock (recipeTypeMatcherGate)
        {
            var current = recipeTypeMatchers[slot];
            var updated = current == null || current.Length == 0
                ? new[] { registration }
                : AppendMatcher(current, registration);
            System.Threading.Volatile.Write(ref recipeTypeMatchers[slot], updated);
        }
    }

    private static RecipeTypeMatcherRegistration[] AppendMatcher(RecipeTypeMatcherRegistration[] current, RecipeTypeMatcherRegistration registration)
    {
        var updated = new RecipeTypeMatcherRegistration[current.Length + 1];
        Array.Copy(current, updated, current.Length);
        updated[current.Length] = registration;
        return updated;
    }

    private bool RemoveRecipeTypeMatcher(RecipeTypeMatcherRegistration registration)
    {
        var slot = (byte)registration.MachineType;
        lock (recipeTypeMatcherGate)
        {
            var current = recipeTypeMatchers[slot];
            if (current == null || current.Length == 0)
            {
                return false;
            }

            var index = Array.IndexOf(current, registration);
            if (index < 0)
            {
                return false;
            }

            if (current.Length == 1)
            {
                System.Threading.Volatile.Write(ref recipeTypeMatchers[slot], null);
                return true;
            }

            var updated = new RecipeTypeMatcherRegistration[current.Length - 1];
            Array.Copy(current, 0, updated, 0, index);
            Array.Copy(current, index + 1, updated, index, current.Length - index - 1);
            System.Threading.Volatile.Write(ref recipeTypeMatchers[slot], updated);
            return true;
        }
    }

    internal static void ValidateItemEnumValue(int? customEnumValue, string parameterName)
    {
        if (customEnumValue == null)
        {
            return;
        }

        var value = customEnumValue.Value;
        if (value < 12 || value > byte.MaxValue)
        {
            throw new ArgumentOutOfRangeException(parameterName, value,
                "Custom item enum value must use an unused EItemType slot: 12..255.");
        }
    }

    internal static void ValidateRecipeEnumValue(int? customEnumValue, string parameterName)
    {
        if (customEnumValue == null)
        {
            return;
        }

        var value = customEnumValue.Value;
        var available = (value >= 9 && value <= 14) || (value >= 16 && value <= byte.MaxValue);
        if (!available)
        {
            throw new ArgumentOutOfRangeException(parameterName, value,
                "Custom recipe enum value must use an unused ERecipeType slot: 9..14 or 16..255.");
        }
    }

    internal sealed class RecipeTypeMatcherRegistration(GameEnumRegistry registry, ERecipeType machineType, Func<ERecipeType, bool> accepts) : IDisposable
    {
        internal readonly ERecipeType MachineType = machineType;
        internal readonly Func<ERecipeType, bool> Accepts = accepts;

        public void Dispose()
        {
            if (registry.RemoveRecipeTypeMatcher(this))
                DspCore.Production.NotifyChanged();
        }
    }

    /// <summary>
    /// 注册一个自定义物品类型，可指定独立的 EItemType 数值（12..255），省略时使用 100。
    /// Registers a custom item type with an optional distinct EItemType value (12..255), defaulting to 100.
    /// </summary>
    /// <param name="descriptor">物品类型描述。Item type descriptor.</param>
    public void Register(ItemTypeDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        ValidateItemEnumValue(descriptor.CustomEnumValue, nameof(descriptor));
        if (itemTypes.TryGetValue(descriptor.Id, out var previous))
        {
            itemTypeOrder.Remove(previous);
            int oldValue = previous.CustomEnumValue ?? GameEnums.CustomItemTypeValue;
            if (itemTypesByValue.TryGetValue(oldValue, out var current) && ReferenceEquals(current, previous))
            {
                itemTypesByValue.Remove(oldValue);
                for (int i = itemTypeOrder.Count - 1; i >= 0; i--)
                {
                    var candidate = itemTypeOrder[i];
                    if ((candidate.CustomEnumValue ?? GameEnums.CustomItemTypeValue) != oldValue) continue;
                    itemTypesByValue[oldValue] = candidate;
                    break;
                }
            }
        }
        itemTypeOrder.Add(descriptor);
        itemTypes[descriptor.Id] = descriptor;
        itemTypesByValue[descriptor.CustomEnumValue ?? GameEnums.CustomItemTypeValue] = descriptor;
    }

    /// <summary>
    /// 按注册记录 ID 查询自定义物品类型，不分配内存。
    /// Looks up a registered custom item type by record id without allocating.
    /// </summary>
    /// <param name="id">物品类型 ID。Item type id.</param>
    /// <param name="descriptor">命中的物品类型描述。Matched item type descriptor.</param>
    /// <returns>找到注册记录时返回 true。Returns true when a registered record exists.</returns>
    public bool TryGetItemType(string id, out ItemTypeDescriptor descriptor)
    {
        if (id != null && itemTypes.TryGetValue(id, out var found))
        {
            descriptor = found;
            return true;
        }

        descriptor = null!;
        return false;
    }

    /// <summary>
    /// 按游戏物品类型数值查询最后登记的自定义物品类型，不分配内存。
    /// Looks up the last registered custom item type for a game item type value without allocating.
    /// </summary>
    /// <param name="enumValue">游戏物品类型数值；省略独立数值的记录落在 100。Game item type value; records without a distinct value land on 100.</param>
    /// <param name="descriptor">命中的物品类型描述。Matched item type descriptor.</param>
    /// <returns>找到注册记录时返回 true。Returns true when a registered record exists.</returns>
    public bool TryGetItemTypeByValue(int enumValue, out ItemTypeDescriptor descriptor)
    {
        return itemTypesByValue.TryGetValue(enumValue, out descriptor!);
    }

    /// <summary>
    /// 注册一个自定义弹药类型。
    /// Registers a custom ammo type.
    /// </summary>
    /// <param name="descriptor">弹药类型描述。Ammo type descriptor.</param>
    public void Register(AmmoTypeDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        if (descriptor.CustomEnumValue is int value && (value < 7 || value > byte.MaxValue))
        {
            throw new ArgumentOutOfRangeException(nameof(descriptor), value,
                "Custom ammo enum value must use an unused EAmmoType byte slot: 7..255.");
        }

        if (string.IsNullOrWhiteSpace(descriptor.Id) || string.IsNullOrWhiteSpace(descriptor.OwnerModGuid))
            throw new ArgumentException("Ammo types require an ID and owner.", nameof(descriptor));
        var items = descriptor.ItemIds == null ? null : new HashSet<int>(descriptor.ItemIds);
        if (items != null && items.Any(id => id <= 0)) throw new ArgumentOutOfRangeException(nameof(descriptor));
        foreach (var other in ammoTypes.Values)
        {
            if (other.Id == descriptor.Id && other.OwnerModGuid == descriptor.OwnerModGuid) continue;
            if (other.Id == descriptor.Id || (descriptor.CustomEnumValue.HasValue && descriptor.CustomEnumValue != GameEnums.CustomAmmoTypeValue &&
                descriptor.CustomEnumValue == other.CustomEnumValue) || (items != null && other.ItemIds != null && items.Overlaps(other.ItemIds)))
                throw new InvalidOperationException($"Ammo type {descriptor.Id} conflicts with {other.OwnerModGuid}/{other.Id}.");
        }
        ammoTypes[descriptor.Id] = descriptor with { ItemIds = items == null ? null : Array.AsReadOnly(items.ToArray()) };
    }

    /// <summary>
    /// 获取所有自定义配方类型。
    /// Gets all custom recipe types.
    /// </summary>
    /// <returns>配方类型描述快照。Snapshot of recipe type descriptors.</returns>
    public IReadOnlyCollection<RecipeTypeDescriptor> GetAll()
    {
        return GetRecipeTypes();
    }

    /// <summary>
    /// 获取所有自定义配方类型。
    /// Gets all custom recipe types.
    /// </summary>
    /// <returns>配方类型描述快照。Snapshot of recipe type descriptors.</returns>
    public IReadOnlyCollection<RecipeTypeDescriptor> GetRecipeTypes()
    {
        return recipeTypes.Values.Select(type => builderRecipeIds.TryGetValue(type.Id, out var ids)
            ? type with { RecipeIds = ids.ToArray() }
            : type).ToArray();
    }

    /// <summary>
    /// 获取所有自定义物品类型。
    /// Gets all custom item types.
    /// </summary>
    /// <returns>物品类型描述快照。Snapshot of item type descriptors.</returns>
    public IReadOnlyCollection<ItemTypeDescriptor> GetItemTypes()
    {
        return itemTypes.Values.ToArray();
    }

    /// <summary>
    /// 获取所有自定义弹药类型。
    /// Gets all custom ammo types.
    /// </summary>
    /// <returns>弹药类型描述快照。Snapshot of ammo type descriptors.</returns>
    public IReadOnlyCollection<AmmoTypeDescriptor> GetAmmoTypes()
    {
        return ammoTypes.Values.ToArray();
    }

    /// <summary>
    /// 获取或分配配方类型运行时 ID。
    /// Gets or assigns a runtime id for a recipe type.
    /// </summary>
    /// <param name="id">配方类型 ID。Recipe type id.</param>
    /// <returns>运行时 ID。Runtime id.</returns>
    public int GetOrAssignRuntimeId(string id)
    {
        return GetOrAssignRecipeTypeRuntimeId(id);
    }

    /// <summary>
    /// 获取或分配配方类型运行时 ID。
    /// Gets or assigns a runtime id for a recipe type.
    /// </summary>
    /// <param name="id">配方类型 ID。Recipe type id.</param>
    /// <returns>运行时 ID。Runtime id.</returns>
    public int GetOrAssignRecipeTypeRuntimeId(string id)
    {
        return GetOrAssignRuntimeId(recipeTypeRuntimeIds, id);
    }

    /// <summary>
    /// 获取或分配物品类型运行时 ID。
    /// Gets or assigns a runtime id for an item type.
    /// </summary>
    /// <param name="id">物品类型 ID。Item type id.</param>
    /// <returns>运行时 ID。Runtime id.</returns>
    public int GetOrAssignItemTypeRuntimeId(string id)
    {
        return GetOrAssignRuntimeId(itemTypeRuntimeIds, id);
    }

    /// <summary>
    /// 获取或分配弹药类型运行时 ID。
    /// Gets or assigns a runtime id for an ammo type.
    /// </summary>
    /// <param name="id">弹药类型 ID。Ammo type id.</param>
    /// <returns>运行时 ID。Runtime id.</returns>
    public int GetOrAssignAmmoTypeRuntimeId(string id)
    {
        return GetOrAssignRuntimeId(ammoTypeRuntimeIds, id);
    }

    private static int GetOrAssignRuntimeId(IDictionary<string, int> runtimeIds, string id)
    {
        if (runtimeIds.TryGetValue(id, out var runtimeId))
        {
            return runtimeId;
        }

        runtimeId = runtimeIds.Count + 1;
        runtimeIds[id] = runtimeId;
        return runtimeId;
    }
}
