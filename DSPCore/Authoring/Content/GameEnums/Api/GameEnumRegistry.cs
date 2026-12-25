using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 管理游戏枚举扩展声明。
/// Manages game enum extension declarations.
/// </summary>
internal sealed class GameEnumRegistry
{
    private readonly Dictionary<string, RecipeTypeDescriptor> recipeTypes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<int>> builderRecipeIds = new(StringComparer.Ordinal);
    private readonly Dictionary<ItemProto, RecipeType[]> assemblerTypes = new();
    private readonly Dictionary<string, ItemTypeDescriptor> itemTypes = new(StringComparer.Ordinal);
    private readonly Dictionary<int, ItemTypeDescriptor> itemTypesByValue = new();
    private readonly List<ItemTypeDescriptor> itemTypeOrder = new();
    private readonly Dictionary<string, int> recipeTypeRuntimeIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> itemTypeRuntimeIds = new(StringComparer.Ordinal);
    private readonly RecipeTypeMatcherRegistration[]?[] recipeTypeMatchers = new RecipeTypeMatcherRegistration[]?[256];
    private readonly object recipeTypeMatcherGate = new();
    private readonly object runtimeIdGate = new();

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

        ValidateTypeIdentity(descriptor.Id, descriptor.OwnerModGuid, nameof(descriptor));
        ValidateRecipeEnumValue(descriptor.CustomEnumValue, nameof(descriptor));
        if (recipeTypes.TryGetValue(descriptor.Id, out var previous)
            && !string.Equals(previous.OwnerModGuid, descriptor.OwnerModGuid, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Recipe type {descriptor.Id} belongs to {previous.OwnerModGuid}, not {descriptor.OwnerModGuid}.");
        }

        ValidateRecipeEnumValueUnique(descriptor.Id, descriptor.OwnerModGuid, descriptor.CustomEnumValue);
        builderRecipeIds.Remove(descriptor.Id);
        recipeTypes[descriptor.Id] = descriptor with
        {
            RecipeIds = SnapshotIds(descriptor.RecipeIds),
            AssemblerItemIds = SnapshotIds(descriptor.AssemblerItemIds)
        };
    }

    // Only a dedicated slot is unambiguous without a recipe ID. This runs at declaration time.
    internal bool TryResolveCategory(int value, out RecipeType category)
    {
        if (value is >= 1 and <= 8 or 15)
        {
            category = new RecipeType((ERecipeType)value);
            return true;
        }
        if (value is >= 9 and <= byte.MaxValue && value != GameEnums.CustomRecipeTypeValue)
            foreach (var descriptor in recipeTypes.Values)
                if (descriptor.CustomEnumValue == value)
                {
                    category = new RecipeType(descriptor.Id);
                    return true;
                }
        category = default;
        return false;
    }

    internal bool HasRecipeType(string id) => recipeTypes.ContainsKey(id);

    internal void SetAssemblerTypes(ItemProto item, RecipeType[] types) => assemblerTypes[item] = types;

    internal RecipeType[]? GetAssemblerTypes(ItemProto item) => assemblerTypes.TryGetValue(item, out var types) ? types : null;

    internal void RemoveRejectedRecipes(HashSet<int> rejected)
    {
        if (rejected.Count == 0) return;
        foreach (var ids in builderRecipeIds.Values) ids.ExceptWith(rejected);
    }

    internal bool TryBindExistingRecipeType(string id, int recipeId)
    {
        if (!recipeTypes.TryGetValue(id, out var type)) return false;
        AddBuilderRecipe(id, type, recipeId);
        return true;
    }

    internal void BindRecipe(string id, string owner, string displayName, int recipeId, int[] assemblerItemIds)
    {
        BindRecipe(id, owner, displayName, recipeId, assemblerItemIds, null);
    }

