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
    public static IReadOnlyList<string> OfficialLanguages { get; } = System.Array.AsReadOnly(LocalizationLanguages.OfficialCodes);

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

    /// <summary>
    /// 显式声明当前模组的原生默认语言，供玩家翻译回退顺序中的「模组原生语言」槽位使用。
    /// Explicitly declares this mod's native default language for the "mod" slot in the player's translation fallback order.
    /// </summary>
    public ModLocalization SetDefaultLanguage(string language)
    {
        DspCore.Resources.RegisterModDefaultLanguage(mod.Guid, language);
        return this;
    }

    /// <summary>
    /// 从附属资源 DLL（如 <c>MyMod.Resource.dll</c>）按语言加载嵌入的扁平单语 JSON（如 <c>MyMod.Resource.Locale.zh-CN.json</c>）。
    /// Loads embedded per-language flat JSON files (such as <c>MyMod.Resource.Locale.zh-CN.json</c>) from a companion resource DLL like <c>MyMod.Resource.dll</c>.
    /// </summary>
    public TranslationTableReport LoadResourceAssemblyByLanguage(
        string dllPathOrFileName,
        string resourcePrefix,
        string? defaultLanguage = null,
        IEnumerable<string>? requiredLanguages = null)
    {
        return TranslationTableLoader.LoadResourceAssemblyByLanguageCore(
            dllPathOrFileName,
            resourcePrefix,
            mod.Assembly,
            mod.RootPath,
            defaultLanguage,
            requiredLanguages,
            mod.Guid);
    }

    /// <summary>
    /// 从已加载程序集的嵌入资源按语言加载扁平单语 JSON 文件（例如 <c>MyMod.Resource.Locale.zh-CN.json</c>）。
    /// Loads embedded per-language flat JSON files (such as <c>MyMod.Resource.Locale.zh-CN.json</c>) from an already loaded assembly.
    /// </summary>
    public TranslationTableReport LoadEmbeddedByLanguage(
        string resourcePrefix,
        Assembly? assembly = null,
        string? defaultLanguage = null,
        IEnumerable<string>? requiredLanguages = null)
    {
        return TranslationTableLoader.LoadEmbeddedByLanguageCore(
            resourcePrefix,
            assembly ?? mod.Assembly,
            defaultLanguage,
            requiredLanguages,
            mod.Guid);
    }

    /// <summary>
    /// 从本地目录按语言加载扁平单语 JSON 文件（例如 <c>zh-CN.json</c>、<c>en-US.json</c>）；相对路径按模组资源根解析。
    /// Loads per-language flat JSON files (such as <c>zh-CN.json</c>, <c>en-US.json</c>) from a local directory; relative paths resolve against the mod asset root.
    /// </summary>
    public TranslationTableReport LoadDirectoryByLanguage(
        string directoryPath,
        string? defaultLanguage = null,
        IEnumerable<string>? requiredLanguages = null)
    {
        string resolved = directoryPath;
        if (!string.IsNullOrWhiteSpace(directoryPath) && !Path.IsPathRooted(directoryPath) && !string.IsNullOrWhiteSpace(mod.RootPath))
        {
            resolved = Path.Combine(mod.RootPath, directoryPath);
        }

        return TranslationTableLoader.LoadDirectoryByLanguageCore(resolved, defaultLanguage, requiredLanguages, mod.Guid);
    }

    /// <summary>
    /// 从模组程序集的嵌入资源加载两层级 JSON 翻译表并登记，返回统计与问题明细。
    /// Loads a two-level JSON translation table from an embedded resource of the mod assembly, registers it, and returns statistics and issues.
    /// </summary>
    public TranslationTableReport LoadEmbedded(string resourceName, Assembly? assembly = null, string? fallback = null,
        IEnumerable<string>? requiredLanguages = null)
    {
        return TranslationTableLoader.LoadEmbeddedCore(resourceName, assembly ?? mod.Assembly, fallback, requiredLanguages, mod.Guid);
    }

    /// <summary>
    /// 从翻译文件读取两层级 JSON 翻译表并登记；相对路径按模组资源根解析。
    /// Loads a two-level JSON translation table from a file and registers it; relative paths resolve against the mod asset root.
    /// </summary>
    public TranslationTableReport LoadFile(string path, string? fallback = null, IEnumerable<string>? requiredLanguages = null)
    {
        string resolved = path;
        if (!string.IsNullOrWhiteSpace(path) && !Path.IsPathRooted(path) && !string.IsNullOrWhiteSpace(mod.RootPath))
        {
            resolved = Path.Combine(mod.RootPath, path);
        }

        return TranslationTableLoader.LoadFileCore(resolved, fallback, requiredLanguages, mod.Guid);
    }

    /// <summary>
    /// 从内存字典加载两层级翻译表并登记，返回统计与问题明细。
    /// Loads a two-level translation table from an in-memory dictionary, registers it, and returns statistics and issues.
    /// </summary>
    public TranslationTableReport LoadTable<TTranslations>(IEnumerable<KeyValuePair<string, TTranslations>> table,
        string? fallback = null, IEnumerable<string>? requiredLanguages = null, string? source = null)
        where TTranslations : IReadOnlyDictionary<string, string>
    {
        return TranslationTableLoader.LoadTableCore(table, fallback, requiredLanguages, mod.Guid, source);
    }
}
