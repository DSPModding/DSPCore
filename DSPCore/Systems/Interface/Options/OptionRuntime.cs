using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;

namespace DSPCore;

internal static partial class OptionRuntime
{
    private static readonly Dictionary<(string Owner, string Section, string Key), ConfigEntryBase> Entries = new();
    private static readonly Dictionary<ConfigEntryBase, List<(string Owner, string Section, string Key)>> EntryKeys = new();
    private static readonly HashSet<ConfigFile> SubscribedFiles = new();
    private static readonly Dictionary<(string Owner, string Section), ConfigFile> SectionConfigFiles = new();
    private static ConfigFile? defaultConfigFile;

    public static void Initialize(ConfigFile config)
    {
        defaultConfigFile = config;
        foreach (var descriptor in DspCore.Options.GetAll()) BindIfReady(descriptor);
    }

    internal static void RegisterSectionConfig(string owner, string section, ConfigFile config)
    {
        if (string.IsNullOrWhiteSpace(section) || config == null) return;
        SectionConfigFiles[(owner, section)] = config;
        foreach (var descriptor in DspCore.Options.GetAll())
            if (descriptor.Section == section && (owner.Length == 0 || descriptor.OwnerModGuid == owner)) BindIfReady(descriptor);
    }

    internal static void BindExisting(string owner, string section, string key, ConfigEntryBase entry)
    {
        if (entry == null) throw new ArgumentNullException(nameof(entry));
        var normalizedOwner = OptionRegistry.NormalizeOwner(owner);
        var optionKey = (normalizedOwner, section, key);
        AttachEntry(optionKey, entry);
    }

    public static void BindIfReady(OptionDescriptor descriptor)
    {
        string owner = descriptor.OwnerModGuid, section = descriptor.Section;
        var key = (owner, section, descriptor.Key);
        var dedicated = SectionConfigFiles.TryGetValue((owner, section), out var file);
        if (!dedicated && !SectionConfigFiles.TryGetValue((string.Empty, section), out file)) file = defaultConfigFile;
        if (Entries.TryGetValue(key, out var existing))
        {
            if (file == null || ReferenceEquals(existing.ConfigFile, file)) return;
            if (!dedicated && existing.ConfigFile != null) return;
        }
        if (file == null) return;

        // A dedicated mod file keeps its original section. Shared files separate mod sections on disk too.
        var fileSection = dedicated || owner.Length == 0 || owner == DSPCorePlugin.PluginGuid ? section : owner + "." + section;
        var definition = new ConfigDefinition(fileSection, descriptor.Key);
        ConfigEntryBase entry = file.ContainsKey(definition)
            ? file[definition]
            : BindTypedEntry(file, fileSection, descriptor);
        AttachEntry(key, entry);
    }

    private static ConfigEntryBase BindTypedEntry(ConfigFile file, string fileSection, OptionDescriptor descriptor)
    {
        return descriptor.Kind switch
        {
            OptionValueKind.Bool => file.Bind(
                fileSection,
                descriptor.Key,
                bool.TryParse(descriptor.DefaultValue, out var boolDefault) && boolDefault,
                descriptor.Description),
            OptionValueKind.Int or OptionValueKind.IntRange => file.Bind(
                fileSection,
                descriptor.Key,
                int.TryParse(descriptor.DefaultValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intDefault) ? intDefault : 0,
                descriptor.Description),
            OptionValueKind.Float or OptionValueKind.FloatRange => file.Bind(
                fileSection,
                descriptor.Key,
                float.TryParse(descriptor.DefaultValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var floatDefault) ? floatDefault : 0f,
                descriptor.Description),
            OptionValueKind.Double or OptionValueKind.DoubleRange => file.Bind(
                fileSection,
                descriptor.Key,
                double.TryParse(descriptor.DefaultValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var doubleDefault) ? doubleDefault : 0d,
                descriptor.Description),
            _ => file.Bind(fileSection, descriptor.Key, descriptor.DefaultValue, descriptor.Description)
        };
    }

    private static void AttachEntry((string Owner, string Section, string Key) optionKey, ConfigEntryBase entry)
    {
        if (Entries.TryGetValue(optionKey, out var previous) && !ReferenceEquals(previous, entry) &&
            EntryKeys.TryGetValue(previous, out var previousList))
        {
            previousList.Remove(optionKey);
            if (previousList.Count == 0) EntryKeys.Remove(previous);
        }

        Entries[optionKey] = entry;
        if (!EntryKeys.TryGetValue(entry, out var keys))
        {
            keys = new List<(string Owner, string Section, string Key)>(1);
            EntryKeys[entry] = keys;
        }
        if (!keys.Contains(optionKey)) keys.Add(optionKey);

        var file = entry.ConfigFile;
        if (file != null && SubscribedFiles.Add(file))
        {
            file.SettingChanged += OnFileSettingChanged;
        }
        DspCore.Options.NotifyChanged(optionKey.Owner, optionKey.Section, optionKey.Key, ReadSerializedValue(entry));
    }

    private static void OnFileSettingChanged(object? sender, SettingChangedEventArgs args)
    {
        var changed = args?.ChangedSetting;
        if (changed == null || !EntryKeys.TryGetValue(changed, out var keys) || keys.Count == 0) return;

        var serialized = ReadSerializedValue(changed);
        var snapshot = keys.ToArray();
        for (int i = 0; i < snapshot.Length; i++)
        {
            var key = snapshot[i];
            if (Entries.TryGetValue(key, out var current) && ReferenceEquals(current, changed))
            {
                DspCore.Options.NotifyChanged(key.Owner, key.Section, key.Key, serialized);
            }
        }
    }

