using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void OptionMetadataTests()
    {
        OptionRuntime.BindForTests();
        const string modGuid = "mod.metadata";
        const string sectionName = "general";
        var mod = new ModContext(modGuid, ModKind.Standard, "", typeof(Program).Assembly, null);
        var page = mod.OptionsPage("Metadata Settings", pageId: "metadata");
        var section = page.Section(sectionName);

        OptionDescriptor Current(string key)
        {
            True(Options.TryGetOption(modGuid, sectionName, key, out var descriptor), $"descriptor {key} is registered");
            return descriptor;
        }

        section.BindBool("Before", true);
        page.ShowInSettings();
        section.BindBool("Direct", true, "Existing section");
        var nested = page.Section(sectionName).BindInt("Nested", 2, "New section");
        True(ReferenceEquals(page, page.ShowInSettings()), "repeated page opt-in returns the same page");
        True(Current("Direct").ShowInSettings && Current("Nested").ShowInSettings, "page opt-in reaches subsequent binds through existing and new sections");
        False(Current("Before").ShowInSettings, "page defaults leave earlier bindings unchanged");
        var (sectionId, keyId, _, _, pageId, kind, _, _, _, _, _) = Current("Direct");
        True(sectionId == sectionName && keyId == "Direct" && pageId == "metadata" && kind == Current("Direct").Kind,
            "option descriptors retain positional deconstruction");
        nested.HideFromSettings();
        False(Current("Nested").ShowInSettings, "entry can opt out of a visible page");
        True(Current("Direct").ShowInSettings, "other page entries stay visible");

        section = mod.OptionsSection(sectionName);
        var mode = section.BindChoice("Mode", "auto", new OptionChoice[]
        {
            new OptionChoice("auto", "Automatic"),
            new OptionChoice("manual", "Manual"),
            new OptionChoice("legacy")
        }, "Mode choice.");
        var modeDescriptor = Current("Mode");
        Equal(OptionValueKind.Enum, modeDescriptor.Kind, "choice option uses the dropdown kind");
        Equal(3, modeDescriptor.Choices!.Length, "choice option keeps choices for the shared dropdown");
        Equal("auto", modeDescriptor.Choices![0].Value, "first raw choice value");
        Equal("Manual", modeDescriptor.Choices![1].DisplayName, "choice display name is stored");
        Equal("legacy", OptionRuntime.ResolveChoiceLabel(modeDescriptor, "legacy"), "choice without display name falls back to its raw value");
        Equal("Automatic", OptionRuntime.ResolveChoiceLabel(modeDescriptor, "AUTO"), "choice label lookup is case-insensitive");
        Equal("unknown", OptionRuntime.ResolveChoiceLabel(modeDescriptor, "unknown"), "unknown choice value falls back to the raw text");
        Equal(1, OptionRuntime.FindChoiceIndex(modeDescriptor, "manual"), "choice index resolves by raw value");
        Equal(-1, OptionRuntime.FindChoiceIndex(modeDescriptor, "missing"), "unknown choice has no index");
        Equal(3, OptionRuntime.ResolveChoiceLabels(modeDescriptor).Length, "choice labels align with raw values");
        Equal("auto", mode.Value, "choice default value");
        mode.Value = OptionRuntime.ResolveChoiceValue(modeDescriptor, 1);
        var savedMode = mod.OptionsScope().ExportValues();
        Equal("manual", mode.Value, "choice value writes through");
        var updatedChoices = mode.Choices(new OptionChoice("manual", "Hands on"), new OptionChoice("auto"), new OptionChoice("legacy"));
        Equal("manual", mode.Value, "metadata refresh cannot change selection");
        mode.Reset();
        Equal(1, OptionRuntime.FindChoiceIndex(Current("Mode"), mode.Value), "reset follows default id to its new position");
        mod.OptionsScope().ImportValues(savedMode);
        Equal("manual", mode.Value, "reordering dropdown choices preserves stored raw value");
        Equal(0, OptionRuntime.FindChoiceIndex(Current("Mode"), mode.Value), "reopened dropdown selects the moved item");
        Equal("Hands on", OptionRuntime.ResolveChoiceLabel(Current("Mode"), mode.Value), "selected label reflects new metadata");
        True(ReferenceEquals(mode, updatedChoices), "fluent Choices returns the same handle");
        Equal(3, Current("Mode").Choices!.Length, "fluent Choices replaces choice metadata");
        True(Current("Mode").Choices![1].DisplayName == null, "legacy string choice has no display name");
        True(ReferenceEquals(mode, mode.Choices(new OptionChoice("auto", "Automatic"), new OptionChoice("manual", "Manual"), new OptionChoice("legacy"))), "fluent Choices keeps explicit metadata");
        Equal("Manual", Current("Mode").Choices![1].DisplayName, "explicit choice display name survives fluent update");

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

        var orderedIntRange = section.BindIntRange("OrderedIntRange", 2, (0, 4), "Ordered int range.", 1).Tooltip("Range tip");
        Equal(2, orderedIntRange.Value, "int range option value");
        Equal(1f, Current("OrderedIntRange").Step ?? 0f, "range keeps step after chaining");
        Equal("Range tip", Current("OrderedIntRange").Tooltip, "range tooltip comes from the handle");
        var orderedFloatRange = section.BindFloatRange("OrderedFloatRange", 0.5f, (0f, 1f), "Ordered float range.", 0.1f).Tooltip("Float tip");
        Equal(0.5f, orderedFloatRange.Value, "float range option value");
        Equal(0.1f, Current("OrderedFloatRange").Step ?? 0f, "float range step order");
        Equal("Float tip", Current("OrderedFloatRange").Tooltip, "float range tooltip");
        var orderedDoubleRange = section.BindDoubleRange("OrderedDoubleRange", 0.5d, (0d, 1d), "Ordered double range.", 0.1d).Tooltip("Double tip");
        Equal(0.5d, orderedDoubleRange.Value, "double range option value");
        orderedIntRange.Value = int.MaxValue;
        orderedFloatRange.Value = -1f;
        orderedDoubleRange.Value = 2d;
        Equal((4, 0f, 1d), (orderedIntRange.Value, orderedFloatRange.Value, orderedDoubleRange.Value), "typed edits clamp to the displayed bounds");
        orderedIntRange.Reset();
        Equal((2, 0f, 1d), (orderedIntRange.Value, orderedFloatRange.Value, orderedDoubleRange.Value), "one reset leaves neighboring sliders unchanged");
        Equal(0.1f, Current("OrderedDoubleRange").Step ?? 0f, "double range step order");
        Equal("Double tip", Current("OrderedDoubleRange").Tooltip, "double range tooltip");
        var pageRange = page.Section(sectionName).BindIntRange("PageRange", 1, (0, 3), "Page int range.", 1).Tooltip("Page tip");
        Equal(1, pageRange.Value, "page section range option value");
        Equal("metadata", Current("PageRange").PageId, "range inherits its page identity");
        Equal(1f, Current("PageRange").Step ?? 0f, "page section range step order");
        Equal("Page tip", Current("PageRange").Tooltip, "page section range tooltip");

        bool multiplayerActive = false;
        Func<bool> enabledPredicate = () => !multiplayerActive;
        var fluentMode = mode.DisplayName("Mode Label")
            .Tooltip("Choose the operating mode.")
            .Format("0.###")
            .EnabledWhen(enabledPredicate)
            .VisibleWhen(() => true)
            .ReadOnlyWhen(() => false);
        True(ReferenceEquals(mode, fluentMode), "fluent metadata methods return the same handle");
        var configured = Current("Mode");
        Equal("Mode Label", configured.DisplayName, "entry DisplayName writes the shared descriptor");
        Equal("Choose the operating mode.", configured.Tooltip, "entry Tooltip writes the shared descriptor");
        Equal("Choose the operating mode.", OptionRuntime.ResolveTooltip(configured), "shared tooltip resolution");
        Equal("0.###", configured.Format, "entry Format writes the shared descriptor");
        True(ReferenceEquals(enabledPredicate, configured.EnabledWhen), "entry EnabledWhen stores the predicate");

        True(OptionRuntime.IsEnabled(configured), "option stays enabled outside multiplayer");
        True(OptionRuntime.IsVisible(configured), "option stays visible by default");
        False(OptionRuntime.IsReadOnly(configured), "option stays editable by default");
        True(OptionRuntime.IsEditable(configured), "option is editable when conditions allow");
        multiplayerActive = true;
        False(OptionRuntime.IsEnabled(configured), "multiplayer disables the option through EnabledWhen");
        False(OptionRuntime.IsEditable(configured), "disabled option blocks editing");
        multiplayerActive = false;
        True(OptionRuntime.IsEditable(configured), "leaving multiplayer re-enables the option");

        mode.VisibleWhen(() => false);
        False(OptionRuntime.IsVisible(Current("Mode")), "VisibleWhen false hides the option");
        mode.VisibleWhen(() => true);
        True(OptionRuntime.IsVisible(Current("Mode")), "VisibleWhen true shows the option");
        mode.ReadOnlyWhen(() => true);
        True(OptionRuntime.IsReadOnly(Current("Mode")), "ReadOnlyWhen true marks the option read-only");
        False(OptionRuntime.IsEditable(Current("Mode")), "read-only option blocks editing while staying enabled");
        True(OptionRuntime.IsEnabled(Current("Mode")), "read-only option remains enabled for display");
        mode.ReadOnlyWhen(() => false);
        True(OptionRuntime.IsEditable(Current("Mode")), "clearing ReadOnlyWhen restores editing");

        mode.EnabledWhen(() => throw new InvalidOperationException("enabled predicate failure"));
        True(OptionRuntime.IsEnabled(Current("Mode")), "throwing EnabledWhen falls back to enabled");
        mode.VisibleWhen(() => throw new InvalidOperationException("visible predicate failure"));
        True(OptionRuntime.IsVisible(Current("Mode")), "throwing VisibleWhen falls back to visible");
        mode.ReadOnlyWhen(() => throw new InvalidOperationException("readonly predicate failure"));
        False(OptionRuntime.IsReadOnly(Current("Mode")), "throwing ReadOnlyWhen falls back to editable");

        mode.Order(42).CanReset(true);
        mode.DisplayName("Mode Shown").Order(7).CanReset(false).ShowInSettings();
        var shown = Current("Mode");
        True(shown.ShowInSettings, "fluent ShowInSettings opts the option into the vanilla settings page");
        Equal("Mode Shown", shown.DisplayName, "ShowInSettings preserves the updated display name");
        Equal(7, shown.Order, "ShowInSettings preserves the updated order");
        False(shown.CanReset, "ShowInSettings preserves the updated reset metadata");
        mode.HideFromSettings();
        False(Current("Mode").ShowInSettings, "fluent HideFromSettings opts the option out");

        section.ShowInSettings();
        var uiEntry = section.BindBool("UiMeta", true, "Bool option with metadata.")
            .DisplayName("Ui Label")
            .Tooltip("Ui tooltip")
            .Format("P0")
            .Choices(new OptionChoice("a", "A"))
            .EnabledWhen(() => false)
            .VisibleWhen(() => false)
            .ReadOnlyWhen(() => true);
        True(ReferenceEquals(section, section.ShowInSettings()), "repeated section opt-in returns the same section");
        False(Current("Mode").ShowInSettings, "section opt-in preserves an existing hidden option");
        section.Page.Section(sectionName).BindBool("Sibling", true);
        False(Current("Sibling").ShowInSettings, "section opt-in stays local to its context");
        True(uiEntry.Value, "section ShowInSettings registers the option without changing its value");
        var uiDescriptor = Current("UiMeta");
        True(uiDescriptor.ShowInSettings, "section ShowInSettings opts options into the vanilla settings page");
        Equal("Ui Label", uiDescriptor.DisplayName, "OptionEntry display name reaches the descriptor");
        Equal("Ui tooltip", OptionRuntime.ResolveTooltip(uiDescriptor), "OptionEntry tooltip reaches the descriptor");
        Equal("P0", uiDescriptor.Format, "OptionEntry format reaches the descriptor");
        Equal("A", OptionRuntime.ResolveChoiceLabel(uiDescriptor, "a"), "OptionEntry choice display name reaches the descriptor");
        False(OptionRuntime.IsEnabled(uiDescriptor), "OptionEntry EnabledWhen reaches the shared evaluation");
        False(OptionRuntime.IsVisible(uiDescriptor), "OptionEntry VisibleWhen reaches the shared evaluation");
        True(OptionRuntime.IsReadOnly(uiDescriptor), "OptionEntry ReadOnlyWhen reaches the shared evaluation");
        section.Page.Section(sectionName).BindString("UiOptIn", "value", "Opt-in option.").ShowInSettings();
        True(Current("UiOptIn").ShowInSettings, "OptionEntry.ShowInSettings opts an option into the vanilla settings page");

        mode.EnabledWhen(() => !multiplayerActive);
        mode.VisibleWhen(() => true);
        mode.ReadOnlyWhen(() => false);
        var hot = Current("Mode");
        long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            OptionRuntime.IsEditable(hot);
            OptionRuntime.IsVisible(hot);
            OptionRuntime.ResolveChoiceLabel(hot, "auto");
            OptionRuntime.FindChoiceIndex(hot, "auto");
            Options.TryGetOption(modGuid, sectionName, "Mode", out _);
        }

        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - allocatedBefore, "shared metadata evaluation allocates nothing on the steady path");
    }
}
