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
    private static readonly HashSet<string> dspCoreAddedKeys = new(StringComparer.Ordinal);
    private static readonly object Sync = new();

    internal const string FallbackOptionSection = "Localization";
    internal const string FallbackOptionKey = "FallbackOrder";
    internal const string FallbackOptionTitleKey = "dspcore.localization.fallback-order";
    internal const string FallbackOptionTipKey = "dspcore.localization.fallback-order.tip";

    public static void Initialize()
    {
        LoadLocaleOverrides();
        InitializeFallbackOption();
    }

    internal static void ResetForTests()
    {
        lock (Sync)
        {
            dspCoreAddedKeys.Clear();
            localeOverridesLoaded = false;
        }
    }

    internal static void ResetOwnedKeys()
    {
        lock (Sync)
        {
            dspCoreAddedKeys.Clear();
        }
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
            DspCore.Resources.NotifyLocalizationChanged();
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
        var entries = GetAllLocalizationEntries();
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

        var entries = GetAllLocalizationEntries();
        lock (Sync)
        {
            for (var i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.Key) || namesIndexer.ContainsKey(entry.Key)) continue;
                namesIndexer.Add(entry.Key, namesIndexer.Count);
                dspCoreAddedKeys.Add(entry.Key);
            }
        }
    }

    public static void ApplyLanguage(int index)
    {
        var strings = GetStringsArray();
        var names = GetNamesIndexer();
        var languages = Localization.Languages;
        if (languages == null || strings == null || names == null || (uint)index >= (uint)languages.Length
            || index >= strings.Length || strings[index] == null) return;

        // 所有已加载语言共用 namesIndexer。原版切回非空语言表时跳过 LoadLanguage，所以晚注册的译文必须刷新全部已加载表。
        // All loaded languages share namesIndexer; vanilla skips LoadLanguage for non-empty tables, so refresh every loaded table.
        AddKeys();
        var floats = GetFloatsArray();
        var entries = GetAllLocalizationEntries();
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

    internal static void SeedLanguage(string[] table, int index)
    {
        var names = GetNamesIndexer();
        var languages = Localization.Languages;
        if (table == null || names == null || languages == null || (uint)index >= (uint)languages.Length) return;
        FillSlots(table, names, languages[index].lcId, GetAllLocalizationEntries());
    }

    private static void FillSlots(string[] table, Dictionary<string, int> names, int language,
        IEnumerable<LocalizationEntry> entries)
    {
        var grouped = new Dictionary<string, Dictionary<int, string>>(StringComparer.Ordinal);
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var entry in DspCore.Resources.GetLocalizations())
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.Key) || string.IsNullOrWhiteSpace(entry.OwnerModGuid)) continue;
            owners[entry.Key] = entry.OwnerModGuid.Trim();
        }

        HashSet<string> ownedKeys;
        lock (Sync)
        {
            ownedKeys = new HashSet<string>(dspCoreAddedKeys, StringComparer.Ordinal);
        }

        foreach (var entry in entries)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.Key) || string.IsNullOrWhiteSpace(entry.Value)) continue;
            var lcid = LocalizationLanguages.ResolveId(entry.Language);
            if (lcid <= 0) continue;

            if (!grouped.TryGetValue(entry.Key, out var byLang))
            {
                byLang = new Dictionary<int, string>();
                grouped[entry.Key] = byLang;
            }

            byLang[lcid] = entry.Value;
        }

        var fallbackOrder = LocalizationFallbackPolicy.GetActiveOrder();
        foreach (var pair in grouped)
        {
            if (!names.TryGetValue(pair.Key, out var slot) || (uint)slot >= (uint)table.Length) continue;
            var byLang = pair.Value;
            if (byLang.TryGetValue(language, out var direct) && !string.IsNullOrWhiteSpace(direct))
            {
                table[slot] = direct;
                continue;
            }

            // 原版键在没有本语言显式译文时保留原版文本，不能被单语覆写的回退值覆盖。
            // Vanilla keys without an explicit entry for this language keep their own translation.
            if (!ownedKeys.Contains(pair.Key)) continue;

            var ownerGuid = owners.TryGetValue(pair.Key, out var owner) ? owner : string.Empty;
            var modDefaultLcid = DspCore.Resources.ResolveModDefaultLanguageId(ownerGuid);
            table[slot] = LocalizationFallbackPolicy.ResolveForSlot(pair.Key, language, byLang, modDefaultLcid, fallbackOrder);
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
                if (string.IsNullOrWhiteSpace(value))
                {
                    DspCore.Logger?.LogWarning($"DSPCore locale override skipped empty translation on line {lineNumber} in {path}.");
                    continue;
                }
                DspCore.Resources.RegisterLocalizationOverride(new LocalizationEntry(key, language, value, LocaleOverrideOwner));
            }
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(LocaleOverrideOwner, ex);
            DspCore.Logger?.LogError($"DSPCore locale override load failed for {path}: {ex}");
        }
    }

    private static LocalizationEntry[] GetAllLocalizationEntries()
    {
        return DspCore.Resources.GetCombinedLocalizationEntries();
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
        LocalizationRuntime.ResetOwnedKeys();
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
