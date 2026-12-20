using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 管理 DSPCore 模块的声明、依赖和初始化状态。
/// Manages DSPCore module declarations, dependencies, and initialization state.
/// </summary>
internal sealed class ModuleRegistry
{
    private readonly object syncRoot = new();
    private readonly Dictionary<string, ModuleDescriptor> modules = new(StringComparer.Ordinal);
    private readonly HashSet<string> initialized = new(StringComparer.Ordinal);
    private readonly HashSet<string> initializing = new(StringComparer.Ordinal);
    private readonly List<string> pending = new();
    private bool draining;

    /// <summary>
    /// 注册一个模块描述；初始化开始前重复注册会替换描述，初始化开始后重复注册会被拒绝。
    /// Registers a module descriptor; duplicate registrations replace the descriptor before initialization starts and are rejected afterwards.
    /// </summary>
    /// <param name="descriptor">模块描述。Module descriptor.</param>
    public void Register(ModuleDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.Id))
        {
            throw new ArgumentException("Module id cannot be empty.", nameof(descriptor));
        }

        lock (syncRoot)
        {
            if (modules.ContainsKey(descriptor.Id) && (initialized.Contains(descriptor.Id) || initializing.Contains(descriptor.Id)))
            {
                throw new InvalidOperationException(
                    $"Module '{descriptor.Id}' cannot be re-registered after its initialization has started.");
            }

            modules[descriptor.Id] = descriptor;
        }

        if (DspCore.IsInitialized)
        {
            InitializeLate(descriptor.Id);
        }
    }

    internal void InitializeAll()
    {
        var ordered = GetAll();
        // A dependency later in the sorted batch is part of the cycle fallback. Recursing into it would reverse that order.
        var remaining = new HashSet<string>(ordered.Select(module => module.Id), StringComparer.Ordinal);
        foreach (var module in ordered)
        {
            remaining.Remove(module.Id);
            TryInitialize(module.Id, remaining);
        }

        DrainPending();
    }

    /// <summary>
    /// 尝试按模块 ID 获取模块描述；ID 为 null、空串或空白时返回 false。
    /// Tries to get a module descriptor by module id; returns false when the id is null, empty, or whitespace.
    /// </summary>
    /// <param name="id">模块 ID。Module id.</param>
    /// <param name="descriptor">返回的模块描述。Returned module descriptor.</param>
    /// <returns>找到模块时返回 true。Returns true when the module exists.</returns>
    public bool TryGet(string id, out ModuleDescriptor descriptor)
    {
        descriptor = null!;
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        lock (syncRoot)
        {
            return modules.TryGetValue(id, out descriptor!);
        }
    }

    /// <summary>
    /// 获取所有已注册模块，按依赖拓扑、优先级和 ID 排序。
    /// Gets all registered modules ordered by dependency topology, priority, and ID.
    /// </summary>
    /// <returns>模块描述快照。Snapshot of module descriptors.</returns>
    public IReadOnlyCollection<ModuleDescriptor> GetAll()
    {
        List<ModuleDescriptor> items;
        lock (syncRoot)
        {
            items = new List<ModuleDescriptor>(modules.Values);
        }

        if (items.Count <= 1)
        {
            return items.ToArray();
        }

        var byId = new Dictionary<string, ModuleDescriptor>(items.Count, StringComparer.Ordinal);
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
        var ordered = new List<ModuleDescriptor>(items.Count);
        while (ordered.Count < items.Count)
        {
            if (ready.Count == 0)
            {
                // Only relax cycles. An ordinary dependent must still wait for the cycle members it uses.
                ready.AddRange(items.Where(item => indegree[item.Id] > 0 && InCycle(item.Id)));
                ready.Sort(CompareDescriptors);
                var cycleIds = string.Join(", ", ready.Select(item => item.Id));
                DspCore.Logger?.LogWarning($"Detected circular module dependency ({cycleIds}), falling back to priority and ID order for cyclic entries.");
                DspCore.Diagnostics.Warn(DSPCorePlugin.PluginGuid, "core.module.cycle", "Circular module dependency detected.", cycleIds);
                foreach (var item in ready) indegree[item.Id] = 0;
            }
            else
            {
                ready.Sort(CompareDescriptors);
            }
            var next = ready[0];
            ready.RemoveAt(0);
            ordered.Add(next);

            foreach (var dep in dependents[next.Id])
            {
                if (indegree[dep] > 0 && --indegree[dep] == 0)
                {
                    ready.Add(byId[dep]);
                }
            }
        }

        return ordered.ToArray();

        bool InCycle(string id)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var stack = new Stack<string>();
            stack.Push(id);
            while (stack.Count > 0)
            {
                foreach (var dependent in dependents[stack.Pop()])
                {
                    if (dependent == id) return true;
                    if (seen.Add(dependent)) stack.Push(dependent);
                }
            }
            return false;
        }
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
        ModuleDescriptor descriptor;
        lock (syncRoot)
        {
            if (initialized.Contains(id))
            {
                return true;
            }

            if (initializing.Contains(id) || !modules.TryGetValue(id, out descriptor!))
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
                        known = modules.ContainsKey(depId);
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

                if (initializing.Contains(id) || !modules.TryGetValue(id, out descriptor!))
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

                        if (!modules.TryGetValue(id, out var descriptor))
                        {
                            pending.RemoveAt(i);
                            i--;
                            continue;
                        }

                        if (HasInitializingDependency(descriptor))
                        {
                            continue;
                        }

                        if (bestIndex < 0 || CompareDescriptors(descriptor, modules[pending[bestIndex]]) < 0)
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

    private bool HasInitializingDependency(ModuleDescriptor descriptor)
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

    private static int CompareDescriptors(ModuleDescriptor left, ModuleDescriptor right)
    {
        var priority = left.Priority.CompareTo(right.Priority);
        return priority != 0 ? priority : string.CompareOrdinal(left.Id, right.Id);
    }

    private static void InvokeInitialize(ModuleDescriptor descriptor)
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
            DspCore.Logger?.LogError($"DSPCore module {descriptor.Id} initialization failed: {ex}");
        }
    }
}
