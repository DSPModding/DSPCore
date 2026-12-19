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
    private readonly object syncRoot = new();
    private readonly Dictionary<string, FeatureDescriptor> features = new(StringComparer.Ordinal);
    private readonly HashSet<string> initialized = new(StringComparer.Ordinal);
    private readonly HashSet<string> initializing = new(StringComparer.Ordinal);
    private readonly List<string> pending = new();
    private bool draining;

    /// <summary>
    /// 注册一个功能块；初始化开始前重复注册会替换描述，初始化开始后重复注册会被拒绝。
    /// Registers a feature block; duplicate registrations replace the descriptor before initialization starts and are rejected afterwards.
    /// </summary>
    /// <param name="descriptor">功能块描述。Feature block descriptor.</param>
    public void Register(FeatureDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.Id))
        {
            throw new ArgumentException("Feature id cannot be empty.", nameof(descriptor));
        }

        lock (syncRoot)
        {
            if (features.ContainsKey(descriptor.Id) && (initialized.Contains(descriptor.Id) || initializing.Contains(descriptor.Id)))
            {
                throw new InvalidOperationException(
                    $"Feature '{descriptor.Id}' cannot be re-registered after its initialization has started.");
            }

            features[descriptor.Id] = descriptor;
        }

        if (DspCore.IsInitialized)
        {
            InitializeLate(descriptor.Id);
        }
    }

    internal void InitializeAll()
    {
        foreach (var feature in GetAll())
        {
            TryInitialize(feature.Id, new HashSet<string>(StringComparer.Ordinal));
        }

        DrainPending();
    }

    /// <summary>
    /// 尝试按 ID 获取功能块；ID 为 null、空串或空白时返回 false。
    /// Tries to get a feature block by id; returns false when the id is null, empty, or whitespace.
    /// </summary>
    /// <param name="id">功能块 ID。Feature block id.</param>
    /// <param name="descriptor">返回的功能块描述。Returned feature block descriptor.</param>
    /// <returns>找到功能块时返回 true。Returns true when the feature exists.</returns>
    public bool TryGet(string id, out FeatureDescriptor descriptor)
    {
        descriptor = null!;
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        lock (syncRoot)
        {
            return features.TryGetValue(id, out descriptor!);
        }
    }

    /// <summary>
    /// 获取所有功能块，按依赖拓扑顺序、优先级和 ID 排序。
    /// Gets all feature blocks ordered by dependency topology, priority, and id.
    /// </summary>
    /// <returns>功能块描述快照。Snapshot of feature block descriptors.</returns>
    public IReadOnlyList<FeatureDescriptor> GetAll()
    {
        List<FeatureDescriptor> items;
        lock (syncRoot)
        {
            items = new List<FeatureDescriptor>(features.Values);
        }

        if (items.Count <= 1)
        {
            return items.ToArray();
        }

        var byId = new Dictionary<string, FeatureDescriptor>(items.Count, StringComparer.Ordinal);
        var indegree = new Dictionary<string, int>(items.Count, StringComparer.Ordinal);
        var dependents = new Dictionary<string, List<string>>(items.Count, StringComparer.Ordinal);
        foreach (var item in items)
        {
            byId[item.Id] = item;
            indegree[item.Id] = 0;
            dependents[item.Id] = new List<string>();
        }

        foreach (var item in items)
        {
            if (item.Dependencies == null)
            {
                continue;
            }

            foreach (var depId in item.Dependencies)
            {
                if (string.IsNullOrWhiteSpace(depId) || string.Equals(depId, item.Id, StringComparison.Ordinal))
                {
                    continue;
                }

                if (!byId.ContainsKey(depId))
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
                    ready.Add(byId[dep]);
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

    private void InitializeLate(string id)
    {
        if (!TryInitialize(id, new HashSet<string>(StringComparer.Ordinal)))
        {
            lock (syncRoot)
            {
                if (!initialized.Contains(id) && !initializing.Contains(id) && !pending.Contains(id))
                {
                    pending.Add(id);
                }
            }
        }

        DrainPending();
    }

    private bool TryInitialize(string id, HashSet<string> visiting)
    {
        FeatureDescriptor descriptor;
        lock (syncRoot)
        {
            if (initialized.Contains(id))
            {
                return true;
            }

            if (initializing.Contains(id) || !features.TryGetValue(id, out descriptor!))
            {
                return false;
            }

            if (!visiting.Add(id))
            {
                return false;
            }
        }

        try
        {
            if (descriptor.Dependencies != null)
            {
                foreach (var depId in descriptor.Dependencies)
                {
                    if (string.IsNullOrWhiteSpace(depId) || string.Equals(depId, id, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    bool known;
                    bool completed;
                    bool inProgress;
                    bool onStack;
                    lock (syncRoot)
                    {
                        known = features.ContainsKey(depId);
                        completed = initialized.Contains(depId);
                        inProgress = initializing.Contains(depId);
                        onStack = visiting.Contains(depId);
                    }

                    if (!known || completed)
                    {
                        continue;
                    }

                    if (inProgress)
                    {
                        return false;
                    }

                    if (onStack)
                    {
                        continue;
                    }

                    if (!TryInitialize(depId, visiting))
                    {
                        lock (syncRoot)
                        {
                            if (!initialized.Contains(depId))
                            {
                                return false;
                            }
                        }
                    }
                }
            }

            lock (syncRoot)
            {
                if (initialized.Contains(id))
                {
                    return true;
                }

                if (initializing.Contains(id) || !features.TryGetValue(id, out descriptor!))
                {
                    return false;
                }

                initializing.Add(id);
            }

            try
            {
                InvokeInitialize(descriptor);
            }
            finally
            {
                lock (syncRoot)
                {
                    initializing.Remove(id);
                    initialized.Add(id);
                }

                DrainPending();
            }

            return true;
        }
        finally
        {
            lock (syncRoot)
            {
                visiting.Remove(id);
            }
        }
    }

    private void DrainPending()
    {
        lock (syncRoot)
        {
            if (draining)
            {
                return;
            }

            draining = true;
        }

        try
        {
            while (true)
            {
                string? next = null;
                lock (syncRoot)
                {
                    int bestIndex = -1;
                    for (int i = 0; i < pending.Count; i++)
                    {
                        var id = pending[i];
                        if (initialized.Contains(id) || initializing.Contains(id))
                        {
                            pending.RemoveAt(i);
                            i--;
                            continue;
                        }

                        if (!features.TryGetValue(id, out var descriptor))
                        {
                            pending.RemoveAt(i);
                            i--;
                            continue;
                        }

                        if (HasInitializingDependency(descriptor))
                        {
                            continue;
                        }

                        if (bestIndex < 0 || CompareDescriptors(descriptor, features[pending[bestIndex]]) < 0)
                        {
                            bestIndex = i;
                        }
                    }

                    if (bestIndex >= 0)
                    {
                        next = pending[bestIndex];
                        pending.RemoveAt(bestIndex);
                    }
                    else
                    {
                        draining = false;
                        return;
                    }
                }

                if (!TryInitialize(next!, new HashSet<string>(StringComparer.Ordinal)))
                {
                    lock (syncRoot)
                    {
                        if (!initialized.Contains(next!) && !initializing.Contains(next!) && !pending.Contains(next!))
                        {
                            pending.Add(next!);
                        }

                        draining = false;
                    }

                    return;
                }
            }
        }
        catch
        {
            lock (syncRoot)
            {
                draining = false;
            }

            throw;
        }
    }

    private bool HasInitializingDependency(FeatureDescriptor descriptor)
    {
        if (descriptor.Dependencies == null)
        {
            return false;
        }

        foreach (var depId in descriptor.Dependencies)
        {
            if (string.IsNullOrWhiteSpace(depId) || string.Equals(depId, descriptor.Id, StringComparison.Ordinal))
            {
                continue;
            }

            if (initializing.Contains(depId))
            {
                return true;
            }
        }

        return false;
    }

    private static int CompareDescriptors(FeatureDescriptor left, FeatureDescriptor right)
    {
        var priorityCompare = left.Priority.CompareTo(right.Priority);
        return priorityCompare != 0 ? priorityCompare : string.CompareOrdinal(left.Id, right.Id);
    }

    private static void InvokeInitialize(FeatureDescriptor descriptor)
    {
        if (descriptor.Initialize == null)
        {
            return;
        }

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
