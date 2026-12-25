using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace DSPCore;

/// <summary>管理生产过程来源和计算器缓存版本。 Manages process sources and the calculator cache version.</summary>
internal sealed class ProductionRegistry
{
    private readonly Dictionary<(string Owner, string Id, bool Single), Registration> registrations = new();
    private readonly Dictionary<(string Owner, int MachineItemId, RecipeType? RecipeType), MachineExclusion> exclusions = new();
    private long version;

    /// <summary>读取当前变更版本。 Reads the current change version.</summary>
    public long Version => Interlocked.Read(ref version);

    /// <summary>通知计算器重新查询过程和速率。 Signals calculators to refresh processes and rates.</summary>
    public void NotifyChanged() => Interlocked.Increment(ref version);

    /// <summary>注册或替换同一模组的同名提供器，释放返回值可注销。 Registers or replaces a provider within a mod and returns a removal handle.</summary>
    public IDisposable RegisterProvider(string ownerModGuid, IProductionProcessProvider provider, string? providerId = null)
    {
        if (provider == null) throw new ArgumentNullException(nameof(provider));
        return Register(ownerModGuid, providerId ?? ownerModGuid, false, provider.GetProcesses);
    }

    /// <summary>按所属模组和过程 ID 注册单个过程。 Registers one process by owner and process ID.</summary>
    public IDisposable RegisterProcess(string ownerModGuid, IProductionProcess process)
    {
        if (process == null) throw new ArgumentNullException(nameof(process));
        if (process.OwnerModGuid != ownerModGuid) throw new ArgumentException("Process owner must match the bound mod GUID.", nameof(process));
        return Register(ownerModGuid, process.ProcessId, true, () => new[] { process });
    }

    /// <summary>将指定建筑物品从原版 LDB 生产适配器排除（可选限定配方类型），释放返回值可恢复。 Excludes a machine item from the vanilla LDB adapter (optionally scoped to one recipe type) and returns a removal handle.</summary>
    public IDisposable ExcludeVanillaMachine(string ownerModGuid, int machineItemId, RecipeType? recipeType = null)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException("Mod GUID is required.", nameof(ownerModGuid));
        recipeType?.Validate();
        if (machineItemId is <= 0 or >= 12000) throw new ArgumentOutOfRangeException(nameof(machineItemId), "Machine item ID must be between 1 and 11999.");
        var exclusion = new MachineExclusion(this, (ownerModGuid.Trim(), machineItemId, recipeType));
        lock (registrations)
        {
            exclusions[exclusion.Key] = exclusion;
            NotifyChanged();
        }
        return exclusion;
    }

    internal HashSet<(int MachineItemId, RecipeType? RecipeType)> SnapshotVanillaMachineExclusions()
    {
        lock (registrations)
        {
            var set = new HashSet<(int, RecipeType?)>();
            foreach (var key in exclusions.Keys) set.Add((key.MachineItemId, key.RecipeType));
            return set;
        }
    }

    internal bool IsVanillaMachineExcluded(int machineItemId, RecipeType recipeType)
    {
        lock (registrations)
        {
            foreach (var key in exclusions.Keys)
            {
                if (key.MachineItemId == machineItemId && (key.RecipeType == null || key.RecipeType == recipeType))
                    return true;
            }
            return false;
        }
    }

    private IDisposable Register(string owner, string id, bool single, Func<IEnumerable<IProductionProcess>> getProcesses)
    {
        if (string.IsNullOrWhiteSpace(owner)) throw new ArgumentException("Mod GUID is required.", nameof(owner));
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Provider or process ID is required.", nameof(id));
        var registration = new Registration(this, (owner.Trim(), id.Trim(), single), getProcesses);
        lock (registrations)
        {
            registrations[registration.Key] = registration;
            NotifyChanged();
        }
        return registration;
    }

    /// <summary>取得过程快照，跳过并报告枚举失败的来源。 Takes a snapshot, reporting and skipping failed sources.</summary>
    public IReadOnlyList<IProductionProcess> GetProcesses(bool includeVanilla = true)
    {
        Registration[] snapshot;
        lock (registrations) snapshot = registrations.Values.ToArray();

        // Run mod code outside the lock. A lazy iterator can fail after yielding several entries.
        var processes = new List<IProductionProcess>();
        if (includeVanilla) Append(DSPCorePlugin.PluginGuid, VanillaProduction.GetProcesses);
        foreach (var entry in snapshot) Append(entry.Key.Owner, entry.GetProcesses);
        return processes.AsReadOnly();

        void Append(string owner, Func<IEnumerable<IProductionProcess>> getProcesses)
        {
            var start = processes.Count;
            try
            {
                foreach (var process in getProcesses())
                {
                    if (process == null) throw new InvalidOperationException("Production provider returned a null process.");
                    if (process.OwnerModGuid != owner) throw new InvalidOperationException("Production process owner must match its provider.");
                    processes.Add(process);
                }
            }
            catch (Exception ex)
            {
                processes.RemoveRange(start, processes.Count - start);
                DspCore.Errors.ReportException(owner, ex);
            }
        }
    }

    private sealed class Registration(ProductionRegistry registry, (string Owner, string Id, bool Single) key,
        Func<IEnumerable<IProductionProcess>> getProcesses) : IDisposable
    {
        internal readonly (string Owner, string Id, bool Single) Key = key;
        internal readonly Func<IEnumerable<IProductionProcess>> GetProcesses = getProcesses;

        public void Dispose()
        {
            lock (registry.registrations)
            {
                // Disposing a superseded handle must leave its replacement in place.
                if (!registry.registrations.TryGetValue(Key, out var current) || current != this) return;
                registry.registrations.Remove(Key);
                registry.NotifyChanged();
            }
        }
    }

    private sealed class MachineExclusion(ProductionRegistry registry, (string Owner, int MachineItemId, RecipeType? RecipeType) key) : IDisposable
    {
        internal readonly (string Owner, int MachineItemId, RecipeType? RecipeType) Key = key;

        public void Dispose()
        {
            lock (registry.registrations)
            {
                if (!registry.exclusions.TryGetValue(Key, out var current) || current != this) return;
                registry.exclusions.Remove(Key);
                registry.NotifyChanged();
            }
        }
    }
}
