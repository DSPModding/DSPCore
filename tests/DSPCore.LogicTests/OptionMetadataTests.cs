using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void OptionMetadataTests()
    {
        OptionRuntime.BindForTests();
        const string mod = "mod.metadata";
        const string sectionName = "general";
        var page = Options.Page("metadata", mod, "Metadata Settings");
        var section = page.Section(sectionName);

        OptionDescriptor Current(string key)
        {
            True(Options.TryGetOption(mod, sectionName, key, out var descriptor), $"descriptor {key} is registered");
            return descriptor;
        }

        var mode = section.BindChoice("Mode", "auto", new[]
        {
            new OptionChoice("auto", "Automatic"),
            new OptionChoice("manual", "Manual"),
            new OptionChoice("legacy")
        }, "Mode choice.");
        var modeDescriptor = Current("Mode");
        Equal(OptionValueKind.Enum, modeDescriptor.Kind, "choice option uses the dropdown kind");
        Equal(3, modeDescriptor.Choices!.Length, "choice option keeps raw values for the shared dropdown");
        Equal("auto", modeDescriptor.Choices![0], "first raw choice value");
        Equal("Manual", modeDescriptor.ChoiceOptions![1].DisplayName, "choice display name is stored");
        Equal("legacy", OptionRuntime.ResolveChoiceLabel(modeDescriptor, "legacy"), "choice without display name falls back to its raw value");
        Equal("Automatic", OptionRuntime.ResolveChoiceLabel(modeDescriptor, "AUTO"), "choice label lookup is case-insensitive");
        Equal("unknown", OptionRuntime.ResolveChoiceLabel(modeDescriptor, "unknown"), "unknown choice value falls back to the raw text");
        Equal(1, OptionRuntime.FindChoiceIndex(modeDescriptor, "manual"), "choice index resolves by raw value");
        Equal(-1, OptionRuntime.FindChoiceIndex(modeDescriptor, "missing"), "unknown choice has no index");
        Equal(3, OptionRuntime.ResolveChoiceLabels(modeDescriptor).Length, "choice labels align with raw values");
        Equal("auto", mode.Value, "choice default value");
        mode.Value = "manual";
        Equal("manual", mode.Value, "choice value writes through");
        Equal(3, mode.Choices!.Length, "entry exposes the same choice metadata as the descriptor");
        Equal("Automatic", mode.Choices![0].DisplayName, "entry choice display name");

        var percent = section.BindPercent("Rate", 0.25f, "Rate percent.");
        var rateDescriptor = Current("Rate");
        Equal(OptionValueKind.FloatRange, rateDescriptor.Kind, "percent option uses the range slider kind");
        Equal(0f, rateDescriptor.Minimum ?? -1f, "percent minimum");
        Equal(1f, rateDescriptor.Maximum ?? -1f, "percent maximum");
        Equal(0.05f, rateDescriptor.Step ?? 0f, "percent default step is five percent");
        Equal("P0", rateDescriptor.Format, "percent format metadata");
        Equal(0.25f.ToString("P0", System.Globalization.CultureInfo.InvariantCulture), OptionRuntime.FormatNumber(rateDescriptor, 0.25f, "0.###"), "percent label formatting");
        Equal("0.###", OptionRuntime.ResolveFormat(modeDescriptor, "0.###"), "missing format falls back to the caller format");
        Equal(0.25f, percent.Value, "percent default value");
        percent.Value = 1.5f;
        Equal(1f, percent.Value, "percent value clamps above one");
        percent.Value = -2f;
        Equal(0f, percent.Value, "percent value clamps below zero");
        var customPercent = section.BindPercent("CustomRate", 0.5f, "Custom percent.", 0.1f);
        Equal(0.1f, Current("CustomRate").Step ?? 0f, "percent step override is stored");
        Equal(0.5f.ToString("P0", System.Globalization.CultureInfo.InvariantCulture), OptionRuntime.FormatNumber(Current("CustomRate"), customPercent.Value, "0.###"), "custom percent label");

        bool multiplayerActive = false;
        mode.DisplayName = "Mode Label";
        mode.Tooltip = "Choose the operating mode.";
        mode.Format = "0.###";
        mode.EnabledWhen = () => !multiplayerActive;
        mode.VisibleWhen = () => true;
        mode.ReadOnlyWhen = () => false;
        var configured = Current("Mode");
        Equal("Mode Label", configured.DisplayName, "entry DisplayName writes the shared descriptor");
        Equal("Choose the operating mode.", configured.Tooltip, "entry Tooltip writes the shared descriptor");
        Equal("Choose the operating mode.", OptionRuntime.ResolveTooltip(configured), "shared tooltip resolution");
        Equal("0.###", configured.Format, "entry Format writes the shared descriptor");
        Equal("Mode Label", mode.DisplayName, "entry DisplayName reads the shared descriptor");
        Equal("Choose the operating mode.", mode.Tooltip, "entry Tooltip reads the shared descriptor");
        Equal("0.###", mode.Format, "entry Format reads the shared descriptor");
        True(ReferenceEquals(mode.EnabledWhen, configured.EnabledWhen), "entry exposes the stored EnabledWhen predicate");

        True(OptionRuntime.IsEnabled(configured), "option stays enabled outside multiplayer");
        True(OptionRuntime.IsVisible(configured), "option stays visible by default");
        False(OptionRuntime.IsReadOnly(configured), "option stays editable by default");
        True(OptionRuntime.IsEditable(configured), "option is editable when conditions allow");
        multiplayerActive = true;
        False(OptionRuntime.IsEnabled(configured), "multiplayer disables the option through EnabledWhen");
        False(OptionRuntime.IsEditable(configured), "disabled option blocks editing");
        multiplayerActive = false;
        True(OptionRuntime.IsEditable(configured), "leaving multiplayer re-enables the option");

        mode.VisibleWhen = () => false;
        False(OptionRuntime.IsVisible(Current("Mode")), "VisibleWhen false hides the option");
        mode.VisibleWhen = () => true;
        True(OptionRuntime.IsVisible(Current("Mode")), "VisibleWhen true shows the option");
        mode.ReadOnlyWhen = () => true;
        True(OptionRuntime.IsReadOnly(Current("Mode")), "ReadOnlyWhen true marks the option read-only");
        False(OptionRuntime.IsEditable(Current("Mode")), "read-only option blocks editing while staying enabled");
        True(OptionRuntime.IsEnabled(Current("Mode")), "read-only option remains enabled for display");
        mode.ReadOnlyWhen = () => false;
        True(OptionRuntime.IsEditable(Current("Mode")), "clearing ReadOnlyWhen restores editing");

        mode.EnabledWhen = () => throw new InvalidOperationException("enabled predicate failure");
        True(OptionRuntime.IsEnabled(Current("Mode")), "throwing EnabledWhen falls back to enabled");
        mode.VisibleWhen = () => throw new InvalidOperationException("visible predicate failure");
        True(OptionRuntime.IsVisible(Current("Mode")), "throwing VisibleWhen falls back to visible");
        mode.ReadOnlyWhen = () => throw new InvalidOperationException("readonly predicate failure");
        False(OptionRuntime.IsReadOnly(Current("Mode")), "throwing ReadOnlyWhen falls back to editable");

        Options.Bool("meta", "UiMeta", true, "Bool option with metadata.", new OptionUi("metadata", "Ui Label")
        {
            Tooltip = "Ui tooltip",
            Format = "P0",
            Choices = new[] { new OptionChoice("a", "A") },
            EnabledWhen = () => false,
            VisibleWhen = () => false,
            ReadOnlyWhen = () => true
        });
        True(Options.TryGetOption(string.Empty, "meta", "UiMeta", out var uiDescriptor), "OptionUi metadata registers a descriptor");
        Equal("Ui Label", uiDescriptor.DisplayName, "OptionUi display name reaches the descriptor");
        Equal("Ui tooltip", OptionRuntime.ResolveTooltip(uiDescriptor), "OptionUi tooltip reaches the descriptor");
        Equal("P0", uiDescriptor.Format, "OptionUi format reaches the descriptor");
        Equal("A", OptionRuntime.ResolveChoiceLabel(uiDescriptor, "a"), "OptionUi choice display name reaches the descriptor");
        False(OptionRuntime.IsEnabled(uiDescriptor), "OptionUi EnabledWhen reaches the shared evaluation");
        False(OptionRuntime.IsVisible(uiDescriptor), "OptionUi VisibleWhen reaches the shared evaluation");
        True(OptionRuntime.IsReadOnly(uiDescriptor), "OptionUi ReadOnlyWhen reaches the shared evaluation");

        mode.EnabledWhen = () => !multiplayerActive;
        mode.VisibleWhen = () => true;
        mode.ReadOnlyWhen = () => false;
        var hot = Current("Mode");
        long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            OptionRuntime.IsEditable(hot);
            OptionRuntime.IsVisible(hot);
            OptionRuntime.ResolveChoiceLabel(hot, "auto");
            OptionRuntime.FindChoiceIndex(hot, "auto");
            Options.TryGetOption(mod, sectionName, "Mode", out _);
        }

        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - allocatedBefore, "shared metadata evaluation allocates nothing on the steady path");
    }
}
