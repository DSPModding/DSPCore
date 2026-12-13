using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using HarmonyLib;

namespace DSPCore;

internal static class LocalizationRuntime
{
    private const string LocaleOverrideOwner = "DSPCore.LocaleOverride";
    private const string LocaleDirectory = "DSPCore/Locales";
    private static readonly System.Reflection.FieldInfo? NamesIndexerField = AccessTools.Field(typeof(Localization), "namesIndexer");
    private static readonly System.Reflection.FieldInfo? StringsField = AccessTools.Field(typeof(Localization), "strings");
    private static readonly System.Reflection.FieldInfo? FloatsField = AccessTools.Field(typeof(Localization), "floats");
    private static readonly System.Reflection.FieldInfo? CurrentStringsField = AccessTools.Field(typeof(Localization), "currentStrings");
    private static readonly System.Reflection.FieldInfo? CurrentFloatsField = AccessTools.Field(typeof(Localization), "currentFloats");
    private static bool localeOverridesLoaded;

    public static void Initialize()
    {
        LoadLocaleOverrides();
    }

    public static void AddKeys()
    {
        var namesIndexer = GetNamesIndexer();
        if (namesIndexer == null)
        {
            return;
        }

        foreach (var entry in GetAllLocalizationEntries())
        {
            if (!namesIndexer.ContainsKey(entry.Key)) namesIndexer.Add(entry.Key, namesIndexer.Count);
        }
    }

    public static void ApplyLanguage(int index)
    {
        var strings = GetStringsArray();
        var names = GetNamesIndexer();
        var languages = Localization.Languages;
        if (languages == null || strings == null || names == null || (uint)index >= (uint)languages.Length
            || index >= strings.Length || strings[index] == null) return;

        // All loaded languages share namesIndexer. A late key must be safe even in the active language.
        AddKeys();
        var floats = GetFloatsArray();
        var entries = GetAllLocalizationEntries().ToArray();
        for (var i = 0; i < strings.Length && i < languages.Length; i++)
        {
            if (strings[i] == null || i != index && strings[i].Length >= names.Count) continue;
            ResizeLanguage(strings, i, names.Count, CurrentStringsField);
            if (floats != null && i < floats.Length && floats[i] != null)
            {
                ResizeLanguage(floats, i, names.Count, CurrentFloatsField);
            }

            // Match vanilla's key fallback. Player overrides follow author entries.
            foreach (var entry in entries)
            {
                var slot = names[entry.Key];
                if (LocalizationLanguages.ResolveId(entry.Language) == languages[i].lcId) strings[i][slot] = entry.Value;
                else strings[i][slot] ??= entry.Key;
            }
        }
    }

    private static void LoadLocaleOverrides()
    {
        if (localeOverridesLoaded)
        {
            return;
        }

        localeOverridesLoaded = true;
        var directory = GetLocaleDirectory();
        if (!Directory.Exists(directory))
        {
            return;
        }

        foreach (var path in Directory.GetFiles(directory, "locale-*.tsv", SearchOption.TopDirectoryOnly).OrderBy(item => item, StringComparer.OrdinalIgnoreCase))
        {
            LoadLocaleFile(path);
        }
    }

    private static void LoadLocaleFile(string path)
    {
        var fileName = Path.GetFileNameWithoutExtension(path);
        var language = fileName.StartsWith("locale-", StringComparison.OrdinalIgnoreCase)
            ? fileName.Substring("locale-".Length)
            : string.Empty;
        if (LocalizationLanguages.ResolveId(language) <= 0)
        {
            DspCore.Logger?.LogWarning($"DSPCore locale override file has unknown language and was skipped: {path}");
            return;
        }

        try
        {
            var lineNumber = 0;
            foreach (var line in File.ReadLines(path, Encoding.UTF8))
            {
                lineNumber++;
                if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                var separator = line.IndexOf('\t');
                if (separator <= 0)
                {
                    DspCore.Logger?.LogWarning($"DSPCore locale override skipped malformed line {lineNumber} in {path}.");
                    continue;
                }

                var key = line.Substring(0, separator).Trim();
                if (key.Length == 0)
                {
                    DspCore.Logger?.LogWarning($"DSPCore locale override skipped empty key on line {lineNumber} in {path}.");
                    continue;
                }

                var value = line.Substring(separator + 1).Replace("\\n", "\n");
                DspCore.Resources.RegisterLocalizationOverride(new LocalizationEntry(key, language, value, LocaleOverrideOwner));
            }
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(LocaleOverrideOwner, ex);
            DspCore.Logger?.LogError($"DSPCore locale override load failed for {path}: {ex}");
        }
    }

    private static IEnumerable<LocalizationEntry> GetAllLocalizationEntries()
    {
        return DspCore.Resources.GetLocalizations().Concat(DspCore.Resources.GetLocalizationOverrides());
    }

    private static string GetLocaleDirectory()
    {
        return Path.Combine(Paths.ConfigPath, LocaleDirectory);
    }

    private static void ResizeLanguage<T>(T[][] arrays, int index, int size, System.Reflection.FieldInfo? current)
    {
        var previous = arrays[index];
        if (previous.Length >= size) return;
        Array.Resize(ref arrays[index], size);
        if (ReferenceEquals(current?.GetValue(null), previous)) current!.SetValue(null, arrays[index]);
    }

    private static Dictionary<string, int>? GetNamesIndexer()
    {
        return NamesIndexerField?.GetValue(null) as Dictionary<string, int>;
    }

    private static string[][]? GetStringsArray()
    {
        return StringsField?.GetValue(null) as string[][];
    }

    private static float[][]? GetFloatsArray()
    {
        return FloatsField?.GetValue(null) as float[][];
    }
}

internal static class LocalizationRuntimePatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(Localization), "LoadSettings")]
    private static void LoadSettings()
    {
        LocalizationRuntime.AddKeys();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(Localization), nameof(Localization.LoadLanguage))]
    private static void LoadLanguage(int index)
    {
        LocalizationRuntime.ApplyLanguage(index);
    }
}
