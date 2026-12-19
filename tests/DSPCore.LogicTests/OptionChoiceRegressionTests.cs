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
        var pureChoiceOptions = new OptionDescriptor("h15", "pure", "auto", "desc", null, OptionValueKind.Enum)
        {
            ChoiceOptions = new[]
            {
                new OptionChoice("auto", "Automatic"),
                new OptionChoice("manual", "Manual")
            }
        };
        True(OptionRuntime.HasChoices(pureChoiceOptions), "ChoiceOptions-only descriptor renders a dropdown");
        Equal(2, OptionRuntime.ResolveChoiceCount(pureChoiceOptions), "ChoiceOptions-only count");
        SequenceEqual(new[] { "Automatic", "Manual" }, OptionRuntime.ResolveChoiceLabels(pureChoiceOptions), "ChoiceOptions-only labels");
        Equal(1, OptionRuntime.FindChoiceIndex(pureChoiceOptions, "MANUAL"), "ChoiceOptions-only index lookup is case-insensitive");
        Equal("manual", OptionRuntime.ResolveChoiceValue(pureChoiceOptions, 1), "ChoiceOptions-only writeback value");
        Equal(string.Empty, OptionRuntime.ResolveChoiceValue(pureChoiceOptions, 2), "out-of-range choice index has no writeback value");
        Equal(string.Empty, OptionRuntime.ResolveChoiceValue(pureChoiceOptions, -1), "negative choice index has no writeback value");

        var mixed = new OptionDescriptor("h15", "mixed", "x", "desc", null, OptionValueKind.Enum, null, new[] { "a", "b" })
        {
            ChoiceOptions = new[]
            {
                new OptionChoice("x", "X"),
                new OptionChoice("y", "Y")
            }
        };
        True(OptionRuntime.HasChoices(mixed), "mixed descriptor renders a dropdown");
        SequenceEqual(new[] { "X", "Y" }, OptionRuntime.ResolveChoiceLabels(mixed), "ChoiceOptions labels win when both arrays exist");
        Equal(1, OptionRuntime.FindChoiceIndex(mixed, "y"), "mixed index follows ChoiceOptions order");
        Equal(-1, OptionRuntime.FindChoiceIndex(mixed, "b"), "Choices value is not selectable while ChoiceOptions exists");
        Equal("y", OptionRuntime.ResolveChoiceValue(mixed, 1), "writeback uses the same ChoiceOptions entry as the label");
        Equal("X", OptionRuntime.ResolveChoiceLabel(mixed, "x"), "label lookup follows ChoiceOptions");

        var rawChoices = new OptionDescriptor("h15", "raw", "red", "desc", null, OptionValueKind.Enum, null, new[] { "red", "blue" });
        True(OptionRuntime.HasChoices(rawChoices), "raw Choices descriptor renders a dropdown");
        SequenceEqual(new[] { "red", "blue" }, OptionRuntime.ResolveChoiceLabels(rawChoices), "raw Choices labels");
        Equal("blue", OptionRuntime.ResolveChoiceValue(rawChoices, 1), "raw Choices writeback value");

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
        countTemplate.SetParent(buttonTemplate);
        var iconCountTemplate = new GameObject("icon-count-template").transform;
        iconCountTemplate.SetParent(iconTemplate);
        var unrelatedTemplate = new GameObject("unrelated-template").transform;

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
