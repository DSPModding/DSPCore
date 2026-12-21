using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void OptionInteractionTests()
    {
        OptionRuntime.BindForTests();
        OptionChangedSubscribersIsolated();
        OptionNonFiniteWritesRejected();
        OptionPresentationNotifications();
        OptionConfigDescriptionAndTooltipMeasure();
        var malformed = new OptionDescriptor("ui", "bad-format", "1", "") { Format = "Q" };
        Equal("1.25", OptionRuntime.FormatNumber(malformed, 1.25f, "0.##"), "invalid format does not block the settings page");
    }

    private static void OptionChangedSubscribersIsolated()
    {
        var mod = new ModContext("mod.interactions", ModKind.Standard, "", typeof(Program).Assembly, null);
        var section = mod.OptionsPage("Interactions", pageId: "interactions").Section("general");
        var flag = section.BindBool("Flag", false, "Flag description");
        var deliveries = new System.Collections.Generic.List<(bool sent, bool current)>();
        flag.Changed += _ => throw new InvalidOperationException("subscriber failure");
        flag.Changed += value => deliveries.Add((value, flag.Value));
        var failures = DspCore.Errors.Reports.Count;
        flag.Value = true;
        Equal(failures + 1, DspCore.Errors.Reports.Count, "subscriber exception reported once");
        Equal((true, true), deliveries[0], "next listener reads the committed edit");
        flag.Reset();
        Equal((false, false), deliveries[1], "reset still delivers the committed default");
        Equal(2, deliveries.Count, "one surviving delivery per change");
        False(flag.Value, "throwing listener cannot roll back reset");

        int fluentCalls = 0;
        var fluent = section.BindInt("Fluent", 1, "Fluent description");
        var subscribed = fluent.OnChanged(value => fluentCalls += value);
        fluent.Value = 4;
        Equal(4, fluentCalls, "OnChanged subscribes a value callback");
        subscribed.Dispose();
        var observed = new System.Collections.Generic.List<int>();
        using var replacement = fluent.OnChanged(value => observed.Add(value));
        subscribed.Dispose();
        fluent.Value = 5;
        Equal(4, fluentCalls, "disposing the subscription stops callbacks");
        var snapshot = mod.OptionsScope().ExportValues();
        fluent.Reset();
        mod.OptionsScope().ImportValues(snapshot);
        Equal("5,1,5", string.Join(",", observed), "new subscriber sees edit, reset and restore after stale disposal");
        Equal(4, fluentCalls, "retired listener stays detached across import");
        Equal(5, fluent.Value, "import restores typed value");
    }

    private static void OptionNonFiniteWritesRejected()
    {
        var mod = new ModContext("mod.interactions", ModKind.Standard, "", typeof(Program).Assembly, null);
        var section = mod.OptionsPage("Numbers", pageId: "numbers").Section("numbers");
        var ratio = section.BindFloat("Ratio", 0.5f, "Ratio description");
        var wide = section.BindDouble("Wide", 1.25d, "Wide description");
        int changes = 0;
        ratio.Changed += _ => changes++;

        ratio.Value = float.NaN;
        Equal(0.5f, ratio.Value, "float option rejects NaN");
        ratio.Value = float.PositiveInfinity;
        Equal(0.5f, ratio.Value, "float option rejects Infinity");
        ratio.Value = float.NegativeInfinity;
        Equal(0.5f, ratio.Value, "float option rejects negative Infinity");
        Equal(0, changes, "rejected floats do not raise Changed");

        ratio.Value = 0.75f;
        Equal(0.75f, ratio.Value, "finite float writes through");
        Equal(1, changes, "finite float change notifies subscribers");

        False(OptionRuntime.SetString("mod.interactions", "numbers", "Ratio", "NaN"), "raw NaN write rejected");
        False(OptionRuntime.SetString("mod.interactions", "numbers", "Ratio", "Infinity"), "raw Infinity write rejected");
        True(OptionRuntime.TryGetString("mod.interactions", "numbers", "Ratio", out var rawRatio), "ratio raw value exists");
        Equal("0.75", rawRatio, "rejected raw writes leave stored value intact");
        Equal(0.75f, ratio.Value, "rejected raw writes leave option cache intact");

        wide.Value = double.NaN;
        Equal(1.25d, wide.Value, "double option rejects NaN");
        wide.Value = double.NegativeInfinity;
        Equal(1.25d, wide.Value, "double option rejects Infinity");
        False(OptionRuntime.SetString("mod.interactions", "numbers", "Wide", "NaN"), "raw double NaN write rejected");
        True(OptionRuntime.SetString("mod.interactions", "numbers", "Wide", "2.5"), "raw finite double write accepted");
        Equal(2.5d, wide.Value, "raw finite double updates the handle");
    }

    private static void OptionPresentationNotifications()
    {
        var mod = new ModContext("mod.interactions", ModKind.Standard, "", typeof(Program).Assembly, null);
        var section = mod.OptionsPage("Presentation", pageId: "presentation").Section("presentation");
        var toggle = section.BindBool("Toggle", false, "Toggle description");
        int events = 0;
        Action<string, string, string> listener = (owner, sectionName, key) =>
        {
            if (owner == "mod.interactions" && sectionName == "presentation" && key == "Toggle") events++;
        };
        OptionRuntime.PresentationChanged += listener;
        try
        {
            toggle.DisplayName("Shown");
            toggle.Tooltip("Tip");
            toggle.EnabledWhen(() => true);
            toggle.VisibleWhen(() => true);
            toggle.ReadOnlyWhen(() => false);
            True(events >= 5, "fluent metadata methods notify presentation listeners");
            int beforeValue = events;
            toggle.Value = true;
            True(events > beforeValue, "value changes notify presentation listeners");
        }
        finally
        {
            OptionRuntime.PresentationChanged -= listener;
        }

        int isolatedCalls = 0;
        Action<string, string, string> throwing = (_, _, _) => throw new InvalidOperationException("presentation failure");
        Action<string, string, string> counted = (_, _, _) => isolatedCalls++;
        OptionRuntime.PresentationChanged += throwing;
        OptionRuntime.PresentationChanged += counted;
        try
        {
            toggle.Tooltip("Tip 2");
            Equal(1, isolatedCalls, "presentation listener failures are isolated");
        }
        finally
        {
            OptionRuntime.PresentationChanged -= throwing;
            OptionRuntime.PresentationChanged -= counted;
        }
    }

    private static void OptionConfigDescriptionAndTooltipMeasure()
    {
        DspCore.Resources.RegisterLocalization(new LocalizationEntry("desc.translated", "enUS", "Translated description", "mod.cfg"));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry("tip.long", "enUS", new string('x', 140), "mod.cfg"));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry("tip.short", "enUS", "Short", "mod.cfg"));
        Localization.CurrentLanguageLCID = Localization.LCID_ENUS;

        var configFile = new BepInEx.Configuration.ConfigFile();
        var mod = new ModContext("mod.cfg", ModKind.Standard, "", typeof(Program).Assembly, configFile);
        var section = mod.OptionsSection("cfg", "Config", pageId: "cfg");
        section.BindBool("TranslatedFlag", true, "desc.translated", new OptionUi { Tooltip = "tip.short" });
        section.BindBool("RawFlag", true, "raw.description", new OptionUi { Tooltip = "tip.long" });
        section.BindBool("NoTipFlag", true, "raw.description");

        Equal("Translated description", configFile["cfg", "TranslatedFlag"].Description.Description,
            "cfg description localizes a translation key");
        Equal("raw.description", configFile["cfg", "RawFlag"].Description.Description,
            "cfg description keeps text when no translation exists");

        True(Options.TryGetOption("mod.cfg", "cfg", "TranslatedFlag", out var shortDescriptor), "short tooltip descriptor exists");
        Equal(18f, OptionRuntime.ResolveTooltipHeight(shortDescriptor!, 400f, 12, 18f), "single-line tooltip height");
        True(Options.TryGetOption("mod.cfg", "cfg", "RawFlag", out var longDescriptor), "long tooltip descriptor exists");
        float longHeight = OptionRuntime.ResolveTooltipHeight(longDescriptor!, 100f, 12, 18f);
        True(longHeight > 18f, "long tooltip height exceeds one line");
        True(longHeight >= 36f, "long tooltip height spans multiple lines");
        True(Options.TryGetOption("mod.cfg", "cfg", "NoTipFlag", out var noTipDescriptor), "no-tooltip descriptor exists");
        Equal(0f, OptionRuntime.ResolveTooltipHeight(noTipDescriptor!, 400f, 12, 18f), "missing tooltip has zero height");

        Equal(0, OptionRuntime.MeasureWrappedLineCount("", 100f, 12), "empty tooltip has no lines");
        Equal(1, OptionRuntime.MeasureWrappedLineCount("short", 200f, 12), "short tooltip uses one line");
        True(OptionRuntime.MeasureWrappedLineCount(new string('x', 140), 100f, 12) > 1, "long ascii tooltip wraps");
        True(OptionRuntime.MeasureWrappedLineCount(new string('长', 30), 100f, 12) >= 3, "wide characters wrap sooner");
    }
}
