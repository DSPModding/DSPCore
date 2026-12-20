using System.Collections.Generic;
using DSPCore;

namespace ExampleMod;

/// <summary>从嵌入资源、文件或内存字典加载两层级 JSON 翻译表。Loads two-level JSON translation tables from an embedded resource, a file, or an in-memory dictionary.</summary>
public static class EmbeddedTranslationExample
{
    /// <summary>在 Awake 阶段登记翻译并读取统计和问题明细。Registers translations during Awake and reads statistics and issue details.</summary>
    public static void Load(ModContext mod)
    {
        TranslationTableReport report = mod.Localization.LoadEmbedded(
            "ExampleMod.Locale.translations.json",
            fallback: "enUS",
            requiredLanguages: ModLocalization.OfficialLanguages);

        if (!report.Succeeded)
        {
            foreach (TranslationTableIssue issue in report.Issues)
            {
                if (issue.Severity == TranslationIssueSeverity.Error)
                {
                    // 把错误明细写入日志或错误面板。
                    _ = issue.ToString();
                }
            }
        }

        // 相对路径按模组资源根解析，同一路径重复调用会跳过。
        mod.Localization.LoadFile("Locale/extra.json", fallback: "enUS");

        // 内存字典与文件和嵌入资源共用同一套回退、校验和统计规则。
        TranslationTableReport tableReport = mod.Localization.LoadTable(
            new Dictionary<string, Dictionary<string, string>>
            {
                ["ExampleMachines"] = new() { ["enUS"] = "Example Machines", ["zhCN"] = "示例机器" },
                ["ExampleCount"] = new() { ["enUS"] = "{0} machines", ["zhCN"] = "{0} 台机器" }
            },
            fallback: "enUS",
            requiredLanguages: new[] { "enUS", "zhCN" },
            source: "inline-labels");

        _ = tableReport.RegisteredEntryCount;
    }
}
