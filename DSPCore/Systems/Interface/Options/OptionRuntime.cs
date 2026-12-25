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

    internal static event Action<string, string, string>? PresentationChanged;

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
        if (Entries.TryGetValue(optionKey, out var current) && ReferenceEquals(current, entry)) return;
        AttachEntry(optionKey, entry);
    }

    public static void BindIfReady(OptionDescriptor descriptor)
    {
        // BindExisting owns its file even if the section later picks a different default file.
        if (descriptor.UsesExistingEntry) return;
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
        var description = ResolveConfigDescription(descriptor.Description);
        return descriptor.Kind switch
        {
            OptionValueKind.Bool => file.Bind(
                fileSection,
                descriptor.Key,
                bool.TryParse(descriptor.DefaultValue, out var boolDefault) && boolDefault,
                description),
            OptionValueKind.Int or OptionValueKind.IntRange => file.Bind(
                fileSection,
                descriptor.Key,
                int.TryParse(descriptor.DefaultValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intDefault) ? intDefault : 0,
                description),
            OptionValueKind.Float or OptionValueKind.FloatRange => file.Bind(
                fileSection,
                descriptor.Key,
                TryParseFiniteFloat(descriptor.DefaultValue, out var floatDefault) ? floatDefault : 0f,
                description),
            OptionValueKind.Double or OptionValueKind.DoubleRange => file.Bind(
                fileSection,
                descriptor.Key,
                TryParseFiniteDouble(descriptor.DefaultValue, out var doubleDefault) ? doubleDefault : 0d,
                description),
            _ => file.Bind(fileSection, descriptor.Key, descriptor.DefaultValue, description)
        };
    }

    private static void AttachEntry((string Owner, string Section, string Key) optionKey, ConfigEntryBase entry)
    {
        if (Entries.TryGetValue(optionKey, out var previous) && !ReferenceEquals(previous, entry) &&
            EntryKeys.TryGetValue(previous, out var previousList))
        {
            previousList.Remove(optionKey);
            if (previousList.Count == 0)
            {
                EntryKeys.Remove(previous);
                var previousFile = previous.ConfigFile;
                if (previousFile != null && !ReferenceEquals(previousFile, entry.ConfigFile))
                {
                    bool used = false;
                    foreach (var bound in EntryKeys.Keys)
                        if (ReferenceEquals(bound.ConfigFile, previousFile)) { used = true; break; }
                    if (!used && SubscribedFiles.Remove(previousFile)) previousFile.SettingChanged -= OnFileSettingChanged;
                }
            }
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
                if (IsValidSerializedValue(key.Owner, key.Section, key.Key, serialized))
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
            if (Options.TryGetOption(owner, section, key, out var option) && !IsValidValue(option.Kind, value))
                value = DspCore.Options.LastValidValue(option);
            return true;
        }
        value = string.Empty;
        return false;
    }

    internal static bool SetString(string owner, string section, string key, string value)
    {
        if (!Entries.TryGetValue((owner, section, key), out var entry)) return false;
        string serialized = value ?? string.Empty;
        if (!IsValidSerializedValue(owner, section, key, serialized))
        {
            DspCore.Logger?.LogWarning($"DSPCore rejected invalid option value for {section}/{key}: '{serialized}'.");
            return false;
        }
        try
        {
            entry.SetSerializedValue(serialized);
            return true;
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"DSPCore failed to write option {section}/{key} with value '{value}': {ex.Message}");
            return false;
        }
    }

    private static bool IsValidSerializedValue(string owner, string section, string key, string value)
    {
        if (!Options.TryGetOption(owner, section, key, out var descriptor)) return true;
        return IsValidValue(descriptor.Kind, value);
    }

    internal static bool IsValidValue(OptionValueKind kind, string value)
    {
        return kind switch
        {
            OptionValueKind.Bool => bool.TryParse(value, out _),
            OptionValueKind.Int or OptionValueKind.IntRange => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
            OptionValueKind.Float or OptionValueKind.FloatRange => TryParseFiniteFloat(value, out _),
            OptionValueKind.Double or OptionValueKind.DoubleRange => TryParseFiniteDouble(value, out _),
            _ => true
        };
    }

    private static bool TryParseFiniteFloat(string? value, out float parsed)
    {
        return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) && !float.IsNaN(parsed) && !float.IsInfinity(parsed);
    }

    private static bool TryParseFiniteDouble(string? value, out double parsed)
    {
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) && !double.IsNaN(parsed) && !double.IsInfinity(parsed);
    }

    internal static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    // Unity has a float thumb position. Do the interpolation, snapping and serialization in the option's domain.
    internal static double SnapRange(OptionDescriptor option, double value)
    {
        double min = option.Minimum!.Value, max = option.Maximum!.Value;
        if (value <= min) return min;
        if (value >= max) return max;
        double step = option.Step.GetValueOrDefault();
        if (step > 0d)
        {
            double snapped = min + Math.Round((value - min) / step) * step;
            if (IsFinite(snapped)) value = Math.Max(min, Math.Min(max, snapped));
        }
        return option.Kind == OptionValueKind.IntRange ? Math.Round(value) : value;
    }

    internal static double RangeValue(OptionDescriptor option, float position)
    {
        double min = option.Minimum!.Value, max = option.Maximum!.Value;
        if (!IsFinite(position)) return min;
        double span = max - min;
        double value = IsFinite(span) ? min + span * position : min * (1d - position) + max * position;
        return position <= 0f ? min : position >= 1f ? max : SnapRange(option, value);
    }

    internal static float RangePosition(OptionDescriptor option, double value)
    {
        double min = option.Minimum!.Value, max = option.Maximum!.Value;
        if (!IsFinite(value) || value <= min || max == min) return 0f;
        if (value >= max) return 1f;
        return (float)(IsFinite(max - min) ? (value - min) / (max - min) :
            (value / 2d - min / 2d) / (max / 2d - min / 2d));
    }

    [ThreadStatic] private static IReadOnlyDictionary<(string, string, string), string>? preview;

    internal static string? PreviewValue(string owner, string section, string key) =>
        preview != null && preview.TryGetValue((owner, section, key), out var raw) ? raw : null;

    internal static (bool Visible, bool Editable) PreviewState(OptionDescriptor option,
        IReadOnlyDictionary<(string, string, string), string> pending)
    {
        var previous = preview;
        preview = pending;
        try { return IsVisible(option) ? (true, IsEditable(option)) : (false, false); }
        finally { preview = previous; }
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
        var choices = option?.Choices;
        if (choices == null) return value ?? string.Empty;
        for (int i = 0; i < choices.Length; i++)
        {
            if (choices[i] == null || !string.Equals(choices[i].Value, value, StringComparison.OrdinalIgnoreCase)) continue;
            return string.IsNullOrEmpty(choices[i].DisplayName) ? choices[i].Value ?? string.Empty : choices[i].DisplayName!;
        }

        return value ?? string.Empty;
    }

    internal static bool HasChoices(OptionDescriptor? option)
    {
        return ResolveChoiceCount(option) != 0;
    }

    internal static int ResolveChoiceCount(OptionDescriptor? option)
    {
        return option?.Choices?.Length ?? 0;
    }

    internal static string ResolveChoiceValue(OptionDescriptor? option, int index)
    {
        var choices = option?.Choices;
        if (choices == null || (uint)index >= (uint)choices.Length) return string.Empty;
        return choices[index]?.Value ?? string.Empty;
    }

    internal static string[] ResolveChoiceLabels(OptionDescriptor option)
    {
        var choices = option?.Choices;
        if (choices == null || choices.Length == 0) return Array.Empty<string>();
        var labels = new string[choices.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            var choice = choices[i];
            labels[i] = choice == null || string.IsNullOrEmpty(choice.DisplayName) ? choice?.Value ?? string.Empty : choice.DisplayName!;
        }
        return labels;
    }

    internal static int FindChoiceIndex(OptionDescriptor option, string value)
    {
        var choices = option?.Choices;
        if (choices == null) return -1;
        for (int i = 0; i < choices.Length; i++)
        {
            if (choices[i] != null && string.Equals(choices[i].Value, value, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    private const string DefaultNumericFormat = "G";

    internal static bool IsValidNumericFormat(string? format)
    {
        if (string.IsNullOrEmpty(format) || format!.Length > 128) return false;
        if (format.Length > 3 && char.IsLetter(format[0]))
        {
            int i = 1;
            while (i < format.Length && format[i] >= '0' && format[i] <= '9') i++;
            if (i == format.Length) return false;
        }
        try
        {
            _ = 0d.ToString(format, CultureInfo.InvariantCulture);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    internal static string ResolveFormat(OptionDescriptor option, string fallbackFormat)
    {
        var requested = option?.Format;
        if (IsValidNumericFormat(requested)) return requested!;
        return IsValidNumericFormat(fallbackFormat) ? fallbackFormat : DefaultNumericFormat;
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
        if (!IsValidNumericFormat(option?.Format)) return rawValue ?? string.Empty;
        return double.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value.ToString(option!.Format, CultureInfo.InvariantCulture)
            : rawValue ?? string.Empty;
    }

    internal static string ResolveLabel(string key)
    {
        return LocalizationRuntime.TryGetVanillaLabel(key, out var label) ? label : ModResources.Translate(key, fallback: key);
    }

    internal static string ResolveConfigDescription(string? description)
    {
        if (string.IsNullOrEmpty(description)) return string.Empty;
        return ModResources.Translate(description!, fallback: description);
    }

    internal static void NotifyPresentationChanged(string owner, string section, string key)
    {
        var handlers = PresentationChanged;
        if (handlers == null) return;
        foreach (Action<string, string, string> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(owner, section, key);
            }
            catch (Exception ex)
            {
                DspCore.Logger?.LogWarning($"DSPCore option presentation listener failed for {section}/{key}: {ex.Message}");
            }
        }
    }

    internal static void ResetPresentationForTests()
    {
        PresentationChanged = null;
    }

    internal static int MeasureWrappedLineCount(string? text, float maxWidth, int fontSize)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f) return 0;
        float charWidth = Math.Max(1f, fontSize * 0.6f);
        int columns = Math.Max(1, (int)Math.Floor(maxWidth / charWidth));
        int lines = 0;
        var paragraphs = text!.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        for (int i = 0; i < paragraphs.Length; i++)
        {
            string paragraph = paragraphs[i];
            if (paragraph.Length == 0)
            {
                lines++;
                continue;
            }
            int lineChars = 0;
            int paragraphLines = 1;
            foreach (char ch in paragraph)
            {
                int charColumns = ch > 0x7f ? 2 : 1;
                if (lineChars > 0 && lineChars + charColumns > columns)
                {
                    paragraphLines++;
                    lineChars = 0;
                }
                lineChars += charColumns;
            }
            lines += paragraphLines;
        }
        return Math.Max(1, lines);
    }

    internal static float ResolveTooltipHeight(OptionDescriptor option, float labelWidth, int fontSize, float lineHeight)
    {
        var tooltip = ResolveTooltip(option);
        if (tooltip == null) return 0f;
        string translated = ResolveLabel(tooltip);
        int lines = MeasureWrappedLineCount(translated, labelWidth, fontSize);
        return lines * lineHeight;
    }
}
