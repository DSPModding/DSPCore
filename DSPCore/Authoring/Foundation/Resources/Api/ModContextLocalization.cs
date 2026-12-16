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
/// 绑定到单个模组的嵌入 JSON 翻译表入口。
/// Embedded JSON translation-table entry bound to one mod.
/// </summary>
public sealed class ModLocalization
{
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
    /// 从模组程序集的嵌入资源加载两层级 JSON 翻译表并登记，返回统计与问题明细。
    /// Loads a two-level JSON translation table from an embedded resource of the mod assembly, registers it, and returns statistics and issues.
    /// </summary>
    /// <param name="resourceName">嵌入资源的 manifest 名称。Manifest resource name of the embedded resource.</param>
    /// <param name="assembly">提供资源的程序集；为空时使用模组程序集。Assembly providing the resource; defaults to the mod assembly.</param>
    /// <param name="fallback">缺失译文时使用的回退语言代码。Fallback language code used for missing translations.</param>
    /// <param name="requiredLanguages">必须提供的语言代码集合；缺失时用回退译文补齐。Language codes that must be present; missing ones are filled from the fallback text.</param>
    /// <returns>本次加载的统计与问题明细。Statistics and issue details for this load.</returns>
    public TranslationTableReport LoadEmbedded(string resourceName, Assembly? assembly = null, string fallback = "enUS",
        IEnumerable<string>? requiredLanguages = null)
    {
        return LocalizationTable.LoadEmbeddedCore(resourceName, assembly ?? mod.Assembly, fallback, requiredLanguages, mod.Guid);
    }

    /// <summary>
    /// 从翻译文件读取两层级 JSON 翻译表并登记；相对路径按模组资源根解析。
    /// Loads a two-level JSON translation table from a file and registers it; relative paths resolve against the mod asset root.
    /// </summary>
    /// <param name="path">翻译文件路径；相对路径按模组资源根解析。Translation file path; relative paths resolve against the mod asset root.</param>
    /// <param name="fallback">缺失译文时使用的回退语言代码。Fallback language code used for missing translations.</param>
    /// <param name="requiredLanguages">必须提供的语言代码集合；缺失时用回退译文补齐。Language codes that must be present; missing ones are filled from the fallback text.</param>
    /// <returns>本次加载的统计与问题明细。Statistics and issue details for this load.</returns>
    public TranslationTableReport LoadFile(string path, string fallback = "enUS", IEnumerable<string>? requiredLanguages = null)
    {
        string resolved = path;
        if (!string.IsNullOrWhiteSpace(path) && !Path.IsPathRooted(path) && !string.IsNullOrWhiteSpace(mod.RootPath))
        {
            resolved = Path.Combine(mod.RootPath, path);
        }

        return LocalizationTable.LoadFileCore(resolved, fallback, requiredLanguages, mod.Guid);
    }

    /// <summary>
    /// 从内存字典加载两层级翻译表并登记，返回统计与问题明细。
    /// Loads a two-level translation table from an in-memory dictionary, registers it, and returns statistics and issues.
    /// </summary>
    /// <typeparam name="TTranslations">词条的语言映射类型。Language map type of one entry.</typeparam>
    /// <param name="table">词条键到语言映射的表。Table mapping entry keys to language maps.</param>
    /// <param name="fallback">缺失译文时使用的回退语言代码。Fallback language code used for missing translations.</param>
    /// <param name="requiredLanguages">必须提供的语言代码集合；缺失时用回退译文补齐。Language codes that must be present; missing ones are filled from the fallback text.</param>
    /// <param name="source">可选来源标识，用于问题报告和重复调用去重。Optional source label used in reports and duplicate-call deduplication.</param>
    /// <returns>本次加载的统计与问题明细。Statistics and issue details for this load.</returns>
    public TranslationTableReport LoadTable<TTranslations>(IEnumerable<KeyValuePair<string, TTranslations>> table,
        string fallback = "enUS", IEnumerable<string>? requiredLanguages = null, string? source = null)
        where TTranslations : IReadOnlyDictionary<string, string>
    {
        return LocalizationTable.LoadTableCore(table, fallback, requiredLanguages, mod.Guid, source);
    }
}
