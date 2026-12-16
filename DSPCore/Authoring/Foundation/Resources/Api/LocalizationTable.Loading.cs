using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace DSPCore;

public static partial class LocalizationTable
{
    private const string DefaultTableSource = "table";
    private static readonly object LoadSync = new object();
    private static readonly HashSet<string> LoadedSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 从程序集嵌入资源读取两层级翻译表并登记，返回统计与问题明细；重复加载同一资源会直接跳过。
    /// Loads a two-level translation table from an embedded assembly resource, registers it, and returns statistics and issues; repeated loads of the same resource are skipped.
    /// </summary>
    /// <param name="resourceName">嵌入资源的 manifest 名称。Manifest resource name of the embedded resource.</param>
    /// <param name="assembly">提供资源的程序集；为空时使用调用方程序集。Assembly providing the resource; defaults to the calling assembly.</param>
    /// <param name="fallback">缺失译文时使用的回退语言代码。Fallback language code used for missing translations.</param>
    /// <param name="requiredLanguages">必须提供的语言代码集合；缺失时用回退译文补齐。Language codes that must be present; missing ones are filled from the fallback text.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <returns>本次加载的统计与问题明细。Statistics and issue details for this load.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static TranslationTableReport LoadEmbedded(string resourceName, Assembly? assembly = null, string fallback = "enUS",
        IEnumerable<string>? requiredLanguages = null, string ownerModGuid = "")
    {
        return LoadEmbeddedCore(resourceName, assembly ?? Assembly.GetCallingAssembly(), fallback, requiredLanguages, ownerModGuid);
    }

    /// <summary>
    /// 从翻译文件读取两层级翻译表并登记，返回统计与问题明细；重复加载同一路径会直接跳过。
    /// Loads a two-level translation table from a file, registers it, and returns statistics and issues; repeated loads of the same path are skipped.
    /// </summary>
    /// <param name="path">翻译文件路径。Translation file path.</param>
    /// <param name="fallback">缺失译文时使用的回退语言代码。Fallback language code used for missing translations.</param>
    /// <param name="requiredLanguages">必须提供的语言代码集合；缺失时用回退译文补齐。Language codes that must be present; missing ones are filled from the fallback text.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <returns>本次加载的统计与问题明细。Statistics and issue details for this load.</returns>
    public static TranslationTableReport LoadFile(string path, string fallback = "enUS", IEnumerable<string>? requiredLanguages = null,
        string ownerModGuid = "")
    {
        return LoadFileCore(path, fallback, requiredLanguages, ownerModGuid);
    }

    /// <summary>
    /// 从内存字典读取两层级翻译表并登记，返回统计与问题明细；内容相同或来源相同的重复调用会跳过。
    /// Loads a two-level translation table from an in-memory dictionary, registers it, and returns statistics and issues; repeated calls with identical content or source are skipped.
    /// </summary>
    /// <typeparam name="TTranslations">词条的语言映射类型。Language map type of one entry.</typeparam>
    /// <param name="table">词条键到语言映射的表。Table mapping entry keys to language maps.</param>
    /// <param name="fallback">缺失译文时使用的回退语言代码。Fallback language code used for missing translations.</param>
    /// <param name="requiredLanguages">必须提供的语言代码集合；缺失时用回退译文补齐。Language codes that must be present; missing ones are filled from the fallback text.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="source">可选来源标识，用于问题报告和重复调用去重。Optional source label used in reports and duplicate-call deduplication.</param>
    /// <returns>本次加载的统计与问题明细。Statistics and issue details for this load.</returns>
    public static TranslationTableReport LoadTable<TTranslations>(IEnumerable<KeyValuePair<string, TTranslations>> table,
        string fallback = "enUS", IEnumerable<string>? requiredLanguages = null, string ownerModGuid = "", string? source = null)
        where TTranslations : IReadOnlyDictionary<string, string>
    {
        return LoadTableCore(table, fallback, requiredLanguages, ownerModGuid, source);
    }

    internal static TranslationTableReport LoadEmbeddedCore(string resourceName, Assembly? assembly, string fallback,
        IEnumerable<string>? requiredLanguages, string ownerModGuid)
    {
        string owner = NormalizeOwner(ownerModGuid);
        string source = string.IsNullOrWhiteSpace(resourceName) ? "<embedded>" : resourceName;
        var report = new TranslationTableReport(source, owner, fallback);
        if (assembly == null)
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingResource, string.Empty, string.Empty,
                "no assembly was provided to load embedded translations");
            return report;
        }

        if (string.IsNullOrWhiteSpace(resourceName))
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingResource, string.Empty, string.Empty,
                "embedded resource name is empty");
            return report;
        }

        string identity = "embedded:" + assembly.FullName + "\u001f" + resourceName;
        lock (LoadSync)
        {
            if (IsAlreadyLoaded(report, owner, identity))
            {
                return report;
            }

            string? json = ReadEmbeddedText(report, assembly, resourceName);
            if (json == null)
            {
                return report;
            }

            if (ApplyJson(report, json, owner, fallback, requiredLanguages))
            {
                LoadedSources.Add(BuildDedupKey(owner, identity));
            }
        }

        return report;
    }

    internal static TranslationTableReport LoadFileCore(string path, string fallback, IEnumerable<string>? requiredLanguages, string ownerModGuid)
    {
        string owner = NormalizeOwner(ownerModGuid);
        bool hasPath = !string.IsNullOrWhiteSpace(path);
        string fullPath = string.Empty;
        if (hasPath)
        {
            try
            {
                fullPath = Path.GetFullPath(path);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
            {
                hasPath = false;
            }
        }

        var report = new TranslationTableReport(hasPath ? fullPath : path ?? string.Empty, owner, fallback);
        if (!hasPath)
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingFile, string.Empty, string.Empty,
                "translation file path is empty or invalid");
            return report;
        }

        string identity = "file:" + fullPath;
        lock (LoadSync)
        {
            if (IsAlreadyLoaded(report, owner, identity))
            {
                return report;
            }

            string json;
            try
            {
                if (!File.Exists(fullPath))
                {
                    report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingFile, string.Empty, string.Empty,
                        "file '" + fullPath + "' was not found");
                    return report;
                }

                json = File.ReadAllText(fullPath, Encoding.UTF8);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
            {
                report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingFile, string.Empty, string.Empty,
                    "file '" + fullPath + "' could not be read: " + ex.Message);
                return report;
            }

            if (ApplyJson(report, json, owner, fallback, requiredLanguages))
            {
                LoadedSources.Add(BuildDedupKey(owner, identity));
            }
        }

        return report;
    }

    internal static TranslationTableReport LoadTableCore<TTranslations>(IEnumerable<KeyValuePair<string, TTranslations>> table,
        string fallback, IEnumerable<string>? requiredLanguages, string ownerModGuid, string? source)
        where TTranslations : IReadOnlyDictionary<string, string>
    {
        string owner = NormalizeOwner(ownerModGuid);
        bool hasSource = !string.IsNullOrWhiteSpace(source);
        string label = hasSource ? source!.Trim() : DefaultTableSource;
        var report = new TranslationTableReport(label, owner, fallback);
        if (table == null)
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.EmptyTable, string.Empty, string.Empty,
                "translation table is null");
            return report;
        }

        var items = new List<KeyValuePair<string, TTranslations>>();
        foreach (KeyValuePair<string, TTranslations> pair in table)
        {
            items.Add(pair);
        }

        if (items.Count == 0)
        {
            report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.EmptyTable, string.Empty, string.Empty,
                "translation table is empty");
            return report;
        }

        string identity = "table:" + (hasSource ? source!.Trim() : BuildTableSignature(items));
        lock (LoadSync)
        {
            if (IsAlreadyLoaded(report, owner, identity))
            {
                return report;
            }

            if (ApplyTable(report, items, owner, fallback, requiredLanguages))
            {
                LoadedSources.Add(BuildDedupKey(owner, identity));
            }
        }

        return report;
    }

    private static string? ReadEmbeddedText(TranslationTableReport report, Assembly assembly, string resourceName)
    {
        try
        {
            using (Stream? stream = assembly.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                {
                    report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingResource, string.Empty, string.Empty,
                        "embedded resource '" + resourceName + "' was not found in assembly '" + assembly.GetName().Name + "'");
                    return null;
                }

                using (var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
                {
                    return reader.ReadToEnd();
                }
            }
        }
        catch (Exception ex) when (ex is IOException || ex is NotSupportedException || ex is BadImageFormatException)
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingResource, string.Empty, string.Empty,
                "embedded resource '" + resourceName + "' could not be read: " + ex.Message);
            return null;
        }
    }

    private static bool ApplyJson(TranslationTableReport report, string json, string owner, string fallback,
        IEnumerable<string>? requiredLanguages)
    {
        Dictionary<string, Dictionary<string, string>> table;
        try
        {
            table = TranslationJsonParser.Parse(json);
        }
        catch (TranslationJsonFormatException ex)
        {
            report.AddIssue(TranslationIssueSeverity.Error, ex.Kind, string.Empty, string.Empty, ex.Message);
            return false;
        }
        catch (FormatException ex)
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.InvalidJson, string.Empty, string.Empty, ex.Message);
            return false;
        }

        if (table.Count == 0)
        {
            report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.EmptyTable, string.Empty, string.Empty,
                "translation table is empty");
            return true;
        }

        return ApplyTable(report, table, owner, fallback, requiredLanguages);
    }

    private static bool ApplyTable<TTranslations>(TranslationTableReport report,
        IEnumerable<KeyValuePair<string, TTranslations>> table, string owner, string fallback,
        IEnumerable<string>? requiredLanguages) where TTranslations : IReadOnlyDictionary<string, string>
    {
        string fallbackCode = (fallback ?? string.Empty).Trim();
        int fallbackId = LocalizationLanguages.ResolveId(fallbackCode);
        if (fallbackId <= 0)
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.InvalidFallback, string.Empty, fallbackCode,
                "fallback language '" + fallbackCode + "' is not a known language code");
            return false;
        }

        var required = ResolveRequiredLanguages(report, requiredLanguages);
        foreach (KeyValuePair<string, TTranslations> entry in table)
        {
            report.EntryCount++;
            string key = entry.Key ?? string.Empty;
            if (string.IsNullOrWhiteSpace(key))
            {
                report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.EmptyKey, key, string.Empty,
                    "translation key is empty");
                report.SkippedEntryCount++;
                continue;
            }

            var declared = new List<LanguageText>();
            IReadOnlyDictionary<string, string>? texts = entry.Value;
            if (texts != null)
            {
                foreach (KeyValuePair<string, string> pair in texts)
                {
                    string rawLanguage = pair.Key?.Trim() ?? string.Empty;
                    int languageId = LocalizationLanguages.ResolveId(rawLanguage);
                    if (languageId <= 0)
                    {
                        report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.UnknownLanguage, key, rawLanguage,
                            "language '" + rawLanguage + "' is not a known language code");
                        continue;
                    }

                    int existingIndex = declared.FindIndex(item => item.Id == languageId);
                    if (existingIndex >= 0)
                    {
                        report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.DuplicateLanguage, key, rawLanguage,
                            "language '" + rawLanguage + "' resolves to LCID " + languageId + " like '" + declared[existingIndex].Code
                            + "'; the later text is used");
                        declared[existingIndex] = new LanguageText(languageId, rawLanguage, pair.Value);
                    }
                    else
                    {
                        declared.Add(new LanguageText(languageId, rawLanguage, pair.Value));
                    }
                }
            }

            string? fallbackValue = null;
            for (int i = 0; i < declared.Count; i++)
            {
                if (declared[i].Id == fallbackId && !string.IsNullOrWhiteSpace(declared[i].Value))
                {
                    fallbackValue = declared[i].Value;
                    break;
                }
            }

            var final = new List<LanguageText>();
            var finalIds = new HashSet<int>();
            var missingFallbackIds = new HashSet<int>();
            foreach (LanguageText item in declared)
            {
                if (!string.IsNullOrWhiteSpace(item.Value))
                {
                    final.Add(item);
                    finalIds.Add(item.Id);
                    continue;
                }

                if (fallbackValue != null)
                {
                    final.Add(new LanguageText(item.Id, item.Code, fallbackValue));
                    finalIds.Add(item.Id);
                    report.FallbackTextCount++;
                    report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.MissingTranslation, key, item.Code,
                        "text is blank; using " + fallbackCode + " fallback");
                }
                else
                {
                    missingFallbackIds.Add(item.Id);
                    report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingFallback, key, item.Code,
                        "text is blank and no " + fallbackCode + " fallback is available");
                }
            }

            foreach (LanguageRef requiredLanguage in required)
            {
                if (finalIds.Contains(requiredLanguage.Id) || missingFallbackIds.Contains(requiredLanguage.Id))
                {
                    continue;
                }

                if (fallbackValue != null)
                {
                    final.Add(new LanguageText(requiredLanguage.Id, requiredLanguage.Code, fallbackValue));
                    finalIds.Add(requiredLanguage.Id);
                    report.FallbackTextCount++;
                    report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.MissingTranslation, key, requiredLanguage.Code,
                        "missing required translation; using " + fallbackCode + " fallback");
                }
                else
                {
                    missingFallbackIds.Add(requiredLanguage.Id);
                    report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingFallback, key, requiredLanguage.Code,
                        "missing required translation and no " + fallbackCode + " fallback is available");
                }
            }

            if (final.Count == 0)
            {
                if (missingFallbackIds.Count == 0)
                {
                    report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingFallback, key, string.Empty,
                        "entry has no usable translation");
                }

                report.SkippedEntryCount++;
                continue;
            }

            int referenceId = fallbackValue != null ? fallbackId : final[0].Id;
            string referenceCode = fallbackValue != null ? fallbackCode : final[0].Code;
            string referenceValue = fallbackValue ?? final[0].Value;
            if (!TryCollectFormatMask(referenceValue, out ulong referenceMask))
            {
                report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.MalformedFormat, key, referenceCode,
                    "malformed '{' or '}' format braces");
            }
            else
            {
                foreach (LanguageText item in final)
                {
                    if (item.Id == referenceId)
                    {
                        continue;
                    }

                    if (!TryCollectFormatMask(item.Value, out ulong mask))
                    {
                        report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.MalformedFormat, key, item.Code,
                            "malformed '{' or '}' format braces");
                    }
                    else if (mask != referenceMask)
                    {
                        report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.PlaceholderMismatch, key, item.Code,
                            "format placeholders do not match " + referenceCode);
                    }
                }
            }

            var registerMap = new Dictionary<string, string>(final.Count, StringComparer.Ordinal);
            foreach (LanguageText item in final)
            {
                registerMap[item.Code] = item.Value;
            }

            int registered = Register(key, registerMap, owner);
            report.RegisteredTextCount += registered;
            if (registered > 0)
            {
                report.RegisteredEntryCount++;
            }
            else
            {
                report.SkippedEntryCount++;
            }
        }

        return true;
    }

    private static List<LanguageRef> ResolveRequiredLanguages(TranslationTableReport report, IEnumerable<string>? requiredLanguages)
    {
        var result = new List<LanguageRef>();
        if (requiredLanguages == null)
        {
            return result;
        }

        var seen = new HashSet<int>();
        foreach (string? raw in requiredLanguages)
        {
            string code = raw?.Trim() ?? string.Empty;
            if (code.Length == 0)
            {
                continue;
            }

            int id = LocalizationLanguages.ResolveId(code);
            if (id <= 0)
            {
                report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.UnknownLanguage, string.Empty, code,
                    "required language '" + code + "' is not a known language code");
                continue;
            }

            if (seen.Add(id))
            {
                result.Add(new LanguageRef(id, code));
            }
        }

        return result;
    }

    private static bool TryCollectFormatMask(string text, out ulong mask)
    {
        mask = 0UL;
        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        int length = text.Length;
        int i = 0;
        while (i < length)
        {
            char current = text[i];
            if (current == '{')
            {
                if (i + 1 < length && text[i + 1] == '{')
                {
                    i += 2;
                    continue;
                }

                int close = i + 1;
                int indexValue = 0;
                bool hasDigit = false;
                while (close < length && text[close] >= '0' && text[close] <= '9')
                {
                    hasDigit = true;
                    indexValue = indexValue * 10 + (text[close] - '0');
                    if (indexValue >= 64)
                    {
                        return false;
                    }

                    close++;
                }

                if (!hasDigit)
                {
                    return false;
                }

                if (close < length && (text[close] == ',' || text[close] == ':'))
                {
                    close++;
                    while (close < length && text[close] != '}')
                    {
                        if (text[close] == '{')
                        {
                            return false;
                        }

                        close++;
                    }
                }

                if (close >= length || text[close] != '}')
                {
                    return false;
                }

                mask |= 1UL << indexValue;
                i = close + 1;
            }
            else if (current == '}')
            {
                if (i + 1 < length && text[i + 1] == '}')
                {
                    i += 2;
                    continue;
                }

                return false;
            }
            else
            {
                i++;
            }
        }

        return true;
    }

    private static string BuildTableSignature<TTranslations>(List<KeyValuePair<string, TTranslations>> items)
        where TTranslations : IReadOnlyDictionary<string, string>
    {
        ulong hash = 14695981039346656037UL;
        foreach (KeyValuePair<string, TTranslations> entry in items)
        {
            hash = MixHash(hash, entry.Key ?? string.Empty);
            hash = MixHash(hash, "\u001e");
            if (entry.Value != null)
            {
                foreach (KeyValuePair<string, string> pair in entry.Value)
                {
                    hash = MixHash(hash, pair.Key ?? string.Empty);
                    hash = MixHash(hash, "\u001d");
                    hash = MixHash(hash, pair.Value ?? string.Empty);
                    hash = MixHash(hash, "\u001e");
                }
            }

            hash = MixHash(hash, "\u001f");
        }

        return items.Count.ToString(CultureInfo.InvariantCulture) + ":" + hash.ToString("x16", CultureInfo.InvariantCulture);
    }

    private static ulong MixHash(ulong hash, string text)
    {
        for (int i = 0; i < text.Length; i++)
        {
            hash ^= text[i];
            hash *= 1099511628211UL;
        }

        return hash;
    }

    private static string NormalizeOwner(string? ownerModGuid)
    {
        return string.IsNullOrWhiteSpace(ownerModGuid) ? string.Empty : ownerModGuid!.Trim();
    }

    private static string BuildDedupKey(string owner, string identity)
    {
        return owner + "\u001f" + identity;
    }

    private static bool IsAlreadyLoaded(TranslationTableReport report, string owner, string identity)
    {
        if (!LoadedSources.Contains(BuildDedupKey(owner, identity)))
        {
            return false;
        }

        report.AlreadyLoaded = true;
        return true;
    }

    private readonly struct LanguageRef
    {
        public LanguageRef(int id, string code)
        {
            Id = id;
            Code = code;
        }

        public int Id { get; }

        public string Code { get; }
    }

    private readonly struct LanguageText
    {
        public LanguageText(int id, string code, string? value)
        {
            Id = id;
            Code = code;
            Value = value ?? string.Empty;
        }

        public int Id { get; }

        public string Code { get; }

        public string Value { get; }
    }
}
