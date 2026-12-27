using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace DSPCore;

internal static class TranslationTableLoader
{
    private const string DefaultTableSource = "table";
    private static readonly object LoadSync = new object();
    private static readonly HashSet<string> LoadedSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    internal static int Register(string key, IReadOnlyDictionary<string, string> translations, string ownerModGuid)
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

            DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, pair.Key, pair.Value, ownerModGuid));
            registered++;
        }

        return registered;
    }

    internal static int RegisterLanguage(string language, IReadOnlyDictionary<string, string> translations, string ownerModGuid)
    {
        if (translations == null || LocalizationLanguages.ResolveId(language) <= 0) return 0;

        int registered = 0;
        foreach (var pair in translations)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) || string.IsNullOrWhiteSpace(pair.Value)) continue;
            DspCore.Resources.RegisterLocalization(new LocalizationEntry(pair.Key, language, pair.Value, ownerModGuid));
            registered++;
        }

        return registered;
    }

    internal static int RegisterAll<TTranslations>(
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

    /// <summary>
    /// 从程序集嵌入资源读取两层级翻译表并登记，返回统计与问题明细；重复加载同一资源会直接跳过。
    /// Loads a two-level translation table from an embedded assembly resource, registers it, and returns statistics and issues; repeated loads of the same resource are skipped.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static TranslationTableReport LoadEmbedded(string resourceName, Assembly? assembly = null,
        IEnumerable<string>? requiredLanguages = null, string ownerModGuid = "")
    {
        return LoadEmbeddedCore(resourceName, assembly ?? Assembly.GetCallingAssembly(), requiredLanguages, ownerModGuid);
    }

    /// <summary>
    /// 从程序集嵌入资源按语言加载扁平单语 JSON 文件（例如 <c>MyMod.Resource.Locale.zh-CN.json</c>）并登记。
    /// Loads per-language flat JSON files (such as <c>MyMod.Resource.Locale.zh-CN.json</c>) from embedded assembly resources and registers them.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static TranslationTableReport LoadEmbeddedByLanguage(string resourcePrefix, Assembly? assembly = null,
        IEnumerable<string>? requiredLanguages = null, string ownerModGuid = "")
    {
        return LoadEmbeddedByLanguageCore(resourcePrefix, assembly ?? Assembly.GetCallingAssembly(), requiredLanguages, ownerModGuid);
    }

    /// <summary>
    /// 从独立附属资源 DLL（如 <c>MyMod.Resource.dll</c>）按语言加载嵌入的扁平单语 JSON 翻译文件。
    /// Loads per-language flat JSON translation files embedded in a companion resource DLL such as <c>MyMod.Resource.dll</c>.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static TranslationTableReport LoadResourceAssemblyByLanguage(string dllPathOrFileName, string resourcePrefix,
        IEnumerable<string>? requiredLanguages = null, string ownerModGuid = "", string rootPath = "")
    {
        return LoadResourceAssemblyByLanguageCore(dllPathOrFileName, resourcePrefix, Assembly.GetCallingAssembly(), rootPath,
            requiredLanguages, ownerModGuid);
    }

    /// <summary>
    /// 从本地目录按语言加载扁平单语 JSON 文件（例如 <c>zh-CN.json</c>、<c>en-US.json</c>）并登记。
    /// Loads per-language flat JSON files (such as <c>zh-CN.json</c>, <c>en-US.json</c>) from a local directory and registers them.
    /// </summary>
    internal static TranslationTableReport LoadDirectoryByLanguage(string directoryPath,
        IEnumerable<string>? requiredLanguages = null, string ownerModGuid = "")
    {
        return LoadDirectoryByLanguageCore(directoryPath, requiredLanguages, ownerModGuid);
    }

    /// <summary>
    /// 从翻译文件读取两层级翻译表并登记，返回统计与问题明细；重复加载同一路径会直接跳过。
    /// Loads a two-level translation table from a file, registers it, and returns statistics and issues; repeated loads of the same path are skipped.
    /// </summary>
    internal static TranslationTableReport LoadFile(string path, IEnumerable<string>? requiredLanguages = null,
        string ownerModGuid = "")
    {
        return LoadFileCore(path, requiredLanguages, ownerModGuid);
    }

    /// <summary>
    /// 从内存字典读取两层级翻译表并登记，返回统计与问题明细；内容相同或来源相同的重复调用会跳过。
    /// Loads a two-level translation table from an in-memory dictionary, registers it, and returns statistics and issues; repeated calls with identical content or source are skipped.
    /// </summary>
    internal static TranslationTableReport LoadTable<TTranslations>(IEnumerable<KeyValuePair<string, TTranslations>> table,
        IEnumerable<string>? requiredLanguages = null, string ownerModGuid = "", string? source = null)
        where TTranslations : IReadOnlyDictionary<string, string>
    {
        return LoadTableCore(table, requiredLanguages, ownerModGuid, source);
    }

    internal static TranslationTableReport LoadSource(ResourceSource source, string path, string owner)
    {
        bool single = path.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
        if (source.DirectoryPath is { } directory)
        {
            var full = Path.Combine(directory, path);
            return single ? LoadFileCore(full, null, owner) : LoadDirectoryByLanguageCore(full, null, owner);
        }

        var report = new TranslationTableReport(path, owner);
        try
        {
            if (!single && source.Assembly != null)
            {
                var prefix = source.ManifestPrefix(path, ".json");
                return LoadEmbeddedByLanguageCore(prefix, source.Assembly, null, owner, source.TranslationIdentity);
            }

            var identity = source.TranslationIdentity + path;
            lock (LoadSync)
            {
                if (IsAlreadyLoaded(report, owner, identity)) return report;
                string? Read(string name)
                {
                    using var stream = source.OpenRead(name);
                    if (stream == null)
                    {
                        report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingResource, string.Empty, string.Empty,
                            $"Translation resource '{name}' was not found or is not a TextAsset.");
                        return null;
                    }
                    using var reader = new StreamReader(stream, Encoding.UTF8);
                    return reader.ReadToEnd();
                }
                if (single)
                {
                    if (Read(path) is { } json && ApplyJson(report, json, owner, null) && report.Succeeded)
                        LoadedSources.Add(BuildDedupKey(owner, identity));
                    return report;
                }
                var names = new string[source.AssetNames.Count];
                source.AssetNames.CopyTo(names, 0);
                return LoadLanguages(report, owner, identity, path + "/", names, Read, null);
            }
        }
        catch (InvalidDataException ex)
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingResource, string.Empty, string.Empty, ex.Message);
            return report;
        }
    }

    internal static TranslationTableReport LoadEmbeddedCore(string resourceName, Assembly? assembly,
        IEnumerable<string>? requiredLanguages, string ownerModGuid)
    {
        string owner = NormalizeOwner(ownerModGuid);
        string source = string.IsNullOrWhiteSpace(resourceName) ? "<embedded>" : resourceName;
        var report = new TranslationTableReport(source, owner);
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

            if (ApplyJson(report, json, owner, requiredLanguages) && report.Succeeded)
            {
                LoadedSources.Add(BuildDedupKey(owner, identity));
            }
        }

        return report;
    }

    internal static TranslationTableReport LoadResourceAssemblyByLanguageCore(
        string dllPathOrFileName,
        string resourcePrefix,
        Assembly callerAssembly,
        string rootPath,
        IEnumerable<string>? requiredLanguages,
        string ownerModGuid)
    {
        string owner = NormalizeOwner(ownerModGuid);
        var report = new TranslationTableReport(dllPathOrFileName ?? "<resource-dll>", owner);
        if (string.IsNullOrWhiteSpace(dllPathOrFileName))
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingFile, string.Empty, string.Empty,
                "resource assembly path is empty");
            return report;
        }

        Assembly resourceAssembly;
        try
        {
            var resolvedPath = VirtualIconSourcePath.Resolve(dllPathOrFileName!, owner, callerAssembly, rootPath);
            resourceAssembly = IconRuntime.LoadResourceAssembly(resolvedPath);
        }
        catch (Exception ex)
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingFile, string.Empty, string.Empty,
                "resource assembly '" + dllPathOrFileName + "' could not be loaded: " + ex.Message);
            return report;
        }

        return LoadEmbeddedByLanguageCore(resourcePrefix, resourceAssembly, requiredLanguages, owner);
    }

    internal static TranslationTableReport LoadEmbeddedByLanguageCore(
        string resourcePrefix,
        Assembly? assembly,
        IEnumerable<string>? requiredLanguages,
        string ownerModGuid, string? sourceIdentity = null)
    {
        string owner = NormalizeOwner(ownerModGuid);
        string prefix = resourcePrefix ?? string.Empty;
        string source = assembly != null ? assembly.GetName().Name + ":" + prefix : prefix;
        var report = new TranslationTableReport(source, owner);
        if (assembly == null)
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingResource, string.Empty, string.Empty,
                "no assembly was provided to load embedded per-language translations");
            return report;
        }

        string identity = "embedded-lang:" + (sourceIdentity ?? assembly.FullName) + "\u001f" + prefix;
        lock (LoadSync)
        {
            if (IsAlreadyLoaded(report, owner, identity))
            {
                return report;
            }

            return LoadLanguages(report, owner, identity, prefix, assembly.GetManifestResourceNames(),
                name => ReadEmbeddedText(report, assembly, name), requiredLanguages);
        }
    }

    private static TranslationTableReport LoadLanguages(TranslationTableReport report, string owner, string identity,
        string prefix, string[] names, Func<string, string?> read, IEnumerable<string>? requiredLanguages)
    {
        var languageFiles = new List<(string LanguageCode, string ResourceName)>();
        Array.Sort(names, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < names.Length; i++)
        {
            string name = names[i];
            if (name.Length <= prefix.Length + 5 || !name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                !name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string suffix = name.Substring(prefix.Length, name.Length - prefix.Length - 5);
            if (LocalizationLanguages.TryGetCanonicalCode(suffix, out var canonical))
            {
                languageFiles.Add((canonical, name));
            }
        }

        if (languageFiles.Count == 0)
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingResource, string.Empty, string.Empty,
                "no '<language>.json' resources matched prefix '" + prefix + "'");
            return report;
        }

        var merged = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        bool anyParsed = false;
        for (int i = 0; i < languageFiles.Count; i++)
        {
            var (langCode, resName) = languageFiles[i];
            string? json = read(resName);
            if (json == null) continue;

            if (MergeFlatLanguageJson(report, merged, langCode, json))
            {
                anyParsed = true;
            }
        }

        if (!anyParsed)
        {
            return report;
        }

        if (merged.Count == 0)
        {
            report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.EmptyTable, string.Empty, string.Empty,
                "translation table is empty");
            if (report.Succeeded) LoadedSources.Add(BuildDedupKey(owner, identity));
            return report;
        }

        if (ApplyTable(report, merged, owner, requiredLanguages) && report.Succeeded)
        {
            LoadedSources.Add(BuildDedupKey(owner, identity));
        }
        return report;
    }

    internal static TranslationTableReport LoadDirectoryByLanguageCore(
        string directoryPath,
        IEnumerable<string>? requiredLanguages,
        string ownerModGuid)
    {
        string owner = NormalizeOwner(ownerModGuid);
        var report = new TranslationTableReport(directoryPath ?? string.Empty, owner);
        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingFile, string.Empty, string.Empty,
                "translation directory path is empty");
            return report;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(directoryPath);
        }
        catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingFile, string.Empty, string.Empty,
                "translation directory path is invalid: " + ex.Message);
            return report;
        }

        if (!Directory.Exists(fullPath))
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingFile, string.Empty, string.Empty,
                "directory '" + fullPath + "' was not found");
            return report;
        }

        string identity = "dir-lang:" + fullPath;
        lock (LoadSync)
        {
            if (IsAlreadyLoaded(report, owner, identity))
            {
                return report;
            }

            string[] files;
            try { files = Directory.GetFiles(fullPath, "*.json", SearchOption.TopDirectoryOnly); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingFile, string.Empty, string.Empty,
                    "cannot enumerate translation directory '" + fullPath + "': " + ex.Message);
                return report;
            }
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            var merged = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            bool anyFound = false;
            bool anyParsed = false;
            for (int i = 0; i < files.Length; i++)
            {
                string fileName = Path.GetFileNameWithoutExtension(files[i]);
                if (!LocalizationLanguages.TryGetCanonicalCode(fileName, out var canonical))
                {
                    continue;
                }

                anyFound = true;
                string json;
                try
                {
                    json = File.ReadAllText(files[i], Encoding.UTF8);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
                {
                    report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingFile, string.Empty, canonical,
                        "file '" + files[i] + "' could not be read: " + ex.Message);
                    continue;
                }

                if (MergeFlatLanguageJson(report, merged, canonical, json))
                {
                    anyParsed = true;
                }
            }

            if (!anyFound)
            {
                report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.MissingFile, string.Empty, string.Empty,
                    "no '<language>.json' files were found in '" + fullPath + "'");
                return report;
            }

            if (!anyParsed)
            {
                return report;
            }

            if (merged.Count == 0)
            {
                report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.EmptyTable, string.Empty, string.Empty,
                    "translation table is empty");
                if (report.Succeeded) LoadedSources.Add(BuildDedupKey(owner, identity));
                return report;
            }

            if (ApplyTable(report, merged, owner, requiredLanguages) && report.Succeeded)
            {
                LoadedSources.Add(BuildDedupKey(owner, identity));
            }
        }

        return report;
    }

    internal static TranslationTableReport LoadFileCore(string path, IEnumerable<string>? requiredLanguages, string ownerModGuid)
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

        var report = new TranslationTableReport(hasPath ? fullPath : path ?? string.Empty, owner);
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

            if (ApplyJson(report, json, owner, requiredLanguages) && report.Succeeded)
            {
                LoadedSources.Add(BuildDedupKey(owner, identity));
            }
        }

        return report;
    }

    internal static TranslationTableReport LoadTableCore<TTranslations>(IEnumerable<KeyValuePair<string, TTranslations>> table,
        IEnumerable<string>? requiredLanguages, string ownerModGuid, string? source)
        where TTranslations : IReadOnlyDictionary<string, string>
    {
        string owner = NormalizeOwner(ownerModGuid);
        bool hasSource = !string.IsNullOrWhiteSpace(source);
        string label = hasSource ? source!.Trim() : DefaultTableSource;
        var report = new TranslationTableReport(label, owner);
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

            if (ApplyTable(report, items, owner, requiredLanguages) && report.Succeeded)
            {
                LoadedSources.Add(BuildDedupKey(owner, identity));
            }
        }

        return report;
    }

    private static bool MergeFlatLanguageJson(
        TranslationTableReport report,
        Dictionary<string, Dictionary<string, string>> merged,
        string languageCode,
        string json)
    {
        Dictionary<string, string> flat;
        try
        {
            flat = TranslationJsonParser.ParseFlat(json);
        }
        catch (TranslationJsonFormatException ex)
        {
            report.AddIssue(TranslationIssueSeverity.Error, ex.Kind, string.Empty, languageCode, ex.Message);
            return false;
        }
        catch (FormatException ex)
        {
            report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.InvalidJson, string.Empty, languageCode, ex.Message);
            return false;
        }

        foreach (var pair in flat)
        {
            if (!merged.TryGetValue(pair.Key, out var perLang))
            {
                perLang = new Dictionary<string, string>(StringComparer.Ordinal);
                merged[pair.Key] = perLang;
            }

            perLang[languageCode] = pair.Value;
        }

        return true;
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

    private static bool ApplyJson(TranslationTableReport report, string json, string owner,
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

        return ApplyTable(report, table, owner, requiredLanguages);
    }

    private static bool ApplyTable<TTranslations>(TranslationTableReport report,
        IEnumerable<KeyValuePair<string, TTranslations>> table, string owner,
        IEnumerable<string>? requiredLanguages) where TTranslations : IReadOnlyDictionary<string, string>
    {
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

            var final = new List<LanguageText>();
            var finalIds = new HashSet<int>();
            var warnedBlankIds = new HashSet<int>();
            foreach (LanguageText item in declared)
            {
                if (!string.IsNullOrWhiteSpace(item.Value))
                {
                    final.Add(item);
                    finalIds.Add(item.Id);
                    continue;
                }

                warnedBlankIds.Add(item.Id);
                report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.MissingTranslation, key, item.Code,
                    "text is blank");
            }

            foreach (LanguageRef requiredLanguage in required)
            {
                if (finalIds.Contains(requiredLanguage.Id) || warnedBlankIds.Contains(requiredLanguage.Id))
                {
                    continue;
                }

                report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.MissingTranslation, key, requiredLanguage.Code,
                    "missing required translation");
            }

            if (final.Count == 0)
            {
                report.AddIssue(TranslationIssueSeverity.Error, TranslationIssueKind.NoUsableTranslation, key, string.Empty,
                    "entry has no usable translation");
                report.SkippedEntryCount++;
                continue;
            }

            LanguageText reference = final[0];
            if (!TryCollectFormatMask(reference.Value, out ulong referenceMask))
            {
                report.AddIssue(TranslationIssueSeverity.Warning, TranslationIssueKind.MalformedFormat, key, reference.Code,
                    "malformed '{' or '}' format braces");
            }
            else
            {
                foreach (LanguageText item in final)
                {
                    if (item.Id == reference.Id)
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
                            "format placeholders do not match " + reference.Code);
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
