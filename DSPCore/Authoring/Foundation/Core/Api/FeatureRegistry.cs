using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 管理 DSPCore 功能块声明、依赖和初始化状态。
/// Manages DSPCore feature block declarations, dependencies, and initialization state.
/// </summary>
public sealed class FeatureRegistry
{
    private readonly Dictionary<string, FeatureDescriptor> features = new(StringComparer.Ordinal);
    private readonly HashSet<string> initialized = new(StringComparer.Ordinal);

    /// <summary>
    /// 注册一个功能块。
    /// Registers a feature block.
    /// </summary>
    /// <param name="descriptor">功能块描述。Feature block descriptor.</param>
    public void Register(FeatureDescriptor descriptor)
    {
        if (string.IsNullOrWhiteSpace(descriptor.Id))
        {
            throw new ArgumentException("Feature id cannot be empty.", nameof(descriptor));
        }

        features[descriptor.Id] = descriptor;
        if (DspCore.IsInitialized && !initialized.Contains(descriptor.Id))
        {
            InitializeWithDependencies(descriptor, new HashSet<string>(StringComparer.Ordinal));
        }
    }

    internal void InitializeAll()
    {
        foreach (var feature in GetAll())
        {
            if (initialized.Add(feature.Id))
            {
                InvokeInitialize(feature);
            }
        }
    }

    /// <summary>
    /// 尝试按 ID 获取功能块。
    /// Tries to get a feature block by id.
    /// </summary>
    /// <param name="id">功能块 ID。Feature block id.</param>
    /// <param name="descriptor">返回的功能块描述。Returned feature block descriptor.</param>
    /// <returns>找到功能块时返回 true。Returns true when the feature exists.</returns>
    public bool TryGet(string id, out FeatureDescriptor descriptor)
    {
        return features.TryGetValue(id, out descriptor!);
    }

    /// <summary>
    /// 获取所有功能块，按依赖拓扑顺序、优先级和 ID 排序。
    /// Gets all feature blocks ordered by dependency topology, priority, and id.
    /// </summary>
    /// <returns>功能块描述快照。Snapshot of feature block descriptors.</returns>
    public IReadOnlyList<FeatureDescriptor> GetAll()
    {
        var items = features.Values.ToList();
        if (items.Count <= 1)
        {
            return items.ToArray();
        }

        var indegree = new Dictionary<string, int>(StringComparer.Ordinal);
        var dependents = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            indegree[item.Id] = 0;
            dependents[item.Id] = new List<string>();
        }

        foreach (var item in items)
        {
            if (item.Dependencies == null)
            {
                continue;
            }

            foreach (var depId in item.Dependencies.Distinct(StringComparer.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(depId) || string.Equals(depId, item.Id, StringComparison.Ordinal))
                {
                    continue;
                }

                if (!features.ContainsKey(depId))
                {
                    continue;
                }

                dependents[depId].Add(item.Id);
                indegree[item.Id]++;
            }
        }

        var ready = items.Where(item => indegree[item.Id] == 0).ToList();
        var ordered = new List<FeatureDescriptor>(items.Count);
        while (ready.Count > 0)
        {
            ready.Sort(CompareDescriptors);
            var next = ready[0];
            ready.RemoveAt(0);
            ordered.Add(next);

            foreach (var dep in dependents[next.Id])
            {
                indegree[dep]--;
                if (indegree[dep] == 0)
                {
                    ready.Add(features[dep]);
                }
            }
        }

        if (ordered.Count < items.Count)
        {
            var emitted = new HashSet<string>(ordered.Select(item => item.Id), StringComparer.Ordinal);
            var remaining = items.Where(item => !emitted.Contains(item.Id)).ToList();
            remaining.Sort(CompareDescriptors);
            var cycleIds = string.Join(", ", remaining.Select(item => item.Id));
            DspCore.Logger?.LogWarning($"Detected circular feature dependency ({cycleIds}); falling back to priority order for cyclic entries.");
            DspCore.Diagnostics.Warn(DSPCorePlugin.PluginGuid, "core.feature.cycle", "Circular feature dependency detected.", cycleIds);
            ordered.AddRange(remaining);
        }

        return ordered.ToArray();
    }

    private void InitializeWithDependencies(FeatureDescriptor descriptor, HashSet<string> visiting)
    {
        if (initialized.Contains(descriptor.Id) || !visiting.Add(descriptor.Id))
        {
            return;
        }

        if (descriptor.Dependencies != null)
        {
            foreach (var depId in descriptor.Dependencies)
            {
                if (features.TryGetValue(depId, out var depDescriptor) && !initialized.Contains(depId))
                {
                    InitializeWithDependencies(depDescriptor, visiting);
                }
            }
        }

        if (initialized.Add(descriptor.Id))
        {
            InvokeInitialize(descriptor);
        }
    }

    private static int CompareDescriptors(FeatureDescriptor left, FeatureDescriptor right)
    {
        var priorityCompare = left.Priority.CompareTo(right.Priority);
        return priorityCompare != 0 ? priorityCompare : string.CompareOrdinal(left.Id, right.Id);
    }

    private static void InvokeInitialize(FeatureDescriptor descriptor)
    {
        try
        {
            descriptor.Initialize();
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(descriptor.Id, ex);
            DspCore.Logger?.LogError($"DSPCore feature {descriptor.Id} initialization failed: {ex}");
        }
    }
}
