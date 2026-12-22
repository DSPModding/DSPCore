using System;

namespace DSPCore;

internal static class ProliferatorRuntime
{
    private static double[,]? baseline;

    internal static void Initialize()
    {
        // Snapshot Cargo before downstream mods register or publish changes.
        baseline ??= CaptureBaseline();
        const string title = "dspcore.simulation.proliferator-policy";
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(title, "zh-CN", "增产修饰器聚合策略", DSPCorePlugin.PluginGuid));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(title, "en-US", "Proliferator modifier aggregation", DSPCorePlugin.PluginGuid));
        var entry = Options.CorePage()
            .Section("Simulation").BindEnum("ProliferatorAggregationPolicy", ProliferatorAggregationPolicy.Additive, title)
            .DisplayName(title).ShowInSettings();
        Options.UpdateOptionMetadata(DSPCorePlugin.PluginGuid, entry.Section, entry.Key, d => d with { ApplyImmediately = true });
        DspCore.Proliferators.Policy = entry.Value;
        entry.Changed += value =>
        {
            DspCore.Proliferators.Policy = value;
            Proliferators.Refresh();
        };
    }

    internal static void Refresh(ProliferatorRegistry registry)
    {
        var useLiveTables = ReferenceEquals(registry, DspCore.Proliferators);
        if (!registry.HasModifiers) return;
        baseline ??= CaptureBaseline();
        if (baseline == null) return;
        var values = registry.Evaluate(baseline, out var activeIssues);
        if (!useLiveTables) return;

        var incTarget = Cargo.incTable;
        var incMilliTarget = Cargo.incTableMilli;
        var numeratorTarget = Cargo.incFastDivisionNumerator;
        var accTarget = Cargo.accTable;
        var accMilliTarget = Cargo.accTableMilli;
        var powerTarget = Cargo.powerTable;
        var powerRatioTarget = Cargo.powerTableRatio;
        const int length = ProliferatorRegistry.LevelCount;
        if (incTarget is not { Length: >= length } || incMilliTarget is not { Length: >= length }
            || numeratorTarget is not { Length: >= length } || accTarget is not { Length: >= length }
            || accMilliTarget is not { Length: >= length } || powerTarget is not { Length: >= length }
            || powerRatioTarget is not { Length: >= length })
        {
            DspCore.Logger?.LogWarning("Cargo arrays must each contain all 11 proliferator levels before modifiers can be applied.");
            return;
        }

        var inc = new int[length];
        var incMilli = new double[length];
        var numerator = new int[length];
        var acc = new int[length];
        var accMilli = new double[length];
        var power = new int[length];
        var powerRatio = new double[length];
        const int denominator = Cargo.incFastDivisionDenominator;
        for (var i = 0; i < length; i++)
        {
            // Fuel consumption divides by the integer numerator with a literal denominator of 40.
            // Quantize all three product representations to the same multiple of 1/40.
            var steps = Round(values[(int)ProliferatorMetric.ExtraProduct, i] * denominator);
            numerator[i] = denominator + steps;
            inc[i] = steps * (1000 / denominator);
            incMilli[i] = inc[i] / 1000.0;
            acc[i] = Round(values[(int)ProliferatorMetric.SpeedUp, i] * 1000);
            accMilli[i] = acc[i] / 1000.0;
            power[i] = Round(values[(int)ProliferatorMetric.PowerUsage, i] * 1000);
            powerRatio[i] = 1 + power[i] / 1000.0;
        }

        // Commit at the lifecycle boundary, after every table has been calculated.
        Array.Copy(inc, incTarget, length);
        Array.Copy(incMilli, incMilliTarget, length);
        Array.Copy(numerator, numeratorTarget, length);
        Array.Copy(acc, accTarget, length);
        Array.Copy(accMilli, accMilliTarget, length);
        Array.Copy(power, powerTarget, length);
        Array.Copy(powerRatio, powerRatioTarget, length);
        Production.NotifyChanged();
        DspCore.Diagnostics.SetProliferatorIssues(activeIssues);
    }

    private static double[,]? CaptureBaseline()
    {
        const int length = ProliferatorRegistry.LevelCount;
        var product = Cargo.incTableMilli;
        var speed = Cargo.accTableMilli;
        var power = Cargo.powerTable;
        if (product is not { Length: >= length } || speed is not { Length: >= length } || power is not { Length: >= length })
        {
            DspCore.Logger?.LogWarning("Cargo baseline is incomplete. DSPCore will retry on the next proliferator refresh.");
            return null;
        }

        var values = new double[ProliferatorRegistry.MetricCount, ProliferatorRegistry.LevelCount];
        for (var i = 0; i < ProliferatorRegistry.LevelCount; i++)
        {
            values[(int)ProliferatorMetric.ExtraProduct, i] = product[i];
            values[(int)ProliferatorMetric.SpeedUp, i] = speed[i];
            values[(int)ProliferatorMetric.PowerUsage, i] = power[i] / 1000.0;
        }

        return values;
    }

    private const double RoundingTolerance = 1e-12;
    private static int Round(double value)
    {
        if (double.IsNaN(value)) return 0;
        if (double.IsPositiveInfinity(value)) return int.MaxValue;
        if (double.IsNegativeInfinity(value)) return int.MinValue;
        var tolerance = RoundingTolerance * Math.Max(1.0, Math.Abs(value));
        var snapped = value >= 0 ? value + tolerance : value - tolerance;
        if (snapped >= int.MaxValue) return int.MaxValue;
        if (snapped <= int.MinValue) return int.MinValue;
        return (int)Math.Round(snapped, MidpointRounding.AwayFromZero);
    }
    internal static void ResetForTests() => baseline = null;
}
