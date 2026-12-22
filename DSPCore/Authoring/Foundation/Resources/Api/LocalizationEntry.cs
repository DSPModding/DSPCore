namespace DSPCore;

/// <summary>
/// 描述一个本地化文本条目。
/// Describes a localization text entry.
/// </summary>
internal sealed record LocalizationEntry
{
    internal LocalizationEntry(string Key, string Language, string Value, string OwnerModGuid)
    {
        this.Key = Key;
        this.Language = Language;
        this.Value = Value;
        this.OwnerModGuid = OwnerModGuid;
    }

    /// <summary>
    /// 本地化键。
    /// Localization key.
    /// </summary>
    public string Key { get; init; }

    /// <summary>
    /// 语言标识或缩写。
    /// Language id or abbreviation.
    /// </summary>
    public string Language { get; init; }

    /// <summary>
    /// 翻译文本。
    /// Translated text.
    /// </summary>
    public string Value { get; init; }

    /// <summary>
    /// 声明方模组 GUID。
    /// Declaring mod GUID.
    /// </summary>
    public string OwnerModGuid { get; internal init; }
}
