using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 提供官方语言代码查询，并在内部翻译表加载与登记流程中共享语言规则。
/// Exposes official language code queries and shares language rules with internal translation-table loading and registration.
/// </summary>
public static partial class LocalizationTable
{
    internal static int Register(string key, IReadOnlyDictionary<string, string> translations, string ownerModGuid)
    {
        if (string.IsNullOrWhiteSpace(key) || translations == null)
        {
            return 0;
        }

        int registered = 0;
        foreach (KeyValuePair<string, string> pair in translations)
        {
            if (string.IsNullOrWhiteSpace(pair.Value) || LocalizationLanguages.ResolveId(pair.Key) <= 0)
            {
                continue;
            }

            DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, pair.Key, pair.Value, ownerModGuid));
            registered++;
        }

        return registered;
    }

    internal static int RegisterLanguage(string language, IReadOnlyDictionary<string, string> translations, string ownerModGuid)
    {
        if (translations == null || LocalizationLanguages.ResolveId(language) <= 0) return 0;

        int registered = 0;
        foreach (var pair in translations)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrWhiteSpace(pair.Value)) continue;
            DspCore.Resources.RegisterLocalization(new LocalizationEntry(pair.Key, language, pair.Value, ownerModGuid));
            registered++;
        }

        return registered;
    }

    internal static int RegisterAll<TTranslations>(
        IEnumerable<KeyValuePair<string, TTranslations>> table,
        string ownerModGuid) where TTranslations : IReadOnlyDictionary<string, string>
    {
        if (table == null)
        {
            return 0;
        }

        int registered = 0;
        foreach (var entry in table)
        {
            if (Register(entry.Key, entry.Value, ownerModGuid) > 0)
            {
                registered++;
            }
        }

        return registered;
    }
}
