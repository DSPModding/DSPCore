using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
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

    internal const string FallbackOptionSection = "Localization";
    internal const string FallbackOptionKey = "FallbackOrder";
    internal const string FallbackOptionTitleKey = "dspcore.localization.fallback-order";
    internal const string FallbackOptionTipKey = "dspcore.localization.fallback-order.tip";

    public static void Initialize()
    {
        LoadLocaleOverrides();
        InitializeFallbackOption();
    }

    private static void InitializeFallbackOption()
    {
        DspCore.Resources.RegisterModDefaultLanguage(DSPCorePlugin.PluginGuid, "zh-CN");
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(FallbackOptionTitleKey, "zh-CN", "翻译回退优先级", DSPCorePlugin.PluginGuid));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(FallbackOptionTitleKey, "en-US", "Translation Fallback Order", DSPCorePlugin.PluginGuid));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(FallbackOptionTipKey, "zh-CN", "当前游戏语言永远最优先；缺翻时按此顺序依次回退，遇到「原始 Key」时立即停止。", DSPCorePlugin.PluginGuid));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(FallbackOptionTipKey, "en-US", "Current game language is always first. Missing keys follow this order and stop immediately at Raw Key.", DSPCorePlugin.PluginGuid));

        var entry = Options.Page("dspcore.settings", DSPCorePlugin.PluginGuid, "DSPCore", -1000)
            .Section(FallbackOptionSection)
            .BindString(
                FallbackOptionKey,
                LocalizationFallbackPolicy.DefaultOrderString,
                FallbackOptionTipKey,
                new OptionUi(DisplayName: FallbackOptionTitleKey)
                {
                    Tooltip = FallbackOptionTipKey,
                    ShowInSettingsPage = true,
                    ApplyImmediately = true,
                    CanReset = true
                });

        LocalizationFallbackPolicy.SetActiveOrder(entry.Value);
        entry.Changed += value =>
        {
            LocalizationFallbackPolicy.SetActiveOrder(value);
            ReapplyAllLoadedLanguages();
        };
    }

    internal static void ReapplyAllLoadedLanguages()
    {
        var strings = GetStringsArray();
        var names = GetNamesIndexer();
        var languages = Localization.Languages;
        if (languages == null || strings == null || names == null) return;

        AddKeys();
        var floats = GetFloatsArray();
        var entries = GetAllLocalizationEntries().ToArray();
        for (var i = 0; i < strings.Length && i < languages.Length; i++)
        {
            if (strings[i] == null) continue;
            ResizeLanguage(strings, i, names.Count, CurrentStringsField);
            if (floats != null && i < floats.Length && floats[i] != null)
            {
                ResizeLanguage(floats, i, names.Count, CurrentFloatsField);
            }

            FillSlots(strings[i], names, languages[i].lcId, entries);
        }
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

            FillSlots(strings[i], names, languages[i].lcId, entries);
        }
    }

    internal static void SeedLanguage(string[] table, int index)
    {
        var names = GetNamesIndexer();
        if (names != null && (uint)index < (uint)Localization.Languages.Length)
            FillSlots(table, names, Localization.Languages[index].lcId, GetAllLocalizationEntries());
    }

    private static void FillSlots(string[] table, Dictionary<string, int> names, int language,
        IEnumerable<LocalizationEntry> entries)
    {
        var grouped = new Dictionary<string, Dictionary<int, string>>(StringComparer.Ordinal);
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var entry in entries)
        {
            var lcid = LocalizationLanguages.ResolveId(entry.Language);
            if (lcid <= 0) continue;

            if (!grouped.TryGetValue(entry.Key, out var byLang))
            {
                byLang = new Dictionary<int, string>();
                grouped[entry.Key] = byLang;
            }

            byLang[lcid] = entry.Value;
            if (!string.IsNullOrWhiteSpace(entry.OwnerModGuid) &&
                !string.Equals(entry.OwnerModGuid, LocaleOverrideOwner, StringComparison.Ordinal))
            {
                owners[entry.Key] = entry.OwnerModGuid;
            }
        }

        var fallbackOrder = LocalizationFallbackPolicy.GetActiveOrder();
        foreach (var pair in grouped)
        {
            if (!names.TryGetValue(pair.Key, out var slot) || (uint)slot >= (uint)table.Length) continue;
            var ownerGuid = owners.TryGetValue(pair.Key, out var owner) ? owner : string.Empty;
            var modDefaultLcid = DspCore.Resources.ResolveModDefaultLanguageId(ownerGuid);
            table[slot] = LocalizationFallbackPolicy.ResolveForSlot(pair.Key, language, pair.Value, modDefaultLcid, fallbackOrder);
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

    // 原版在返回前统计空槽。先填入已登记译文，后置补丁再处理晚注册和玩家覆盖。
    [HarmonyTranspiler]
    [HarmonyPatch(typeof(Localization), nameof(Localization.LoadLanguage))]
    internal static IEnumerable<CodeInstruction> SeedTranslations(IEnumerable<CodeInstruction> instructions)
    {
        bool seeded = false;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (seeded || instruction.opcode != OpCodes.Newarr || !Equals(instruction.operand, typeof(string))) continue;
            seeded = true;
            yield return new CodeInstruction(OpCodes.Dup);
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(LocalizationRuntime), nameof(LocalizationRuntime.SeedLanguage)));
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(Localization), nameof(Localization.LoadLanguage))]
    private static void LoadLanguage(int index)
    {
        LocalizationRuntime.ApplyLanguage(index);
    }
}
