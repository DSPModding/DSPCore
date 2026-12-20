using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>收集各模组的堆叠修饰器并按当前策略计算容量。 Collects stack modifiers and calculates capacity under the current policy.</summary>
internal sealed class StackRegistry
{
    internal const int MaxStackCount = 100_000_000;
    private readonly object sync = new();
    private readonly Dictionary<(string Owner, string Id), Modifier> modifiers = new();
    private Modifier[] evaluated = Array.Empty<Modifier>();
    internal StackAggregationPolicy Policy { get; set; }
    internal bool HasModifiers
    {
        get
        {
            lock (sync) return modifiers.Count != 0;
        }
    }

    /// <summary>注册或替换同一模组下同 ID 的堆叠修饰器。 Registers or replaces a stack modifier with the same owner and ID.</summary>
    public void Register(string id, string ownerModGuid, StackScope scope, StackModifierKind kind, double value,
        int? itemId = null, EItemType? itemType = null, Func<ItemProto, bool>? predicate = null, Func<bool>? isEnabled = null)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(ownerModGuid))
        {
            throw new ArgumentException("Stack modifiers require an owner GUID and an ID.");
        }

        if (!Enum.IsDefined(typeof(StackScope), scope) || !Enum.IsDefined(typeof(StackModifierKind), kind))
        {
            throw new ArgumentException("Unknown stack modifier scope or kind.");
        }

        if (double.IsNaN(value) || double.IsInfinity(value)
            || kind == StackModifierKind.Multiply && value < 0
            || kind == StackModifierKind.AddBonus && value < -1)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        if (itemId is <= 0 or >= 12000)
        {
            throw new ArgumentOutOfRangeException(nameof(itemId));
        }

        lock (sync)
        {
            modifiers[(ownerModGuid.Trim(), id.Trim())] = new Modifier(scope, kind, value, itemId, itemType, predicate, isEnabled);
        }
    }

    /// <summary>重新求值动态条件并立即更新堆叠容量。 Re-evaluates dynamic conditions and immediately updates stack capacity.</summary>
    public void Refresh()
    {
        if (ReferenceEquals(this, DspCore.Stacks))
        {
            StackRuntime.Refresh();
        }
        else
        {
            Evaluate();
        }
    }

    /// <summary>获取所有修饰器及其最近一次刷新的状态。 Returns every registered modifier and its latest refresh state.</summary>
    public IReadOnlyList<string> Describe()
    {
        lock (sync)
        {
            var lines = new List<string> { $"Stack aggregation: {Policy}" };
            foreach (var entry in OrderedModifiers())
            {
                var modifier = entry.Value;
                var state = modifier.IsActive switch { true => "enabled", false => "disabled", null => "pending refresh" };
                lines.Add(FormattableString.Invariant($"{entry.Key.Owner}/{entry.Key.Id}: {modifier.Scope} {modifier.Kind} {modifier.Value} | item {modifier.ItemId?.ToString() ?? "*"} | type {modifier.ItemType?.ToString() ?? "*"} | {state}"));
            }

            return lines;
        }
    }

    /// <summary>按最近一次刷新的动态条件计算物品堆叠容量。 Calculates item capacity using the dynamic conditions from the most recent refresh.</summary>
    public int ResolveCapacity(ItemProto proto, StackScope scope)
    {
        if (proto == null)
        {
            throw new ArgumentNullException(nameof(proto));
        }

        return ResolveCapacity(proto, scope, proto.StackSize);
    }

    private IEnumerable<KeyValuePair<(string Owner, string Id), Modifier>> OrderedModifiers() =>
        modifiers.OrderBy(x => x.Key.Owner, StringComparer.Ordinal).ThenBy(x => x.Key.Id, StringComparer.Ordinal);

    internal void Evaluate()
    {
        KeyValuePair<(string Owner, string Id), Modifier>[] snapshot;
        lock (sync)
        {
            snapshot = OrderedModifiers().ToArray();
        }

        var enabled = new List<Modifier>();
        var states = new List<(KeyValuePair<(string Owner, string Id), Modifier> Entry, bool Active)>(snapshot.Length);
        foreach (var entry in snapshot)
        {
            var modifier = entry.Value;
            var active = false;
            try
            {
                active = modifier.IsEnabled?.Invoke() ?? true;
            }
            catch (Exception ex)
            {
                DspCore.Logger?.LogWarning($"Stack modifier {entry.Key.Owner}/{entry.Key.Id}: {ex.Message}");
            }

            states.Add((entry, active));
            if (active)
            {
                enabled.Add(modifier);
            }
        }

        lock (sync)
        {
            evaluated = enabled.ToArray();
            foreach (var (entry, active) in states)
            {
                entry.Value.IsActive = active;
            }
        }
    }

    internal (int Player, int Storage, int Delivery) ResolveCapacities(ItemProto proto, int baseline)
    {
        Modifier[] active;
        lock (sync) active = evaluated;
        var player = new ModifierTotals(Policy);
        var storage = new ModifierTotals(Policy);
        var delivery = new ModifierTotals(Policy);
        foreach (var modifier in active)
        {
            if (!modifier.Matches(proto))
            {
                continue;
            }

            if (modifier.Scope is StackScope.All or StackScope.PlayerInventory) player.Add(modifier);
            if (modifier.Scope is StackScope.All or StackScope.StorageBox) storage.Add(modifier);
            if (modifier.Scope is StackScope.All or StackScope.DeliveryPackage) delivery.Add(modifier);
        }

        return (player.Resolve(baseline), storage.Resolve(baseline), delivery.Resolve(baseline));
    }

    private int ResolveCapacity(ItemProto proto, StackScope scope, int baseline)
    {
        Modifier[] active;
        lock (sync) active = evaluated;
        var totals = new ModifierTotals(Policy);
        foreach (var modifier in active)
        {
            if ((modifier.Scope == StackScope.All || modifier.Scope == scope) && modifier.Matches(proto))
            {
                totals.Add(modifier);
            }
        }

        return totals.Resolve(baseline);
    }

    private sealed record Modifier(StackScope Scope, StackModifierKind Kind, double Value, int? ItemId,
        EItemType? ItemType, Func<ItemProto, bool>? Predicate, Func<bool>? IsEnabled)
    {
        internal bool? IsActive { get; set; }

        internal bool Matches(ItemProto proto)
        {
            if (ItemId != null && ItemId != proto.ID || ItemType != null && ItemType != proto.Type)
            {
                return false;
            }

            try
            {
                return Predicate?.Invoke(proto) ?? true;
            }
            catch (Exception ex)
            {
                DspCore.Logger?.LogWarning($"Stack modifier predicate failed for item {proto.ID}: {ex.Message}");
                return false;
            }
        }
    }

    private struct ModifierTotals
    {
        private readonly StackAggregationPolicy policy;
        private double? flat;
        private double? bonus;
        private double? multiplier;

        internal ModifierTotals(StackAggregationPolicy policy)
        {
            this.policy = policy;
            flat = bonus = multiplier = null;
        }

        internal void Add(Modifier modifier)
        {
            var value = Math.Max(-1e100, Math.Min(1e100, modifier.Value));
            switch (modifier.Kind)
            {
                case StackModifierKind.FlatAdd:
                    flat = Combine(flat, value, product: false);
                    break;
                case StackModifierKind.AddBonus:
                    var product = policy == StackAggregationPolicy.Multiplicative;
                    bonus = Combine(bonus, product ? 1 + value : value, product);
                    break;
                case StackModifierKind.Multiply:
                    multiplier = Combine(multiplier, value, product: true);
                    break;
            }
        }

        internal int Resolve(int baseline)
        {
            if (!flat.HasValue && !bonus.HasValue && !multiplier.HasValue)
            {
                return baseline;
            }

            var ratio = policy == StackAggregationPolicy.Multiplicative ? bonus ?? 1 : 1 + (bonus ?? 0);
            var scaled = Math.Max(0, baseline + (flat ?? 0)) * Math.Max(0, ratio) * (multiplier ?? 1);
            var capacity = Math.Round(scaled, MidpointRounding.AwayFromZero);
            return capacity > 1 ? (int)Math.Min(capacity, MaxStackCount) : 1;
        }

        private double Combine(double? current, double value, bool product)
        {
            if (current == null) return value;
            if (policy == StackAggregationPolicy.MaxOnly) return Math.Max(current.Value, value);
            return product ? Math.Min(1e100, current.Value * value) : current.Value + value;
        }
    }
}
