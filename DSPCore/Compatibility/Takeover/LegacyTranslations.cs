using System;
using System.Collections;
using System.Reflection;

namespace DSPCore;

internal static class LegacyTranslations
{
    private const string Guid = LegacyPluginGuids.CommonApi;
    private static FieldInfo? languages;
    private static FieldInfo? translations;
    private static FieldInfo? edits;

    internal static void Attach(Type module, Type data)
    {
        const BindingFlags flags = BindingFlags.DeclaredOnly | BindingFlags.NonPublic | BindingFlags.Public;
        languages = module.GetField("extraDataEntires", flags | BindingFlags.Static);
        translations = data.GetField("_modStrings", flags | BindingFlags.Instance);
        edits = data.GetField("_stringsToEdit", flags | BindingFlags.Instance);
        if (languages == null || translations == null || edits == null ||
            !typeof(IDictionary).IsAssignableFrom(languages.FieldType) ||
            !typeof(IDictionary).IsAssignableFrom(translations.FieldType) ||
            !typeof(IDictionary).IsAssignableFrom(edits.FieldType))
            throw new MissingFieldException("CommonAPI localization dictionaries");
    }

    internal static void Detach() => languages = translations = edits = null;

    internal static bool RegisterEnglish(string __0, string __1) => Register(__0, __1, null, null);

    internal static bool Register(string __0, string __1, string? __2, string? __3)
    {
        var key = __0;
        try
        {
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(__1))
                return Fallback("missing key or English translation");
            if (languages?.GetValue(null) is not IDictionary existing) return Fallback("unavailable CommonAPI language registry");
            foreach (var data in existing.Values)
                if ((translations!.GetValue(data) as IDictionary)?.Contains(key) == true ||
                    (edits!.GetValue(data) as IDictionary)?.Contains(key) == true)
                    return Fallback("existing CommonAPI translation");
            if (DspCore.Resources.TryTranslate(key, out var english, "en-US"))
            {
                if (english == __1 && Matches(key, "zh-CN", __2) && Matches(key, "fr-FR", __3))
                {
                    TakeoverRegistry.Default.Routed(Guid, "RegisterTranslation -> existing identical resources", "translations");
                    return false;
                }
                return Fallback("existing DSPCore translation");
            }
            if (LocalizationRuntime.HasNativeKey(key)) return Fallback("existing native key");
            if (DspCore.Resources.TryTranslate(key, out _, "zh-CN") || DspCore.Resources.TryTranslate(key, out _, "fr-FR"))
                return Fallback("existing DSPCore translation");

            DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, "en-US", __1, Guid));
            if (!string.IsNullOrWhiteSpace(__2)) DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, "zh-CN", __2!, Guid));
            if (!string.IsNullOrWhiteSpace(__3)) DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, "fr-FR", __3!, Guid));
            if (!Matches(key, "en-US", __1) || !Matches(key, "zh-CN", __2) || !Matches(key, "fr-FR", __3))
                return Fallback("registered translation unavailable");
            TakeoverRegistry.Default.Routed(Guid, "RegisterTranslation -> Resources", "translations");
            return false;
        }
        catch (Exception ex) { return Fallback(ex.Message); }
    }

    private static bool Matches(string key, string language, string? value) =>
        string.IsNullOrWhiteSpace(value) || (DspCore.Resources.TryTranslate(key, out var current, language) && current == value);

    private static bool Fallback(string reason)
    {
        TakeoverRegistry.Default.Fallback(Guid, "RegisterTranslation: " + reason, "translations");
        return true;
    }
}
