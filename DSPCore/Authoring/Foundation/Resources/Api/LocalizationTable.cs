using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 批量本地化入口：把“键 → 语言 → 文本”整表登记到 Resources 的本地化数据，查询与语言注入仍由 Resources 负责。
/// Bulk localization entry point that registers whole key/language/text tables into Resources;
/// lookup and language injection stay in Resources.
/// </summary>
public static class LocalizationTable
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
