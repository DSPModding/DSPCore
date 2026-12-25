using System;
using System.Collections.Generic;

namespace DSPCore;

internal static class LocalizationLanguages
{
    internal static readonly string[] OfficialCodes =
    {
        "zh-CN",
        "en-US",
        "fr-FR",
        "de-DE",
        "ja-JA",
        "ko-KO",
        "es-ES",
        "ru-RU"
    };

    private static readonly Dictionary<string, int> LanguageIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["enUS"] = Localization.LCID_ENUS,
        ["zhCN"] = Localization.LCID_ZHCN,
        ["frFR"] = Localization.LCID_FRFR,
        ["deDE"] = Localization.LCID_DEDE,
        ["esES"] = Localization.LCID_ESES,
        ["jaJA"] = Localization.LCID_JAJA,
        ["koKO"] = Localization.LCID_KOKO,
        ["jaJP"] = Localization.LCID_JAJA,
        ["koKR"] = Localization.LCID_KOKO,
        ["ruRU"] = Localization.LCID_RURU,
        ["zh"] = Localization.LCID_ZHCN,
        ["en"] = Localization.LCID_ENUS,
        ["fr"] = Localization.LCID_FRFR,
        ["de"] = Localization.LCID_DEDE,
        ["es"] = Localization.LCID_ESES,
        ["ja"] = Localization.LCID_JAJA,
        ["ko"] = Localization.LCID_KOKO,
        ["ru"] = Localization.LCID_RURU
    };

    private static readonly Dictionary<int, string> CanonicalById = new()
    {
        [Localization.LCID_ZHCN] = "zh-CN",
        [Localization.LCID_ENUS] = "en-US",
        [Localization.LCID_FRFR] = "fr-FR",
        [Localization.LCID_DEDE] = "de-DE",
        [Localization.LCID_ESES] = "es-ES",
        [Localization.LCID_JAJA] = "ja-JA",
        [Localization.LCID_KOKO] = "ko-KO",
        [Localization.LCID_RURU] = "ru-RU"
    };

    static LocalizationLanguages()
    {
        foreach (var code in new List<string>(LanguageIds.Keys))
        {
            if (code.Length != 4) continue;
            LanguageIds.Add(code.Insert(2, "-"), LanguageIds[code]);
            LanguageIds.Add(code.Insert(2, "_"), LanguageIds[code]);
        }
    }

    public static int ResolveId(string? language)
    {
        if (string.IsNullOrWhiteSpace(language))
        {
            return 0;
        }

        if (LanguageIds.TryGetValue(language!.Trim(), out var id)) return id;
        return int.TryParse(language, out id) ? id : 0;
    }

    public static bool TryGetCanonicalCode(string? language, out string canonicalCode)
    {
        var id = ResolveId(language);
        if (id > 0 && CanonicalById.TryGetValue(id, out var code))
        {
            canonicalCode = code;
            return true;
        }

        canonicalCode = string.Empty;
        return false;
    }

    public static bool TryGetCanonicalCode(int lcid, out string canonicalCode)
    {
        if (CanonicalById.TryGetValue(lcid, out var code))
        {
            canonicalCode = code;
            return true;
        }

        canonicalCode = string.Empty;
        return false;
    }

    public static string Normalize(string? language)
    {
        int id = ResolveId(language);
        return id > 0 ? id.ToString() : (language ?? string.Empty).Trim();
    }
}
