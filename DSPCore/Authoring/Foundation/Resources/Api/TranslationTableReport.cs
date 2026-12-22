using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 翻译表加载过程中记录的问题类别。
/// Issue categories recorded while loading a translation table.
/// </summary>
internal enum TranslationIssueKind
{
    /// <summary>
    /// 回退语言代码无法解析。
    /// The fallback language code cannot be resolved.
    /// </summary>
    InvalidFallback = 0,

    /// <summary>
    /// 程序集里找不到指定的嵌入资源。
    /// The specified embedded resource was not found in the assembly.
    /// </summary>
    MissingResource = 1,

    /// <summary>
    /// 翻译文件不存在或无法读取。
    /// The translation file does not exist or cannot be read.
    /// </summary>
    MissingFile = 2,

    /// <summary>
    /// JSON 文本不是合法的两层级翻译表。
    /// The JSON text is not a valid two-level translation table.
    /// </summary>
    InvalidJson = 3,

    /// <summary>
    /// 同一个词条键在表中重复出现。
    /// The same entry key appears more than once in the table.
    /// </summary>
    DuplicateKey = 4,

    /// <summary>
    /// 词条键为空或只有空白字符。
    /// The entry key is empty or whitespace only.
    /// </summary>
    EmptyKey = 5,

    /// <summary>
    /// 语言代码无法解析为已知 LCID。
    /// The language code cannot be resolved to a known LCID.
    /// </summary>
    UnknownLanguage = 6,

    /// <summary>
    /// 多个语言代码解析到同一 LCID。
    /// Several language codes resolve to the same LCID.
    /// </summary>
    DuplicateLanguage = 7,

    /// <summary>
    /// 必需语言缺少译文或译文为空。
    /// A required language is missing its text or its text is blank.
    /// </summary>
    MissingTranslation = 8,

    /// <summary>
    /// 缺少译文且没有可用的回退译文。
    /// A translation is missing and no fallback text is available.
    /// </summary>
    MissingFallback = 9,

    /// <summary>
    /// 译文的格式花括号配对不合法。
    /// The format braces in a translation are malformed.
    /// </summary>
    MalformedFormat = 10,

    /// <summary>
    /// 译文的格式占位符集合与参考语言不一致。
    /// The format placeholder set differs from the reference language.
    /// </summary>
    PlaceholderMismatch = 11,

    /// <summary>
    /// 翻译表为空。
    /// The translation table is empty.
    /// </summary>
    EmptyTable = 12
}

/// <summary>
/// 翻译表问题的严重级别。
/// Severity of a translation table issue.
/// </summary>
internal enum TranslationIssueSeverity
{
    /// <summary>
    /// 警告：表仍会加载，但存在需要作者检查的问题。
    /// Warning: the table still loads, but something needs author attention.
    /// </summary>
    Warning = 0,

    /// <summary>
    /// 错误：对应词条、语言或整张表未能加载。
    /// Error: the entry, language, or whole table failed to load.
    /// </summary>
    Error = 1
}

/// <summary>
/// 翻译表加载时产生的一条问题明细。
/// One issue detail produced while loading a translation table.
/// </summary>
internal sealed class TranslationTableIssue
{
    /// <summary>
    /// 创建一条翻译表问题。
    /// Creates a translation table issue.
    /// </summary>
    /// <param name="severity">严重级别。Severity.</param>
    /// <param name="kind">问题类别。Issue kind.</param>
    /// <param name="key">相关词条键，无则空字符串。Related entry key, or an empty string.</param>
    /// <param name="language">相关语言代码，无则空字符串。Related language code, or an empty string.</param>
    /// <param name="message">可读说明。Readable message.</param>
    internal TranslationTableIssue(TranslationIssueSeverity severity, TranslationIssueKind kind, string key, string language, string message)
    {
        Severity = severity;
        Kind = kind;
        Key = key ?? string.Empty;
        Language = language ?? string.Empty;
        Message = message ?? string.Empty;
    }

    /// <summary>
    /// 严重级别。
    /// Severity of this issue.
    /// </summary>
    public TranslationIssueSeverity Severity { get; }

