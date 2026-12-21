using System;
using System.Linq;
using DSPCore;

namespace DSPCore.LogicTests;

internal static class ProliferatorTests
{
    internal static void Run()
    {
        OptionRuntime.BindForTests();
        ProliferatorRuntime.Initialize();
        const int level = 5;
        var incTable = Cargo.incTable;
        var pristine = Cargo.incTable.ToArray();
        var speed = Cargo.accTable.ToArray();
        var power = Cargo.powerTable.ToArray();
        var enabled = true;
        var preferRange = true;
        DspCore.Proliferators.RegisterRange("winning-base", "mod.a", ProliferatorMetric.ExtraProduct, ProliferatorModifierKind.SetLevelBase, .25, 5, 10, priority: 10, isEnabled: () => enabled && preferRange);
        DspCore.Proliferators.Register("losing-base", "mod.b", ProliferatorMetric.ExtraProduct, ProliferatorModifierKind.SetLevelBase, .2, level, priority: 9, isEnabled: () => enabled);
        DspCore.Proliferators.Register("add-a", "mod.a", ProliferatorMetric.ExtraProduct, ProliferatorModifierKind.AddBonus, .05, level, isEnabled: () => enabled);
        DspCore.Proliferators.Register("add-b", "mod.b", ProliferatorMetric.ExtraProduct, ProliferatorModifierKind.AddBonus, .1, level, isEnabled: () => enabled);
        DspCore.Proliferators.Register("scale-a", "mod.a", ProliferatorMetric.ExtraProduct, ProliferatorModifierKind.Multiply, 1.25, level, isEnabled: () => enabled);
        DspCore.Proliferators.Register("scale-b", "mod.b", ProliferatorMetric.ExtraProduct, ProliferatorModifierKind.Multiply, 1.1, level, isEnabled: () => enabled);
        DspCore.Proliferators.RegisterRange("speed", "mod.a", ProliferatorMetric.SpeedUp, ProliferatorModifierKind.AddBonus, .1, 0, 5, isEnabled: () => enabled);
        DspCore.Proliferators.Register("power", "mod.a", ProliferatorMetric.PowerUsage, ProliferatorModifierKind.SetLevelBase, .875, level, isEnabled: () => enabled);
        Proliferators.Refresh();

        Equal(true, ReferenceEquals(incTable, Cargo.incTable));
        Equal(550, Cargo.incTable[level]);
        Equal(.55, Cargo.incTableMilli[level]);
        Equal(62, Cargo.incFastDivisionNumerator[level]);
        Equal(1350, Cargo.accTable[level]);
        Equal(1.35, Cargo.accTableMilli[level]);
        Equal(875, Cargo.powerTable[level]);
        Equal(1.875, Cargo.powerTableRatio[level]);
        Equal(100, Cargo.accTable[0]);
        Equal(250, Cargo.incTable[10]);
        Equal(pristine[4], Cargo.incTable[4]);
        Equal(1, Diagnostics.GetIssues().Count(issue => issue.Code == "proliferator.base-conflict"));
        Equal(true, DspCore.Proliferators.Describe().Any(line => line.Contains("mod.a/winning-base") && line.Contains("overrides")));
        Equal(true, Diagnostics.GetIssues().Any(issue => issue.Code == "proliferator.active" && issue.Subject == "winning-base"));
        Equal(false, Diagnostics.GetIssues().Any(issue => issue.Code == "proliferator.active" && issue.Subject == "losing-base"));
        Proliferators.Refresh();
        Equal(1, Diagnostics.GetIssues().Count(issue => issue.Code == "proliferator.base-conflict"));

        preferRange = false;
        Proliferators.Refresh();
        Equal(pristine[10], Cargo.incTable[10]);
        Equal(true, Diagnostics.GetIssues().Any(issue => issue.Code == "proliferator.active" && issue.Subject == "losing-base"));
        Equal(false, DspCore.Proliferators.Describe().Any(line => line.Contains("overrides")));
        Equal(1, Diagnostics.GetIssues().Count(issue => issue.Code == "proliferator.base-conflict"));
        Equal(1350, Cargo.accTable[level]);
        preferRange = true;
        Proliferators.Refresh();
        Equal(550, Cargo.incTable[level]);
        Equal(250, Cargo.incTable[10]);
        OptionRuntime.SetString("Simulation", "ProliferatorAggregationPolicy", "MaxOnly");
        Equal(450, Cargo.incTable[level]);
        Equal(false, Diagnostics.GetIssues().Any(issue => issue.Code == "proliferator.active" && issue.Subject == "add-a"));
        OptionRuntime.SetString("Simulation", "ProliferatorAggregationPolicy", "Multiplicative");
        Equal(600, Cargo.incTable[level]);

        enabled = false;
        Proliferators.Refresh();
        Equal(true, pristine.SequenceEqual(Cargo.incTable));
        Equal(true, speed.SequenceEqual(Cargo.accTable));
        Equal(true, power.SequenceEqual(Cargo.powerTable));
        Equal(1250, Cargo.accTable[level]);
        Equal(2.9, Cargo.powerTableRatio[level]);
        Equal(false, DspCore.Proliferators.Describe().Any(line => line.Contains("overrides")));
        Equal(false, Diagnostics.GetIssues().Any(issue => issue.Code == "proliferator.active"));

        DspCore.Proliferators.Register("huge", "mod.a", ProliferatorMetric.ExtraProduct, ProliferatorModifierKind.SetLevelBase, double.MaxValue, 10);
        try
        {
            DspCore.Proliferators.Register("negative", "mod.a", ProliferatorMetric.PowerUsage, ProliferatorModifierKind.SetLevelBase, -5, 10);
            throw new InvalidOperationException("Negative level base was accepted.");
        }
        catch (ArgumentOutOfRangeException) { }
        DspCore.Proliferators.Register("zero", "mod.a", ProliferatorMetric.PowerUsage, ProliferatorModifierKind.SetLevelBase, 0, 10);
        DspCore.Proliferators.Register("tie-a", "mod.a", ProliferatorMetric.SpeedUp, ProliferatorModifierKind.SetLevelBase, .52, 10);
        DspCore.Proliferators.Register("tie-b", "mod.b", ProliferatorMetric.SpeedUp, ProliferatorModifierKind.SetLevelBase, .69, 10);
        Proliferators.Refresh();
        Equal(80, Cargo.incFastDivisionNumerator[10]);
        Equal(0, Cargo.powerTable[10]);
        Equal(1.0, Cargo.powerTableRatio[10]);
        Equal(520, Cargo.accTable[10]);
        for (var i = 0; i < 11; i++)
        {
            Equal((Cargo.incFastDivisionNumerator[i] - 40) * 25, Cargo.incTable[i]);
            Equal(Cargo.incTable[i] / 1000.0, Cargo.incTableMilli[i]);
            Equal(Cargo.accTable[i] / 1000.0, Cargo.accTableMilli[i]);
            Equal(1 + Cargo.powerTable[i] / 1000.0, Cargo.powerTableRatio[i]);
        }
    }

    private static void Equal<T>(T expected, T actual)
    {
        if (!Equals(expected, actual)) throw new InvalidOperationException($"Proliferator test expected {expected}, got {actual}.");
    }
}
