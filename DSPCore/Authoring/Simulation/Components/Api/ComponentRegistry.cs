using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 管理作者注册的实体组件描述。
/// Manages author-registered entity component descriptors.
/// </summary>
public sealed class ComponentRegistry
{
    private readonly object syncRoot = new();
    private readonly Dictionary<string, ComponentDescriptor> descriptors = new(StringComparer.Ordinal);
    private volatile ComponentDescriptor[] allSnapshot = Array.Empty<ComponentDescriptor>();
    private volatile Dictionary<int, ComponentDescriptor[]> byItemId = new();
    private volatile Dictionary<int, ComponentDescriptor[]> byModelIndex = new();
    private volatile ComponentDescriptor[] predicateOnly = Array.Empty<ComponentDescriptor>();

    internal bool IsEmpty => allSnapshot.Length == 0;

    /// <summary>
    /// 注册或替换一个实体组件描述。
    /// Registers or replaces an entity component descriptor.
    /// </summary>
    /// <param name="descriptor">组件描述。Component descriptor.</param>
    public void Register(ComponentDescriptor descriptor)
    {
        if (string.IsNullOrWhiteSpace(descriptor.ComponentId))
        {
            throw new ArgumentException("Component id cannot be empty.", nameof(descriptor));
        }

        lock (syncRoot)
        {
            descriptors[descriptor.ComponentId] = descriptor;
            RebuildIndicesUnlocked();
        }
    }

    /// <summary>
    /// 尝试读取组件描述。
    /// Tries to get a component descriptor.
    /// </summary>
    /// <param name="componentId">组件 ID。Component ID.</param>
    /// <param name="descriptor">组件描述。Component descriptor.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    public bool TryGet(string componentId, out ComponentDescriptor descriptor)
    {
        lock (syncRoot)
        {
            var found = descriptors.TryGetValue(componentId, out var value);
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
        return allSnapshot;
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
    }
}