    private static string ReadSerializedValue(ConfigEntryBase entry)
    {
        if (entry.BoxedValue is double d) return d.ToString("R", CultureInfo.InvariantCulture);
        if (entry.BoxedValue is float f) return f.ToString("R", CultureInfo.InvariantCulture);
        return entry.GetSerializedValue() ?? string.Empty;
    }

    internal static bool TryGetString(string owner, string section, string key, out string value)
    {
        if (Entries.TryGetValue((owner, section, key), out var entry))
        {
            value = ReadSerializedValue(entry);
            return true;
        }
        value = string.Empty;
        return false;
    }

    internal static bool SetString(string owner, string section, string key, string value)
    {
        if (!Entries.TryGetValue((owner, section, key), out var entry)) return false;
        try
        {
            entry.SetSerializedValue(value ?? string.Empty);
            return true;
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"DSPCore failed to write option {section}/{key} with value '{value}': {ex.Message}");
            return false;
        }
    }

    // Shared option metadata evaluation. Both the vanilla mod settings page and author custom controls read the
    // same descriptor metadata through these helpers so conditions, choice labels and formats stay identical.
    internal static bool EvaluatePredicate(Func<bool>? predicate, bool fallback, string section, string key, string name)
    {
        if (predicate == null) return fallback;
        try
        {
            return predicate();
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"DSPCore option {name} predicate failed for {section}/{key}: {ex.Message}");
            return fallback;
        }
    }

    internal static bool IsEnabled(OptionDescriptor option)
    {
        return option == null || EvaluatePredicate(option.EnabledWhen, true, option.Section, option.Key, nameof(OptionDescriptor.EnabledWhen));
    }

    internal static bool IsVisible(OptionDescriptor option)
    {
        return option == null || EvaluatePredicate(option.VisibleWhen, true, option.Section, option.Key, nameof(OptionDescriptor.VisibleWhen));
    }

    internal static bool IsReadOnly(OptionDescriptor option)
    {
        return option != null && EvaluatePredicate(option.ReadOnlyWhen, false, option.Section, option.Key, nameof(OptionDescriptor.ReadOnlyWhen));
    }

    internal static bool IsEditable(OptionDescriptor option)
    {
        return IsEnabled(option) && !IsReadOnly(option);
    }

    internal static string? ResolveTooltip(OptionDescriptor option)
    {
        return string.IsNullOrEmpty(option?.Tooltip) ? null : option!.Tooltip;
    }

    internal static string ResolveChoiceLabel(OptionDescriptor option, string value)
    {
        if (option?.ChoiceOptions == null) return value ?? string.Empty;
        var choices = option.ChoiceOptions;
        for (int i = 0; i < choices.Length; i++)
        {
            if (!string.Equals(choices[i].Value, value, StringComparison.OrdinalIgnoreCase)) continue;
            return string.IsNullOrEmpty(choices[i].DisplayName) ? choices[i].Value : choices[i].DisplayName!;
        }

        return value ?? string.Empty;
    }

    internal static string[] ResolveChoiceLabels(OptionDescriptor option)
    {
        if (option == null) return Array.Empty<string>();
        if (option.ChoiceOptions is { Length: > 0 } choiceOptions)
        {
            var labels = new string[choiceOptions.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = string.IsNullOrEmpty(choiceOptions[i].DisplayName) ? choiceOptions[i].Value : choiceOptions[i].DisplayName!;
            }

            return labels;
        }

        return option.Choices ?? Array.Empty<string>();
    }

    internal static int FindChoiceIndex(OptionDescriptor option, string value)
    {
        if (option?.ChoiceOptions is { Length: > 0 } choiceOptions)
        {
            for (int i = 0; i < choiceOptions.Length; i++)
            {
                if (string.Equals(choiceOptions[i].Value, value, StringComparison.OrdinalIgnoreCase)) return i;
            }

            return -1;
        }

        if (option?.Choices is not { Length: > 0 } choices) return -1;
        for (int i = 0; i < choices.Length; i++)
        {
            if (string.Equals(choices[i], value, StringComparison.OrdinalIgnoreCase)) return i;
        }

        return -1;
    }

    internal static string ResolveFormat(OptionDescriptor option, string fallbackFormat)
    {
        return string.IsNullOrEmpty(option?.Format) ? fallbackFormat : option!.Format!;
    }

    internal static string FormatNumber(OptionDescriptor option, float value, string fallbackFormat)
    {
        return value.ToString(ResolveFormat(option, fallbackFormat), CultureInfo.InvariantCulture);
    }

    internal static string FormatNumber(OptionDescriptor option, double value, string fallbackFormat)
    {
        return value.ToString(ResolveFormat(option, fallbackFormat), CultureInfo.InvariantCulture);
    }

    internal static string FormatRawValue(OptionDescriptor option, string rawValue)
    {
        if (string.IsNullOrEmpty(option?.Format)) return rawValue ?? string.Empty;
        if (float.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var single))
        {
            return single.ToString(option!.Format!, CultureInfo.InvariantCulture);
        }

        if (double.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var wide))
        {
            return wide.ToString(option!.Format!, CultureInfo.InvariantCulture);
        }

        return rawValue ?? string.Empty;
    }
}
