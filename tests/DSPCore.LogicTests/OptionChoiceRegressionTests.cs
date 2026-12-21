using System;
using System.Globalization;
using DSPCore;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static class OptionChoiceRegressionTests
{
    public static void Run()
    {
        ChoiceMetadataResolution();
        InvalidNumericFormatFallback();
        ReplicatorCountTemplateOrigin();
    }

    private static void ChoiceMetadataResolution()
    {
        OptionRuntime.BindForTests();
        var mod = DspCore.Bind("display.choices", ModKind.Standard);
        var mode = mod.OptionsSection("layout").ShowInSettings().BindChoice("mode", "auto",
            [new OptionChoice("auto", "Automatic"), new OptionChoice("manual", "Manual")]);
        True(Options.TryGetOption("display.choices", "layout", "mode", out var choiceOptions), "bound dropdown available to settings");
        True(OptionRuntime.HasChoices(choiceOptions), "choice descriptor renders a dropdown");
        mode.Value = OptionRuntime.ResolveChoiceValue(choiceOptions, 1);
        var saved = mod.OptionsScope().ExportValues();
        Equal("manual", saved[0].Value, "snapshot stores the selected id without the translated caption");
        mode.Reset();
        Equal("auto", mode.Value, "reset selects original choice");
        mod.OptionsScope().ImportValues(saved);
        Equal("Manual", OptionRuntime.ResolveChoiceLabel(choiceOptions, mode.Value), "restored id selects the right caption");
        Equal(2, OptionRuntime.ResolveChoiceCount(choiceOptions), "choice count");
        SequenceEqual(new[] { "Automatic", "Manual" }, OptionRuntime.ResolveChoiceLabels(choiceOptions), "choice labels");
        Equal(1, OptionRuntime.FindChoiceIndex(choiceOptions, "MANUAL"), "choice index lookup is case-insensitive");
        Equal("manual", OptionRuntime.ResolveChoiceValue(choiceOptions, 1), "choice writeback value");
        Equal("Manual", OptionRuntime.ResolveChoiceLabel(choiceOptions, "MANUAL"), "choice label lookup is case-insensitive");
        Equal(string.Empty, OptionRuntime.ResolveChoiceValue(choiceOptions, 2), "out-of-range choice index has no writeback value");
        Equal(string.Empty, OptionRuntime.ResolveChoiceValue(choiceOptions, -1), "negative choice index has no writeback value");

        var localized = new OptionDescriptor("display", "mode", "automatic", "Layout", null, OptionValueKind.Enum)
        {
            Choices = [new OptionChoice("automatic", "Default"), new OptionChoice("manual", "Default")]
        };
        var selected = OptionRuntime.FindChoiceIndex(localized, "MANUAL");
        Equal("manual", OptionRuntime.ResolveChoiceValue(localized, selected), "duplicate captions cannot redirect a saved selection");
        Equal(-1, OptionRuntime.FindChoiceIndex(localized, "Default"), "a caption is never a persisted id");
        Equal("removed", OptionRuntime.ResolveChoiceLabel(localized, "removed"), "unknown legacy value remains identifiable");

        var rawChoices = new OptionDescriptor("h15", "raw", "red", "desc", null, OptionValueKind.Enum)
        {
            Choices = new OptionChoice[] { "red", "blue" }
        };
        True(OptionRuntime.HasChoices(rawChoices), "raw Choices descriptor renders a dropdown");
        SequenceEqual(new[] { "red", "blue" }, OptionRuntime.ResolveChoiceLabels(rawChoices), "raw Choices labels");
        Equal("blue", OptionRuntime.ResolveChoiceValue(rawChoices, 1), "raw Choices writeback value");
        Equal("red", OptionRuntime.ResolveChoiceLabel(rawChoices, "red"), "raw Choices label falls back to value");

        var empty = new OptionDescriptor("h15", "empty", "value", "desc", null, OptionValueKind.Enum);
        False(OptionRuntime.HasChoices(empty), "empty enum descriptor has no dropdown choices");
        Equal(0, OptionRuntime.ResolveChoiceCount(empty), "empty enum choice count");
        Equal(0, OptionRuntime.ResolveChoiceLabels(empty).Length, "empty enum labels");
        Equal(-1, OptionRuntime.FindChoiceIndex(empty, "value"), "empty enum has no index");
        Equal(string.Empty, OptionRuntime.ResolveChoiceValue(empty, 0), "empty enum has no writeback value");
    }

    private static void InvalidNumericFormatFallback()
    {
        var invalid = new OptionDescriptor("h15", "format", "1", "desc", null, OptionValueKind.FloatRange) { Format = "Q" };
        False(OptionRuntime.IsValidNumericFormat(invalid.Format), "invalid format is rejected");
        False(OptionRuntime.IsValidNumericFormat("F999999999"), "extreme numeric precision is rejected before formatting");
        True(OptionRuntime.IsValidNumericFormat("P0"), "percent format is accepted");
        Equal("0.###", OptionRuntime.ResolveFormat(invalid, "0.###"), "invalid option format falls back to caller format");
        Equal("1.25", OptionRuntime.FormatNumber(invalid, 1.25f, "0.###"), "float formatting does not throw on invalid format");
        Equal("1.25", OptionRuntime.FormatNumber(invalid, 1.25d, "0.###"), "double formatting does not throw on invalid format");
        Equal("1.25", OptionRuntime.FormatNumber(invalid, 1.25f, "Q"), "invalid fallback format falls back to invariant general format");
        Equal("1.250", OptionRuntime.FormatRawValue(invalid, "1.250"), "invalid raw value format leaves raw text unchanged");

        var valid = new OptionDescriptor("h15", "valid", "0.25", "desc", null, OptionValueKind.FloatRange) { Format = "P0" };
        Equal("P0", OptionRuntime.ResolveFormat(valid, "0.###"), "valid option format is preserved");
        Equal(0.25f.ToString("P0", CultureInfo.InvariantCulture), OptionRuntime.FormatNumber(valid, 0.25f, "0.###"), "valid percent formatting");
        var validRaw = new OptionDescriptor("h15", "validRaw", "1.26", "desc", null, OptionValueKind.FloatRange) { Format = "0.0" };
        Equal("1.3", OptionRuntime.FormatRawValue(validRaw, "1.26"), "valid raw value formatting still applies");
    }

    private static void ReplicatorCountTemplateOrigin()
    {
        var iconTemplate = new GameObject("icon-template").transform;
        var buttonTemplate = new GameObject("button-template").transform;
        var countTemplate = new GameObject("count-template").transform;
        var iconCountTemplate = new GameObject("icon-count-template").transform;
        iconCountTemplate.SetParent(iconTemplate);
        var unrelatedTemplate = new GameObject("unrelated-template").transform;
        var wrapper = new GameObject("count-background").transform;
        wrapper.SetParent(buttonTemplate);
        countTemplate.SetParent(wrapper);

        Equal(MultiProductLayout.ReplicatorCountOrigin.ButtonClone,
            MultiProductLayout.ResolveReplicatorCountOrigin(countTemplate, iconTemplate, buttonTemplate, true),
            "count under the original button template reuses the cloned button count instead of cloning again");
        Equal(MultiProductLayout.ReplicatorCountOrigin.IconClone,
            MultiProductLayout.ResolveReplicatorCountOrigin(iconCountTemplate, iconTemplate, buttonTemplate, true),
            "count under the icon template follows the cloned icon");
        Equal(MultiProductLayout.ReplicatorCountOrigin.Separate,
            MultiProductLayout.ResolveReplicatorCountOrigin(countTemplate, iconTemplate, buttonTemplate, false),
            "no distinct button clone keeps a separate count clone");
        Equal(MultiProductLayout.ReplicatorCountOrigin.Separate,
            MultiProductLayout.ResolveReplicatorCountOrigin(countTemplate, iconTemplate, null, true),
            "missing button template keeps a separate count clone");
        Equal(MultiProductLayout.ReplicatorCountOrigin.Separate,
            MultiProductLayout.ResolveReplicatorCountOrigin(unrelatedTemplate, iconTemplate, buttonTemplate, true),
            "unrelated count template keeps a separate count clone");
    }

    private static void True(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void False(bool condition, string message)
    {
        if (condition) throw new InvalidOperationException(message);
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!object.Equals(expected, actual))
        {
            throw new InvalidOperationException(message + ": expected " + expected + ", got " + actual);
        }
    }

    private static void SequenceEqual(string[] expected, string[] actual, string message)
    {
        if (expected.Length != actual.Length)
        {
            throw new InvalidOperationException(message + ": expected length " + expected.Length + ", got " + actual.Length);
        }

        for (int i = 0; i < expected.Length; i++)
        {
            if (!string.Equals(expected[i], actual[i], StringComparison.Ordinal))
            {
                throw new InvalidOperationException(message + ": index " + i + " expected " + expected[i] + ", got " + actual[i]);
            }
        }
    }
}
