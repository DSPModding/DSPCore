using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>收集各模组的增产修饰器并解析基础曲线冲突。 Collects proliferator modifiers and resolves base curve conflicts.</summary>
public sealed class ProliferatorRegistry
{
    internal const int LevelCount = 11;
    internal const int MetricCount = 3;
    private const string ConflictCode = "proliferator.base-conflict";
    private readonly Dictionary<(string Owner, string Id), Modifier> modifiers = new();
    private readonly HashSet<string> reportedConflicts = new(StringComparer.Ordinal);
    private string[] descriptions = Array.Empty<string>();
    internal ProliferatorAggregationPolicy Policy { get; set; }
    internal bool HasModifiers => modifiers.Count != 0;

    /// <summary>为一个点数注册或替换指定模组的增产修饰器。 Registers or replaces a mod's proliferator modifier for one level.</summary>
    public void Register(string id, string ownerModGuid, ProliferatorMetric metric, ProliferatorModifierKind kind, double value,
        int level, int priority = 0, Func<bool>? isEnabled = null) =>
        RegisterRange(id, ownerModGuid, metric, kind, value, level, level, priority, isEnabled);

    /// <summary>为一段点数注册或替换指定模组的增产修饰器。 Registers or replaces a mod's proliferator modifier for an inclusive level range.</summary>
    public void RegisterRange(string id, string ownerModGuid, ProliferatorMetric metric, ProliferatorModifierKind kind, double value,
        int minLevel, int maxLevel, int priority = 0, Func<bool>? isEnabled = null)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(ownerModGuid))
        {
            throw new ArgumentException("Proliferator modifiers require an owner GUID and ID.");
        }

        if (!Enum.IsDefined(typeof(ProliferatorMetric), metric) || !Enum.IsDefined(typeof(ProliferatorModifierKind), kind))
        {
            throw new ArgumentException("Unknown proliferator metric or modifier kind.");
        }

        if (minLevel < 0 || minLevel > maxLevel || maxLevel >= LevelCount)
        {
            throw new ArgumentOutOfRangeException(nameof(minLevel), "Proliferator levels must be between 0 and 10.");
        }

        if (double.IsNaN(value) || double.IsInfinity(value)
            || kind == ProliferatorModifierKind.AddBonus && value < -1
            || kind == ProliferatorModifierKind.Multiply && value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        var owner = ownerModGuid.Trim();
        var key = id.Trim();
        modifiers[(owner, key)] = new Modifier(owner, key, metric, kind, value, minLevel, maxLevel, priority, isEnabled);
    }

    /// <summary>重新求值动态条件并立即应用曲线。 Re-evaluates dynamic conditions and immediately applies the curves.</summary>
    public void Refresh() => ProliferatorRuntime.Refresh(this);

    /// <summary>获取最近一次刷新时的启用状态和基础曲线冲突。 Returns enabled states and base curve conflicts from the most recent refresh.</summary>
    public IReadOnlyList<string> Describe() => descriptions;

    internal double[,] Evaluate(double[,] baseline, out DiagnosticIssue[] activeIssues)
    {
        var enabled = new List<Modifier>();
        var lines = new List<string> { $"Proliferator aggregation: {Policy}" };
        var ordered = modifiers.Values.OrderByDescending(x => x.Priority)
            .ThenBy(x => x.Owner, StringComparer.Ordinal).ThenBy(x => x.Id, StringComparer.Ordinal).ToArray();
        foreach (var modifier in ordered)
        {
            var active = false;
            try
            {
                active = modifier.IsEnabled?.Invoke() ?? true;
            }
            catch (Exception ex)
            {
                DspCore.Logger?.LogWarning($"Proliferator modifier {modifier.Name}: {ex.Message}");
            }

            if (active) enabled.Add(modifier);
            lines.Add(FormattableString.Invariant($"{modifier.Name}: {modifier.Metric} {modifier.Kind} {modifier.Value} | levels {modifier.MinLevel}–{modifier.MaxLevel} | priority {modifier.Priority} | {(active ? "enabled" : "disabled")}"));
        }

        var applied = new HashSet<Modifier>();
        var result = new double[MetricCount, LevelCount];
        for (var index = 0; index < MetricCount; index++)
        {
            var metric = (ProliferatorMetric)index;
            for (var level = 0; level < LevelCount; level++)
            {
                result[index, level] = Resolve(enabled, metric, level, baseline[index, level], lines, applied);
            }
        }

        descriptions = lines.ToArray();
        activeIssues = ordered.Where(applied.Contains).Select(modifier => new DiagnosticIssue(
            DiagnosticSeverity.Info, modifier.Owner, "proliferator.active",
            FormattableString.Invariant($"{modifier.Metric} {modifier.Kind} {modifier.Value} at levels {modifier.MinLevel}–{modifier.MaxLevel}."),
            modifier.Id)).ToArray();
        return result;
    }

    private double Resolve(List<Modifier> enabled, ProliferatorMetric metric, int level, double baseline, List<string> lines, HashSet<Modifier> applied)
    {
        var multiplicative = Policy == ProliferatorAggregationPolicy.Multiplicative;
        Modifier? winner = null;
        Modifier? largestBonus = null;
        Modifier? largestScale = null;
        var maxOnly = Policy == ProliferatorAggregationPolicy.MaxOnly;
        double? bonus = null;
        double? scale = null;
        foreach (var modifier in enabled)
        {
            if (modifier.Metric != metric || level < modifier.MinLevel || level > modifier.MaxLevel) continue;
            var value = Math.Max(-1e100, Math.Min(1e100, modifier.Value));
            switch (modifier.Kind)
            {
                case ProliferatorModifierKind.SetLevelBase:
                    if (winner == null)
                    {
                        winner = modifier;
                        baseline = value;
                    }
                    else
                    {
                        ReportConflict(winner, modifier, level, lines);
                    }

                    break;
                case ProliferatorModifierKind.AddBonus:
                    if (!maxOnly) applied.Add(modifier);
                    else if (bonus == null || value > bonus) largestBonus = modifier;
                    bonus = Combine(bonus, multiplicative ? 1 + value : value, multiplicative);
                    break;
                case ProliferatorModifierKind.Multiply:
                    if (!maxOnly) applied.Add(modifier);
                    else if (scale == null || value > scale) largestScale = modifier;
                    scale = Combine(scale, value, product: true);
                    break;
            }
        }

        if (winner != null) applied.Add(winner);
        if (largestBonus != null) applied.Add(largestBonus);
        if (largestScale != null) applied.Add(largestScale);
        var valueWithBonus = multiplicative ? (1 + baseline) * (bonus ?? 1) - 1 : baseline + (bonus ?? 0);
        return Math.Max(0, Math.Min(metric == ProliferatorMetric.ExtraProduct ? 1.0 : 4.0, valueWithBonus * (scale ?? 1)));
    }

    private double Combine(double? current, double value, bool product)
    {
        if (current == null) return value;
        if (Policy == ProliferatorAggregationPolicy.MaxOnly) return Math.Max(current.Value, value);
        return product ? Math.Min(1e100, current.Value * value) : current.Value + value;
    }

    private void ReportConflict(Modifier winner, Modifier other, int level, List<string> lines)
    {
        var subject = $"{winner.Metric}/{level}/{winner.Name}/{other.Name}";
        var message = $"{winner.Metric} at level {level}: {winner.Name} (priority {winner.Priority}) overrides {other.Name} (priority {other.Priority}).";
        lines.Add(message);
        if (reportedConflicts.Add(subject))
        {
            Diagnostics.Warn(other.Owner, ConflictCode, message, subject);
            DspCore.Logger?.LogWarning(message);
        }
    }

    private sealed record Modifier(string Owner, string Id, ProliferatorMetric Metric, ProliferatorModifierKind Kind, double Value,
        int MinLevel, int MaxLevel, int Priority, Func<bool>? IsEnabled)
    {
        internal string Name => Owner + "/" + Id;
    }
}
