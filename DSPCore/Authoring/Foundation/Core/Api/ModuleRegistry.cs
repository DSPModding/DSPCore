using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 管理 DSPCore 模块的声明、依赖和初始化状态。
/// Manages DSPCore module declarations, dependencies, and initialization state.
/// </summary>
public sealed class ModuleRegistry
{
    private readonly Dictionary<string, ModuleDescriptor> modules = new(StringComparer.Ordinal);
    private readonly HashSet<string> initialized = new(StringComparer.Ordinal);

    /// <summary>
    /// 注册一个模块描述。
    /// Registers a module descriptor.
    /// </summary>
    /// <param name="descriptor">模块描述。Module descriptor.</param>
    public void Register(ModuleDescriptor descriptor)
    {
        if (string.IsNullOrWhiteSpace(descriptor.Id))
        {
            throw new ArgumentException("Module id cannot be empty.", nameof(descriptor));
        }

        modules[descriptor.Id] = descriptor;
        if (DspCore.IsInitialized && !initialized.Contains(descriptor.Id))
        {
            InitializeWithDependencies(descriptor, new HashSet<string>(StringComparer.Ordinal));
        }
    }

    internal void InitializeAll()
    {
        foreach (var module in GetAll())
        {
            if (initialized.Add(module.Id))
            {
                InvokeInitialize(module);
            }
        }
    }

    /// <summary>
    /// 尝试按模块 ID 获取模块描述。
    /// Tries to get a module descriptor by module id.
    /// </summary>
    /// <param name="id">模块 ID。Module id.</param>
    /// <param name="descriptor">返回的模块描述。Returned module descriptor.</param>
    /// <returns>找到模块时返回 true。Returns true when the module exists.</returns>
    public bool TryGet(string id, out ModuleDescriptor descriptor)
    {
        return modules.TryGetValue(id, out descriptor!);
    }

    /// <summary>
    /// 获取所有已注册模块，按依赖拓扑顺序与 ID 排序。
    /// Gets all registered modules ordered by dependency topology and id.
    /// </summary>
    /// <returns>模块描述快照。Snapshot of module descriptors.</returns>
    public IReadOnlyCollection<ModuleDescriptor> GetAll()
    {
        var items = modules.Values.ToList();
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

                if (!modules.ContainsKey(depId))
                {
                    continue;
                }

                dependents[depId].Add(item.Id);
                indegree[item.Id]++;
            }
        }

        var ready = items.Where(item => indegree[item.Id] == 0).ToList();
        var ordered = new List<ModuleDescriptor>(items.Count);
        while (ready.Count > 0)
        {
            ready.Sort(static (left, right) => string.CompareOrdinal(left.Id, right.Id));
            var next = ready[0];
            ready.RemoveAt(0);
            ordered.Add(next);

            foreach (var dep in dependents[next.Id])
            {
                indegree[dep]--;
                if (indegree[dep] == 0)
                {
                    ready.Add(modules[dep]);
                }
            }
        }

        if (ordered.Count < items.Count)
        {
            var emitted = new HashSet<string>(ordered.Select(item => item.Id), StringComparer.Ordinal);
            var remaining = items.Where(item => !emitted.Contains(item.Id)).ToList();
            remaining.Sort(static (left, right) => string.CompareOrdinal(left.Id, right.Id));
            var cycleIds = string.Join(", ", remaining.Select(item => item.Id));
            DspCore.Logger?.LogWarning($"Detected circular module dependency ({cycleIds}); falling back to id order for cyclic entries.");
            DspCore.Diagnostics.Warn(DSPCorePlugin.PluginGuid, "core.module.cycle", "Circular module dependency detected.", cycleIds);
            ordered.AddRange(remaining);
        }

        return ordered.ToArray();
    }

    private void InitializeWithDependencies(ModuleDescriptor descriptor, HashSet<string> visiting)
    {
        if (initialized.Contains(descriptor.Id) || !visiting.Add(descriptor.Id))
        {
            return;
        }

        if (descriptor.Dependencies != null)
        {
            foreach (var depId in descriptor.Dependencies)
            {
                if (modules.TryGetValue(depId, out var depDescriptor) && !initialized.Contains(depId))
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

    private static void InvokeInitialize(ModuleDescriptor descriptor)
    {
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
