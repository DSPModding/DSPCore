using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 按语言或词条批量登记翻译，由 Resources 负责查询和语言注入。
/// Registers translations by language or key for lookup and language injection through Resources.
/// </summary>
public static partial class LocalizationTable
{
    /// <summary>
    /// 登记一个词条的全部语言，跳过空文本和无法识别的语言码。
    /// Registers every language of one key, skipping blank texts and unknown language codes.
    /// </summary>
    /// <param name="key">本地化键。Localization key.</param>
    /// <param name="translations">语言码到文本的映射。Language code to text map.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <returns>实际登记的语言数量。Number of languages actually registered.</returns>
    public static int Register(string key, IReadOnlyDictionary<string, string> translations, string ownerModGuid)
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

            ModResources.Text(key, pair.Key, pair.Value, ownerModGuid);
            registered++;
        }

        return registered;
    }

    /// <summary>
    /// 登记一种语言的全部词条，跳过空键、空译文和未知语言码，返回实际登记数。
    /// Registers one language and returns the entry count, skipping blank keys, blank texts and unknown language codes.
    /// </summary>
    public static int RegisterLanguage(string language, IReadOnlyDictionary<string, string> translations, string ownerModGuid)
    {
        if (translations == null || LocalizationLanguages.ResolveId(language) <= 0) return 0;

        int registered = 0;
        foreach (var pair in translations)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrWhiteSpace(pair.Value)) continue;
            ModResources.Text(pair.Key, language, pair.Value, ownerModGuid);
            registered++;
        }

        return registered;
    }

    /// <summary>
    /// 整表登记，键为空或没有可登记语言时跳过该词条。
    /// Registers a whole table, skipping keys that are blank or have no usable language.
    /// </summary>
    /// <param name="table">词条到语言码映射的表。Key to language-code map table.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <returns>登记的词条数量。Number of registered keys.</returns>
    public static int RegisterAll<TTranslations>(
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
