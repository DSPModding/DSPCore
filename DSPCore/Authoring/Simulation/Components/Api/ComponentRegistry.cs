using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 管理作者注册的实体组件描述。
/// Manages author-registered entity component descriptors.
/// </summary>
internal sealed class ComponentRegistry
{
    internal readonly LocalKeyIndex Keys = new();
    private readonly object syncRoot = new();
    private readonly Dictionary<string, ComponentDescriptor> descriptors = new(StringComparer.Ordinal);
    private volatile ComponentDescriptor[] allSnapshot = Array.Empty<ComponentDescriptor>();
    private volatile IReadOnlyCollection<ComponentDescriptor> allView = Array.AsReadOnly(Array.Empty<ComponentDescriptor>());
    private volatile Dictionary<int, ComponentDescriptor[]> byItemId = new();
    private volatile Dictionary<int, ComponentDescriptor[]> byModelIndex = new();
    private volatile ComponentDescriptor[] predicateOnly = Array.Empty<ComponentDescriptor>();

    internal bool IsEmpty => allSnapshot.Length == 0;

    /// <summary>
    /// 注册或替换同一模组的组件描述；组件 ID 被其他模组占用时抛出异常。
    /// Registers or replaces a component descriptor for the same owner; throws when another mod already owns the component ID.
    /// </summary>
    /// <param name="descriptor">组件描述。Component descriptor.</param>
    public void Register(ComponentDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.ComponentId))
        {
            throw new ArgumentException("Component id cannot be empty.", nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid))
        {
            throw new ArgumentException("Component owner mod GUID cannot be empty.", nameof(descriptor));
        }

        if (descriptor.Factory == null)
        {
            throw new ArgumentException("Component factory cannot be null.", nameof(descriptor));
        }

        if (!descriptor.ItemId.HasValue && !descriptor.ModelIndex.HasValue && descriptor.Predicate == null)
        {
            throw new ArgumentException("Component descriptors require at least one match condition: item id, model index, or predicate.", nameof(descriptor));
        }

        lock (syncRoot)
        {
            if (descriptors.TryGetValue(descriptor.ComponentId, out var existing) &&
                !string.Equals(existing.OwnerModGuid, descriptor.OwnerModGuid, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Component '{descriptor.ComponentId}' belongs to '{existing.OwnerModGuid}', not '{descriptor.OwnerModGuid}'.");
            }

            Keys.Register(descriptor.ComponentId);
            descriptors[descriptor.ComponentId] = descriptor;
            RebuildIndicesUnlocked();
        }
    }

    /// <summary>
    /// 尝试读取组件描述；空 ID 返回 false。
    /// Tries to get a component descriptor; returns false for an empty ID.
    /// </summary>
    /// <param name="componentId">组件 ID。Component ID.</param>
    /// <param name="descriptor">组件描述。Component descriptor.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    public bool TryGet(string componentId, out ComponentDescriptor descriptor)
    {
        descriptor = null!;
        if (string.IsNullOrWhiteSpace(componentId))
        {
            return false;
        }

        lock (syncRoot)
        {
            var found = descriptors.TryGetValue(Keys.Resolve(componentId), out var value);
            descriptor = value!;
            return found;
        }
    }

    /// <summary>
    /// 获取所有组件描述快照。
    /// Gets a snapshot of all component descriptors.
    /// </summary>
    /// <returns>组件描述集合。Component descriptor collection.</returns>
    public IReadOnlyCollection<ComponentDescriptor> GetAll()
    {
        return allView;
    }

    internal ComponentDescriptor[]? GetItemCandidates(int itemId)
    {
        return byItemId.TryGetValue(itemId, out var list) ? list : null;
    }

    internal ComponentDescriptor[]? GetModelCandidates(int modelIndex)
    {
        return byModelIndex.TryGetValue(modelIndex, out var list) ? list : null;
    }

    internal ComponentDescriptor[] GetPredicateCandidates()
    {
        return predicateOnly;
    }

    private void RebuildIndicesUnlocked()
    {
        var all = new ComponentDescriptor[descriptors.Count];
        descriptors.Values.CopyTo(all, 0);

        var itemGroups = new Dictionary<int, List<ComponentDescriptor>>();
        var modelGroups = new Dictionary<int, List<ComponentDescriptor>>();
        var predicates = new List<ComponentDescriptor>();

        for (var i = 0; i < all.Length; i++)
        {
            var descriptor = all[i];
            if (descriptor.ItemId.HasValue)
            {
                if (!itemGroups.TryGetValue(descriptor.ItemId.Value, out var list))
                {
                    list = new List<ComponentDescriptor>();
                    itemGroups[descriptor.ItemId.Value] = list;
                }

                list.Add(descriptor);
            }
            else if (descriptor.ModelIndex.HasValue)
            {
                if (!modelGroups.TryGetValue(descriptor.ModelIndex.Value, out var list))
                {
                    list = new List<ComponentDescriptor>();
                    modelGroups[descriptor.ModelIndex.Value] = list;
                }

                list.Add(descriptor);
            }
            else
            {
                predicates.Add(descriptor);
            }
        }

        var nextByItem = new Dictionary<int, ComponentDescriptor[]>(itemGroups.Count);
        foreach (var pair in itemGroups)
        {
            nextByItem[pair.Key] = pair.Value.ToArray();
        }

        var nextByModel = new Dictionary<int, ComponentDescriptor[]>(modelGroups.Count);
        foreach (var pair in modelGroups)
        {
            nextByModel[pair.Key] = pair.Value.ToArray();
        }

        byItemId = nextByItem;
        byModelIndex = nextByModel;
        predicateOnly = predicates.Count == 0 ? Array.Empty<ComponentDescriptor>() : predicates.ToArray();
        allSnapshot = all;
        allView = Array.AsReadOnly(all);
    }
}
