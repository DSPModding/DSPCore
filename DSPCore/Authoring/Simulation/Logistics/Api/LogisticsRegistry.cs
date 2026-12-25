using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>收集各模组的运输船速度和航程能量修饰器，按优先级组合并支持移除。 Collects ship speed and trip energy modifiers from mods, composes them by priority, and supports removal.</summary>
internal sealed class LogisticsRegistry
{
    private readonly object gate = new();
    private bool rebuildingShips, rebuildingEnergy, refreshShips, refreshEnergy;
    private readonly Dictionary<(string Owner, string Id), ShipEntry> shipEntries = new();
    private readonly Dictionary<(string Owner, string Id), EnergyEntry> energyEntries = new();
    private volatile ShipEntry[] shipModifiers = Array.Empty<ShipEntry>();
    private volatile EnergyEntry[] energyModifiers = Array.Empty<EnergyEntry>();

    /// <summary>是否存在生效中的运输船速度修饰器。 Whether any ship speed modifier is currently active.</summary>
    internal bool HasShipSpeedModifiers => shipModifiers.Length != 0;

    /// <summary>是否存在生效中的航程能量修饰器。 Whether any trip energy modifier is currently active.</summary>
    internal bool HasTripEnergyModifiers => energyModifiers.Length != 0;

    /// <summary>注册或替换运输船速度修饰器，重复注册同一模组同 ID 会覆盖旧条目。 Registers or replaces a ship speed modifier; the same owner and ID overwrites the old entry.</summary>
    /// <param name="id">模组内唯一 ID。Mod-unique ID.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="modifier">上下文修饰回调。Context modifier callback.</param>
    /// <param name="priority">数值越大越先执行。Higher values run first.</param>
    /// <param name="clampBoundaryOvershoot">是否按剩余边界距离限制单 Tick 位移。Whether to clamp per-tick displacement to the remaining boundary distance.</param>
    /// <param name="isEnabled">可选启用条件，刷新时求值。Optional enabled condition evaluated on refresh.</param>
    /// <returns>释放后移除该修饰器的句柄。Handle that removes the modifier when disposed.</returns>
    public IDisposable RegisterShipModifier(
        string id,
        string ownerModGuid,
        LogisticsModifier<LogisticsShipSpeedContext> modifier,
        int priority = 0,
        bool clampBoundaryOvershoot = false,
        Func<bool>? isEnabled = null)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(ownerModGuid))
        {
            throw new ArgumentException("Logistics modifiers require an owner GUID and an ID.");
        }

        if (modifier == null)
        {
            throw new ArgumentNullException(nameof(modifier));
        }

        var owner = ownerModGuid.Trim();
        var key = id.Trim();
        var entry = new ShipEntry(owner, key, modifier, priority, clampBoundaryOvershoot, isEnabled);
        lock (gate)
        {
            shipEntries[(owner, key)] = entry;
        }
        RebuildShips();

        return new Registration(this, owner, key, entry);
    }

    /// <summary>注册或替换航程能量修饰器，重复注册同一模组同 ID 会覆盖旧条目。 Registers or replaces a trip energy modifier; the same owner and ID overwrites the old entry.</summary>
    /// <param name="id">模组内唯一 ID。Mod-unique ID.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="modifier">上下文修饰回调。Context modifier callback.</param>
    /// <param name="priority">数值越大越先执行。Higher values run first.</param>
    /// <param name="isEnabled">可选启用条件，刷新时求值。Optional enabled condition evaluated on refresh.</param>
    /// <returns>释放后移除该修饰器的句柄。Handle that removes the modifier when disposed.</returns>
    public IDisposable RegisterTripEnergyModifier(
        string id,
        string ownerModGuid,
        LogisticsModifier<LogisticsTripEnergyContext> modifier,
        int priority = 0,
        Func<bool>? isEnabled = null)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(ownerModGuid))
        {
            throw new ArgumentException("Logistics modifiers require an owner GUID and an ID.");
        }

        if (modifier == null)
        {
            throw new ArgumentNullException(nameof(modifier));
        }

        var owner = ownerModGuid.Trim();
        var key = id.Trim();
        var entry = new EnergyEntry(owner, key, modifier, priority, isEnabled);
        lock (gate)
        {
            energyEntries[(owner, key)] = entry;
        }
        RebuildEnergy();

        return new Registration(this, owner, key, entry);
    }

    /// <summary>重新求值启用条件并刷新生效顺序。 Re-evaluates enabled conditions and refreshes effective order.</summary>
    public void Refresh()
    {
        RebuildShips(refresh: true);
        RebuildEnergy(refresh: true);
    }

    /// <summary>返回按生效顺序排列的修饰器描述行。 Returns modifier description lines in effective order.</summary>
    public IReadOnlyList<string> Describe()
    {
        var lines = new List<string>();
        foreach (var entry in shipModifiers)
        {
            lines.Add(FormattableString.Invariant($"ship {entry.Owner}/{entry.Id}: priority {entry.Priority} | clamp {entry.ClampBoundaryOvershoot}"));
        }

        foreach (var entry in energyModifiers)
        {
            lines.Add(FormattableString.Invariant($"energy {entry.Owner}/{entry.Id}: priority {entry.Priority}"));
        }

        return lines;
    }

    internal void ApplyShipSpeed(ref LogisticsShipSpeedContext context)
    {
        foreach (var entry in shipModifiers)
        {
            var previous = context;
            if (entry.ClampBoundaryOvershoot)
            {
                context.ClampBoundaryOvershoot = true;
            }

            try
            {
                entry.Modifier(ref context);
                context.SailSpeed = Sanitize(context.SailSpeed, previous.SailSpeed);
                context.WarpSpeed = context.WarpSpeed == 0 ? 0 : Sanitize(context.WarpSpeed, previous.WarpSpeed);
            }
            catch (Exception ex)
            {
                context = previous;
                DspCore.Logger?.LogWarning($"Logistics ship modifier {entry.Owner}/{entry.Id}: {ex.Message}");
            }
        }
    }

    internal void ApplyTripEnergy(ref LogisticsTripEnergyContext context)
    {
        foreach (var entry in energyModifiers)
        {
            var previous = context;
            try
            {
                entry.Modifier(ref context);
                if (double.IsNaN(context.EnergyMultiplier) || double.IsInfinity(context.EnergyMultiplier) || context.EnergyMultiplier < 0)
                    context = previous;
            }
            catch (Exception ex)
            {
                context = previous;
                DspCore.Logger?.LogWarning($"Logistics trip energy modifier {entry.Owner}/{entry.Id}: {ex.Message}");
            }
        }
    }

    private static float Sanitize(float value, float fallback) =>
        float.IsNaN(value) || float.IsInfinity(value) || value <= 0f ? fallback : value;

    private void Remove(string owner, string key, object entry)
    {
        lock (gate)
        {
            if (entry is ShipEntry ship && shipEntries.TryGetValue((owner, key), out var currentShip) && ReferenceEquals(currentShip, ship))
            {
                shipEntries.Remove((owner, key));
            }
            else if (entry is EnergyEntry energy && energyEntries.TryGetValue((owner, key), out var currentEnergy) && ReferenceEquals(currentEnergy, energy))
            {
                energyEntries.Remove((owner, key));
            }
            else return;
        }
        if (entry is ShipEntry) RebuildShips();
        else RebuildEnergy();
    }

    private void RebuildShips(bool refresh = false) => Rebuild(shipEntries, ref rebuildingShips, ref refreshShips, refresh,
        entry => IsActive(entry.IsEnabled, "ship", entry.Owner, entry.Id),
        entry => entry.Priority, result => shipModifiers = result);

    private void RebuildEnergy(bool refresh = false) => Rebuild(energyEntries, ref rebuildingEnergy, ref refreshEnergy, refresh,
        entry => IsActive(entry.IsEnabled, "trip energy", entry.Owner, entry.Id),
        entry => entry.Priority, result => energyModifiers = result);

    private void Rebuild<T>(Dictionary<(string Owner, string Id), T> entries, ref bool rebuilding, ref bool requested, bool refresh,
        Func<T, bool> evaluate, Func<T, int> priority, Action<T[]> publish) where T : class
    {
        lock (gate)
        {
            if (rebuilding)
            {
                requested |= refresh;
                return;
            }
            requested = false;
            rebuilding = true;
        }

        // A predicate can replace itself or dispose another entry. Evaluate each instance once
        // outside the lock and publish only the current registrations, including reentrant additions.
        try
        {
            var evaluated = new Dictionary<T, bool>();
            const int maxPasses = 32;
            for (int pass = 0; ; pass++)
            {
                T[] pending;
                lock (gate)
                {
                    if (requested && pass < maxPasses)
                    {
                        requested = false;
                        evaluated.Clear();
                    }
                    var ordered = entries.OrderByDescending(pair => priority(pair.Value))
                        .ThenBy(pair => pair.Key.Owner, StringComparer.Ordinal)
                        .ThenBy(pair => pair.Key.Id, StringComparer.Ordinal).Select(pair => pair.Value).ToArray();
                    pending = ordered.Where(entry => !evaluated.ContainsKey(entry)).ToArray();
                    if (pending.Length == 0 || pass == maxPasses)
                    {
                        publish(ordered.Where(entry => evaluated.TryGetValue(entry, out bool enabled) && enabled).ToArray());
                        rebuilding = false;
                        if (pending.Length == 0) return;
                        break;
                    }
                }
                foreach (var entry in pending) evaluated[entry] = evaluate(entry);
            }
        }
        catch
        {
            lock (gate) rebuilding = false;
            throw;
        }
        DspCore.Logger?.LogWarning("Logistics predicates keep changing registrations. Unevaluated modifiers are inactive until the next refresh.");
    }

    private static bool IsActive(Func<bool>? isEnabled, string kind, string owner, string id)
    {
        try
        {
            return isEnabled?.Invoke() ?? true;
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"Logistics {kind} modifier {owner}/{id} enabled check: {ex.Message}");
            return false;
        }
    }

    private sealed class ShipEntry
    {
        internal ShipEntry(string owner, string id, LogisticsModifier<LogisticsShipSpeedContext> modifier, int priority, bool clampBoundaryOvershoot, Func<bool>? isEnabled)
        {
            Owner = owner;
            Id = id;
            Modifier = modifier;
            Priority = priority;
            ClampBoundaryOvershoot = clampBoundaryOvershoot;
            IsEnabled = isEnabled;
        }

        internal string Owner { get; }
        internal string Id { get; }
        internal LogisticsModifier<LogisticsShipSpeedContext> Modifier { get; }
        internal int Priority { get; }
        internal bool ClampBoundaryOvershoot { get; }
        internal Func<bool>? IsEnabled { get; }
    }

    private sealed class EnergyEntry
    {
        internal EnergyEntry(string owner, string id, LogisticsModifier<LogisticsTripEnergyContext> modifier, int priority, Func<bool>? isEnabled)
        {
            Owner = owner;
            Id = id;
            Modifier = modifier;
            Priority = priority;
            IsEnabled = isEnabled;
        }

        internal string Owner { get; }
        internal string Id { get; }
        internal LogisticsModifier<LogisticsTripEnergyContext> Modifier { get; }
        internal int Priority { get; }
        internal Func<bool>? IsEnabled { get; }
    }

    private sealed class Registration : IDisposable
    {
        private LogisticsRegistry? registry;
        private readonly string owner;
        private readonly string key;
        private readonly object entry;

        internal Registration(LogisticsRegistry registry, string owner, string key, object entry)
        {
            this.registry = registry;
            this.owner = owner;
            this.key = key;
            this.entry = entry;
        }

        public void Dispose()
        {
            var current = registry;
            if (current == null)
            {
                return;
            }

            registry = null;
            current.Remove(owner, key, entry);
        }
    }
}