    /// <summary>
    /// 问题类别。
    /// Category of this issue.
    /// </summary>
    public TranslationIssueKind Kind { get; }

    /// <summary>
    /// 相关词条键，没有时为空字符串。
    /// Related entry key, empty when not applicable.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// 相关语言代码，没有时为空字符串。
    /// Related language code, empty when not applicable.
    /// </summary>
    public string Language { get; }

    /// <summary>
    /// 可读问题说明。
    /// Readable issue description.
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// 输出包含级别、类别、键、语言和说明的文本。
    /// Returns text containing severity, kind, key, language, and message.
    /// </summary>
    public override string ToString()
    {
        string target = Language.Length > 0 ? Key + " (" + Language + ")" : Key;
        return Severity + " " + Kind + (target.Length > 0 ? " [" + target + "]" : string.Empty) + ": " + Message;
    }
}

/// <summary>
/// 一次翻译表加载的统计与问题明细。
/// Statistics and issue details for one translation table load.
/// </summary>
internal sealed class TranslationTableReport
{
    private readonly List<TranslationTableIssue> issues = new List<TranslationTableIssue>();
    private int warningCount;
    private int errorCount;

    internal TranslationTableReport(string source, string ownerModGuid, string fallbackLanguage)
    {
        Source = source ?? string.Empty;
        OwnerModGuid = ownerModGuid ?? string.Empty;
        FallbackLanguage = fallbackLanguage ?? string.Empty;
    }

    /// <summary>
    /// 来源标识：嵌入资源名、文件路径或调用方给出的表名。
    /// Source label: embedded resource name, file path, or caller-provided table name.
    /// </summary>
    public string Source { get; }

    /// <summary>
    /// 本次登记使用的所属模组 GUID。
    /// Owning mod GUID used for this registration.
    /// </summary>
    public string OwnerModGuid { get; }

    /// <summary>
    /// 调用方请求的回退语言代码。
    /// Fallback language code requested by the caller.
    /// </summary>
    public string FallbackLanguage { get; }

    /// <summary>
    /// 表中读取到的词条数量。
    /// Number of entries read from the table.
    /// </summary>
    public int EntryCount { get; internal set; }

    /// <summary>
    /// 至少登记一种语言的词条数量。
    /// Number of entries that registered at least one language.
    /// </summary>
    public int RegisteredEntryCount { get; internal set; }

    /// <summary>
    /// 实际登记的“词条 + 语言”文本数量。
    /// Number of registered key and language text pairs.
    /// </summary>
    public int RegisteredTextCount { get; internal set; }

    /// <summary>
    /// 用回退语言补齐的译文数量。
    /// Number of texts filled from the fallback language.
    /// </summary>
    public int FallbackTextCount { get; internal set; }

    /// <summary>
    /// 没有任何可用译文而被跳过的词条数量。
    /// Number of entries skipped because no usable text remained.
    /// </summary>
    public int SkippedEntryCount { get; internal set; }

    /// <summary>
    /// 本次调用因来源此前已加载而跳过时返回 true。
    /// True when this call was skipped because the source had already been loaded.
    /// </summary>
    public bool AlreadyLoaded { get; internal set; }

    /// <summary>
    /// 问题明细列表，按发现顺序排列。
    /// Issue details in discovery order.
    /// </summary>
    public IReadOnlyList<TranslationTableIssue> Issues => issues;

    /// <summary>
    /// 警告数量。
    /// Number of warnings.
    /// </summary>
    public int WarningCount => warningCount;

    /// <summary>
    /// 错误数量。
    /// Number of errors.
    /// </summary>
    public int ErrorCount => errorCount;

    /// <summary>
    /// 没有任何错误时返回 true。
    /// True when the load produced no errors.
    /// </summary>
    public bool Succeeded => errorCount == 0;

    internal void AddIssue(TranslationIssueSeverity severity, TranslationIssueKind kind, string key, string language, string message)
    {
        issues.Add(new TranslationTableIssue(severity, kind, key, language, message));
        if (severity == TranslationIssueSeverity.Error)
        {
            errorCount++;
        }
        else
        {
            warningCount++;
        }
    }
}