    internal void BindRecipe(string id, string owner, string displayName, int recipeId, int[] assemblerItemIds, int? customEnumValue)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Recipe type ID cannot be empty.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(owner))
        {
            throw new ArgumentException("Recipe type owner mod GUID cannot be empty.", nameof(owner));
        }

        ValidateRecipeEnumValue(customEnumValue, nameof(customEnumValue));
        // Builders contribute individual recipes. A direct Register still replaces the whole declaration.
        recipeTypes.TryGetValue(id, out var previous);
        if (previous != null && !string.Equals(previous.OwnerModGuid, owner, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Recipe type {id} belongs to {previous.OwnerModGuid}, not {owner}.");
        }

        ValidateRecipeEnumValueUnique(id, owner, customEnumValue ?? previous?.CustomEnumValue);

        var mergedAssemblerItemIds = MergeAssemblerItemIds(previous?.AssemblerItemIds, assemblerItemIds);
        AddBuilderRecipe(id, previous, recipeId);
        recipeTypes[id] = new RecipeTypeDescriptor(id, owner, displayName, null, mergedAssemblerItemIds)
        {
            CustomEnumValue = customEnumValue ?? previous?.CustomEnumValue
        };
    }

    private void AddBuilderRecipe(string id, RecipeTypeDescriptor? previous, int recipeId)
    {
        if (!builderRecipeIds.TryGetValue(id, out var ids) || previous == null)
        {
            ids = previous?.RecipeIds != null
                ? new HashSet<int>(previous.RecipeIds)
                : new HashSet<int>();
            builderRecipeIds[id] = ids;
        }

        ids.Add(recipeId);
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
        int machineValue = (int)machineType;
        if (machineValue <= 0 || machineValue > byte.MaxValue || machineValue == GameEnums.CustomRecipeTypeValue)
        {
            throw new ArgumentOutOfRangeException(nameof(machineType), machineType,
                "Machine recipe type requires an unambiguous value in 1..255 excluding marker 20.");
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
        int slot = (int)machineType;
        if (slot <= 0 || slot > byte.MaxValue)
        {
            return null;
        }

        return System.Threading.Volatile.Read(ref recipeTypeMatchers[slot]);
    }

    private void AddRecipeTypeMatcher(RecipeTypeMatcherRegistration registration)
    {
        int slot = (int)registration.MachineType;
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
        int slot = (int)registration.MachineType;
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

    private static void ValidateTypeIdentity(string? id, string? ownerModGuid, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(ownerModGuid))
        {
            throw new ArgumentException("Game enum types require an ID and owner mod GUID.", parameterName);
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

        ValidateTypeIdentity(descriptor.Id, descriptor.OwnerModGuid, nameof(descriptor));
        ValidateItemEnumValue(descriptor.CustomEnumValue, nameof(descriptor));
        itemTypes.TryGetValue(descriptor.Id, out var previous);
        if (previous != null && !string.Equals(previous.OwnerModGuid, descriptor.OwnerModGuid, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Item type {descriptor.Id} belongs to {previous.OwnerModGuid}, not {descriptor.OwnerModGuid}.");
        }

        ValidateItemEnumValueUnique(descriptor, previous);
        if (previous != null)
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
        var stored = descriptor with { ItemIds = SnapshotIds(descriptor.ItemIds) };
        itemTypeOrder.Add(stored);
        itemTypes[stored.Id] = stored;
        itemTypesByValue[stored.CustomEnumValue ?? GameEnums.CustomItemTypeValue] = stored;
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
    /// 获取所有自定义配方类型。
    /// Gets all custom recipe types.
    /// </summary>
    /// <returns>配方类型描述快照。Snapshot of recipe type descriptors.</returns>
    public IReadOnlyCollection<RecipeTypeDescriptor> GetRecipeTypes()
    {
        return recipeTypes.Values.Select(type => builderRecipeIds.TryGetValue(type.Id, out var ids)
            ? type with { RecipeIds = SnapshotIds(ids) }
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

    private void ValidateRecipeEnumValueUnique(string id, string ownerModGuid, int? customEnumValue)
    {
        if (customEnumValue is not int value || value == GameEnums.CustomRecipeTypeValue)
        {
            return;
        }

        foreach (var other in recipeTypes.Values)
        {
            if (other.Id == id && other.OwnerModGuid == ownerModGuid)
            {
                continue;
            }

            if (other.CustomEnumValue == value)
            {
                throw new InvalidOperationException(
                    $"Recipe type enum value {value} is already used by {other.OwnerModGuid}/{other.Id}.");
            }
        }
    }

    private void ValidateItemEnumValueUnique(ItemTypeDescriptor descriptor, ItemTypeDescriptor? previous)
    {
        if (descriptor.CustomEnumValue is not int value || value == GameEnums.CustomItemTypeValue)
        {
            return;
        }

        foreach (var other in itemTypes.Values)
        {
            if (ReferenceEquals(other, previous))
            {
                continue;
            }

            if (other.CustomEnumValue == value)
            {
                throw new InvalidOperationException(
                    $"Item type enum value {value} is already used by {other.OwnerModGuid}/{other.Id}.");
            }
        }
    }

    private static IReadOnlyCollection<int>? SnapshotIds(IReadOnlyCollection<int>? ids)
    {
        if (ids == null)
        {
            return null;
        }

        var copy = new int[ids.Count];
        var index = 0;
        foreach (var id in ids)
        {
            copy[index++] = id;
        }

        return Array.AsReadOnly(copy);
    }

    private static IReadOnlyCollection<int>? MergeAssemblerItemIds(
        IReadOnlyCollection<int>? previous,
        IReadOnlyCollection<int>? incoming)
    {
        bool previousEmpty = previous == null || previous.Count == 0;
        bool incomingEmpty = incoming == null || incoming.Count == 0;
        if (previousEmpty)
        {
            return SnapshotIds(incomingEmpty ? incoming ?? previous : incoming);
        }

        if (incomingEmpty)
        {
            return SnapshotIds(previous);
        }

        var merged = new List<int>(previous!.Count + incoming!.Count);
        var seen = new HashSet<int>();
        foreach (var itemId in previous!)
        {
            if (seen.Add(itemId))
            {
                merged.Add(itemId);
            }
        }

        foreach (var itemId in incoming!)
        {
            if (seen.Add(itemId))
            {
                merged.Add(itemId);
            }
        }

        return SnapshotIds(merged);
    }

    private int GetOrAssignRuntimeId(Dictionary<string, int> runtimeIds, string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Game enum runtime IDs require a nonempty type ID.", nameof(id));
        }

        lock (runtimeIdGate)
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
}
