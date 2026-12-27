using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace DSPCore;

public sealed partial class ModContext
{
    private ModLocalization? localization;

    /// <summary>
    /// 绑定当前模组的翻译表入口，自动带入所属模组 GUID、程序集和资源根。
    /// Translation-table entry bound to this mod that supplies its GUID, assembly, and asset root automatically.
    /// </summary>
    public ModLocalization Localization => localization ??= new ModLocalization(this);
}

/// <summary>
/// 绑定到单个模组的 JSON 翻译表入口，支持按语言分文件（推荐搭配附属资源 DLL）与两层级 JSON。
/// JSON translation-table entry bound to one mod, supporting per-language flat JSON files (recommended in a companion resource DLL) and two-level JSON.
/// </summary>
public sealed class ModLocalization
{
    /// <summary>获取游戏官方支持的语言代码。Gets the language codes officially supported by the game.</summary>
    public static IReadOnlyList<string> OfficialLanguages { get; } = Array.AsReadOnly(LocalizationLanguages.OfficialCodes);

    private readonly ModContext mod;

    internal ModLocalization(ModContext mod)
    {
        this.mod = mod;
    }

    /// <summary>
    /// 当前入口自动带入的所属模组 GUID。
    /// Owning mod GUID supplied automatically by this entry.
    /// </summary>
    public string OwnerModGuid => mod.Guid;

    /// <summary>按嵌入资源前缀或本地目录加载各语言文件，也可指定单个双层 JSON 文件或资源名。Loads per-language JSON by embedded prefix or directory, or a single two-level JSON file or manifest resource.</summary>
    public ModLocalization Load(string source)
    {
        source = ModContext.RequireText(source, nameof(source));
        var path = ResourcePaths.Combine(mod.RootPath, source);
        if (source.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            if (!File.Exists(path) && Array.IndexOf(mod.ResourceAssembly.GetManifestResourceNames(), source) >= 0)
                return Report(LoadEmbedded(source));
            return Report(LoadFile(source));
        }

        if (source.IndexOf('/') >= 0 || source.IndexOf('\\') >= 0 || Directory.Exists(path))
            return Report(LoadDirectoryByLanguage(source));

        return Report(LoadEmbeddedByLanguage(ResourcePaths.ManifestPrefix(source)));
    }

