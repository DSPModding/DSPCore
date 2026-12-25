using System;
using System.Collections.Generic;

namespace DSPCore;

internal static class LocalizationFallbackPolicy
{
    internal const string ModToken = "mod";
    internal const string KeyToken = "key";

    internal static readonly string[] DefaultOrder =
    {
        ModToken,
        "en-US",
        "zh-CN",
        "ja-JA",
        "ko-KO",
        "fr-FR",
        "de-DE",
        "es-ES",
        "ru-RU",
        KeyToken
    };

    internal static readonly string DefaultOrderString = string.Join(",", DefaultOrder);

    private static readonly object Sync = new();
    // Published orders are immutable. Only callers requesting their own array need a copy.
    private static volatile string[] activeOrder = (string[])DefaultOrder.Clone();

    internal static string[] GetActiveOrder()
    {
        lock (Sync)
        {
            return (string[])activeOrder.Clone();
        }
    }

    internal static string GetActiveOrderString()
    {
        lock (Sync)
        {
            return string.Join(",", activeOrder);
        }
    }

    internal static string[] SetActiveOrder(string? rawOrder)
    {
        var normalized = NormalizeOrder(rawOrder);
        lock (Sync)
        {
            activeOrder = normalized;
            return (string[])activeOrder.Clone();
        }
    }

    internal static void ResetForTests()
    {
        lock (Sync)
        {
            activeOrder = (string[])DefaultOrder.Clone();
        }
    }

    internal static string[] NormalizeOrder(string? rawOrder)
    {
        var result = new List<string>(DefaultOrder.Length);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(rawOrder))
        {
            var parts = rawOrder!.Split(new[] { ',', ';', '|', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < parts.Length; i++)
            {
                if (TryNormalizeToken(parts[i], out var token) && seen.Add(token))
                {
                    result.Add(token);
                }
            }
        }

        for (var i = 0; i < DefaultOrder.Length; i++)
        {
            if (seen.Add(DefaultOrder[i]))
            {
                result.Add(DefaultOrder[i]);
            }
        }

        return result.ToArray();
    }

    internal static string Move(string? rawOrder, int index, int delta)
    {
        var list = NormalizeOrder(rawOrder);
        var target = index + delta;
        if (index < 0 || index >= list.Length || target < 0 || target >= list.Length)
        {
            return string.Join(",", list);
        }

        (list[index], list[target]) = (list[target], list[index]);
        return string.Join(",", list);
    }

    internal static bool TryNormalizeToken(string? rawToken, out string canonical)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            canonical = string.Empty;
            return false;
        }

        var trimmed = rawToken!.Trim();
        if (string.Equals(trimmed, ModToken, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "mod-default", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "native", StringComparison.OrdinalIgnoreCase))
        {
            canonical = ModToken;
            return true;
        }

        if (string.Equals(trimmed, KeyToken, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "raw", StringComparison.OrdinalIgnoreCase))
        {
            canonical = KeyToken;
            return true;
        }

        return LocalizationLanguages.TryGetCanonicalCode(trimmed, out canonical);
    }

    internal static bool TryResolve(
        string key,
        int targetLanguageId,
        IReadOnlyDictionary<int, string> availableByLcid,
        int modDefaultLanguageId,
        IReadOnlyList<string>? fallbackOrder,
        out string value,
        out bool stoppedAtKey)
    {
        stoppedAtKey = false;
        if (targetLanguageId > 0 &&
            availableByLcid.TryGetValue(targetLanguageId, out var direct) &&
            !string.IsNullOrEmpty(direct))
        {
            value = direct;
            return true;
        }

        var chain = fallbackOrder ?? activeOrder;
        for (var i = 0; i < chain.Count; i++)
        {
            var token = chain[i];
            if (string.Equals(token, KeyToken, StringComparison.OrdinalIgnoreCase))
            {
                stoppedAtKey = true;
                value = key;
                return false;
            }

            if (string.Equals(token, ModToken, StringComparison.OrdinalIgnoreCase))
            {
                if (modDefaultLanguageId > 0 &&
                    availableByLcid.TryGetValue(modDefaultLanguageId, out var modText) &&
                    !string.IsNullOrEmpty(modText))
                {
                    value = modText;
                    return true;
                }

                continue;
            }

            var candidateLcid = LocalizationLanguages.ResolveId(token);
            if (candidateLcid > 0 &&
                availableByLcid.TryGetValue(candidateLcid, out var langText) &&
                !string.IsNullOrEmpty(langText))
            {
                value = langText;
                return true;
            }
        }

        value = key;
        return false;
    }

    internal static string ResolveForSlot(
        string key,
        int targetLanguageId,
        IReadOnlyDictionary<int, string> availableByLcid,
        int modDefaultLanguageId,
        IReadOnlyList<string>? fallbackOrder = null)
    {
        TryResolve(key, targetLanguageId, availableByLcid, modDefaultLanguageId, fallbackOrder, out var value, out _);
        return value;
    }

    internal static string GetTokenDisplayLabel(string token, bool isChinese)
    {
        return token switch
        {
            ModToken => isChinese ? "模组原生语言" : "Mod Native Language",
            KeyToken => isChinese ? "原始 Key（停止继续回退）" : "Raw Key (Stop Fallback)",
            "zh-CN" => "简体中文 (zh-CN)",
            "en-US" => "English (en-US)",
            "ja-JA" => "日本語 (ja-JA)",
            "ko-KO" => "한국어 (ko-KO)",
            "fr-FR" => "Français (fr-FR)",
            "de-DE" => "Deutsch (de-DE)",
            "es-ES" => "Español (es-ES)",
            "ru-RU" => "Русский (ru-RU)",
            _ => token
        };
    }
}
