using System.Collections.Generic;

namespace DSPCore;

internal static class LocalizationLanguages
{
    private static readonly Dictionary<string, int> LanguageIds = new(System.StringComparer.OrdinalIgnoreCase)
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

    public static int ResolveId(string language)
    {
        if (int.TryParse(language, out var id))
        {
            return id;
        }

        var code = language?.Trim() ?? string.Empty;
        if (code.Length == 5 && code[2] is '-' or '_') code = code.Remove(2, 1);
        return LanguageIds.TryGetValue(code, out id) ? id : 0;
    }

    public static string Normalize(string language)
    {
        int id = ResolveId(language);
        return id > 0 ? id.ToString() : (language ?? string.Empty).Trim();
    }
}