    /// <summary>从独立来源加载双层 JSON 文件或按语言分开的目录。Loads one two-level JSON table or a folder of language files from a resource source.</summary>
    public ModLocalization Load(ResourceSource source, string path)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        return Report(TranslationTableLoader.LoadSource(source, source.Relative(path), mod.Guid));
    }

    /// <summary>按词条键和语言码加载内存词表，将校验问题写入模组诊断。Loads a table keyed by text key then language code and reports validation issues under this mod.</summary>
    public ModLocalization LoadTable<TTranslations>(IEnumerable<KeyValuePair<string, TTranslations>> table)
        where TTranslations : IReadOnlyDictionary<string, string> => Report(LoadTable(table, requiredLanguages: null));

    /// <summary>按语言名添加一个词条，未提供或空白的译文保留原值。Adds one key with named translations, preserving existing text for omitted or blank languages.</summary>
    public ModLocalization Add(string key, string? en = null, string? zh = null, string? ja = null, string? fr = null,
        string? de = null, string? ko = null, string? es = null, string? ru = null)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("A translation key is required.", nameof(key));
        if (en != null) mod.Resources.Text(key, "en-US", en);
        if (zh != null) mod.Resources.Text(key, "zh-CN", zh);
        if (ja != null) mod.Resources.Text(key, "ja-JA", ja);
        if (fr != null) mod.Resources.Text(key, "fr-FR", fr);
        if (de != null) mod.Resources.Text(key, "de-DE", de);
        if (ko != null) mod.Resources.Text(key, "ko-KO", ko);
        if (es != null) mod.Resources.Text(key, "es-ES", es);
        if (ru != null) mod.Resources.Text(key, "ru-RU", ru);
        return this;
    }

    /// <summary>设置一种语言的多条译文，跳过空白键和空白译文。Sets multiple translations for one language, skipping blank keys and values.</summary>
    public ModLocalization SetTexts(string language, IReadOnlyDictionary<string, string> translations)
    {
        mod.Resources.Text(language, translations);
        return this;
    }

    private ModLocalization Report(TranslationTableReport report)
    {
        foreach (var issue in report.Issues)
        {
            var code = "localization." + issue.Kind;
            if (issue.Severity == TranslationIssueSeverity.Error)
                mod.Error(code, issue.ToString(), report.Source);
            else
                mod.Warn(code, issue.ToString(), report.Source);
        }
        return this;
    }

    /// <summary>
    /// 从附属资源 DLL（如 <c>MyMod.Resource.dll</c>）按语言加载嵌入的扁平单语 JSON（如 <c>MyMod.Resource.Locale.zh-CN.json</c>）。
    /// Loads embedded per-language flat JSON files (such as <c>MyMod.Resource.Locale.zh-CN.json</c>) from a companion resource DLL like <c>MyMod.Resource.dll</c>.
    /// </summary>
    internal TranslationTableReport LoadResourceAssemblyByLanguage(
        string dllPathOrFileName,
        string resourcePrefix,
        IEnumerable<string>? requiredLanguages = null)
    {
        return TranslationTableLoader.LoadResourceAssemblyByLanguageCore(
            dllPathOrFileName,
            resourcePrefix,
            mod.Assembly,
            mod.RootPath,
            requiredLanguages,
            mod.Guid);
    }

    /// <summary>
    /// 从已加载程序集的嵌入资源按语言加载扁平单语 JSON 文件（例如 <c>MyMod.Resource.Locale.zh-CN.json</c>）。
    /// Loads embedded per-language flat JSON files (such as <c>MyMod.Resource.Locale.zh-CN.json</c>) from an already loaded assembly.
    /// </summary>
    internal TranslationTableReport LoadEmbeddedByLanguage(
        string resourcePrefix,
        Assembly? assembly = null,
        IEnumerable<string>? requiredLanguages = null)
    {
        return TranslationTableLoader.LoadEmbeddedByLanguageCore(
            resourcePrefix,
            assembly ?? mod.ResourceAssembly,
            requiredLanguages,
            mod.Guid);
    }

    /// <summary>
    /// 从本地目录按语言加载扁平单语 JSON 文件（例如 <c>zh-CN.json</c>、<c>en-US.json</c>）；相对路径按模组资源根解析。
    /// Loads per-language flat JSON files (such as <c>zh-CN.json</c>, <c>en-US.json</c>) from a local directory; relative paths resolve against the mod asset root.
    /// </summary>
    internal TranslationTableReport LoadDirectoryByLanguage(
        string directoryPath,
        IEnumerable<string>? requiredLanguages = null)
    {
        string resolved = directoryPath;
        if (!string.IsNullOrWhiteSpace(directoryPath) && !Path.IsPathRooted(directoryPath) && !string.IsNullOrWhiteSpace(mod.RootPath))
        {
            resolved = Path.Combine(mod.RootPath, directoryPath);
        }

        return TranslationTableLoader.LoadDirectoryByLanguageCore(resolved, requiredLanguages, mod.Guid);
    }

    /// <summary>
    /// 从模组程序集的嵌入资源加载两层级 JSON 翻译表并登记，返回统计与问题明细。
    /// Loads a two-level JSON translation table from an embedded resource of the mod assembly, registers it, and returns statistics and issues.
    /// </summary>
    internal TranslationTableReport LoadEmbedded(string resourceName, Assembly? assembly = null,
        IEnumerable<string>? requiredLanguages = null)
    {
        return TranslationTableLoader.LoadEmbeddedCore(resourceName, assembly ?? mod.ResourceAssembly, requiredLanguages, mod.Guid);
    }

    /// <summary>
    /// 从翻译文件读取两层级 JSON 翻译表并登记；相对路径按模组资源根解析。
    /// Loads a two-level JSON translation table from a file and registers it; relative paths resolve against the mod asset root.
    /// </summary>
    internal TranslationTableReport LoadFile(string path, IEnumerable<string>? requiredLanguages = null)
    {
        string resolved = path;
        if (!string.IsNullOrWhiteSpace(path) && !Path.IsPathRooted(path) && !string.IsNullOrWhiteSpace(mod.RootPath))
        {
            resolved = Path.Combine(mod.RootPath, path);
        }

        return TranslationTableLoader.LoadFileCore(resolved, requiredLanguages, mod.Guid);
    }

    /// <summary>
    /// 从内存字典加载两层级翻译表并登记，返回统计与问题明细。
    /// Loads a two-level translation table from an in-memory dictionary, registers it, and returns statistics and issues.
    /// </summary>
    internal TranslationTableReport LoadTable<TTranslations>(IEnumerable<KeyValuePair<string, TTranslations>> table,
        IEnumerable<string>? requiredLanguages = null, string? source = null)
        where TTranslations : IReadOnlyDictionary<string, string>
    {
        return TranslationTableLoader.LoadTableCore(table, requiredLanguages, mod.Guid, source);
    }
}
