using System;
using System.Globalization;

namespace DSPCore;

/// <summary>
/// 提供带参数格式化的字符串本地化扩展方法，无需手写 <c>string.Format(key.Translate(), ...)</c>。
/// Provides parameterized localization formatting extension methods so mods can call <c>"key".Translate(arg0, ...)</c> without manual <c>string.Format</c>.
/// </summary>
public static class TranslationExtensions
{
    /// <summary>
    /// 翻译键并格式化单个参数；格式占位符异常时安全回退为未格式化模板文本。
    /// Translates the key and formats one argument, safely falling back to the unformatted template if formatting fails.
    /// </summary>
    public static string Translate(this string key, object? arg0)
    {
        var template = ResolveTemplate(key);
        if (string.IsNullOrEmpty(template)) return template;
        try
        {
            return string.Format(CultureInfo.CurrentCulture, template, arg0);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    /// <summary>
    /// 翻译键并格式化两个参数；格式占位符异常时安全回退为未格式化模板文本。
    /// Translates the key and formats two arguments, safely falling back to the unformatted template if formatting fails.
    /// </summary>
    public static string Translate(this string key, object? arg0, object? arg1)
    {
        var template = ResolveTemplate(key);
        if (string.IsNullOrEmpty(template)) return template;
        try
        {
            return string.Format(CultureInfo.CurrentCulture, template, arg0, arg1);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    /// <summary>
    /// 翻译键并格式化三个参数；格式占位符异常时安全回退为未格式化模板文本。
    /// Translates the key and formats three arguments, safely falling back to the unformatted template if formatting fails.
    /// </summary>
    public static string Translate(this string key, object? arg0, object? arg1, object? arg2)
    {
        var template = ResolveTemplate(key);
        if (string.IsNullOrEmpty(template)) return template;
        try
        {
            return string.Format(CultureInfo.CurrentCulture, template, arg0, arg1, arg2);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    /// <summary>
    /// 翻译键并格式化任意数量的参数；格式占位符异常时安全回退为未格式化模板文本。
    /// Translates the key and formats a variable number of arguments, safely falling back to the unformatted template if formatting fails.
    /// </summary>
    public static string Translate(this string key, params object?[] args)
    {
        var template = ResolveTemplate(key);
        if (string.IsNullOrEmpty(template) || args == null || args.Length == 0) return template;
        try
        {
            return string.Format(CultureInfo.CurrentCulture, template, args);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    private static string ResolveTemplate(string? key)
    {
        if (string.IsNullOrEmpty(key)) return string.Empty;

        if (ModResources.TryTranslate(key!, out var translated))
        {
            return translated;
        }

        try
        {
            var vanilla = Localization.Translate(key!);
            if (!string.IsNullOrEmpty(vanilla))
            {
                return vanilla;
            }
        }
        catch
        {
            // Standalone LogicTests may not have vanilla Localization tables initialized.
        }

        return key!;
    }
}
