using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void TranslationTableTests()
    {
        ParserTests();
        TableLoadTests();
        FallbackAndFormatTests();
        InvalidFallbackTests();
        DeduplicationTests();
        FileLoadTests();
        EmbeddedLoadTests();
    }

    private static void ParserTests()
    {
        var parsed = TranslationJsonParser.Parse(
            "\uFEFF { \"greeting\" : { \"enUS\" : \"Hello\\n\\u4e16\\u754c\", \"zh_CN\" : \"你好\" }, \"empty\" : { } } ");
        Equal(2, parsed.Count, "parsed entry count");
        Equal("Hello\n世界", parsed["greeting"]["enUS"], "parsed escapes and unicode");
        Equal("你好", parsed["greeting"]["zh_CN"], "parsed language alias key");
        Equal(0, parsed["empty"].Count, "parsed empty entry");
        Equal(0, TranslationJsonParser.Parse("{}").Count, "parsed empty root");

        Reject<FormatException>(() => TranslationJsonParser.Parse("{\"a\":{\"enUS\":\"x\"},\"a\":{\"enUS\":\"y\"}}"));
        Reject<FormatException>(() => TranslationJsonParser.Parse("{\"a\":{\"enUS\":\"x\",\"enUS\":\"y\"}}"));
        Reject<FormatException>(() => TranslationJsonParser.Parse("{\"a\":{\"enUS\":\"x\"}} trailing"));
        Reject<FormatException>(() => TranslationJsonParser.Parse("{\"a\":{\"enUS\":{\"nested\":\"x\"}}}"));
        Reject<FormatException>(() => TranslationJsonParser.Parse("{\"a\":{\"enUS\":\"bad\\q\"}}"));
        Reject<FormatException>(() => TranslationJsonParser.Parse("{\"a\":{\"enUS\":\"x\"}"));
        Reject<FormatException>(() => TranslationJsonParser.Parse(""));
        Reject<FormatException>(() => TranslationJsonParser.Parse("[]"));
    }

    private static void TableLoadTests()
    {
        var table = new Dictionary<string, Dictionary<string, string>>
        {
            ["tt.machine"] = new()
            {
                ["enUS"] = "Machine {0}",
                ["zh_CN"] = "机器 {0}",
                ["1031"] = "Maschine {0}",
                ["ja-JP"] = "機械 {{0}} {0}"
            },
            ["tt.plain"] = new() { ["en-US"] = "Plain", ["zhCN"] = "普通" },
            ["tt.blank-zh"] = new() { ["enUS"] = "Fallback text", ["zhCN"] = "   " }
        };

        var report = LocalizationTable.LoadTable(table, fallback: "enUS", requiredLanguages: new[] { "enUS", "zhCN", "frFR", "1049" },
            ownerModGuid: "tt-mod-a");
        True(report.Succeeded, "table load succeeds without errors");
        False(report.AlreadyLoaded, "first table load is not deduplicated");
        Equal("table", report.Source, "default table source label");
        Equal("enUS", report.FallbackLanguage, "fallback language reported");
        Equal("tt-mod-a", report.OwnerModGuid, "owner reported");
        Equal(3, report.EntryCount, "entry count");
        Equal(3, report.RegisteredEntryCount, "registered entry count");
        Equal(7, report.RegisteredTextCount, "only actually provided non-blank translations are registered");
        Equal(0, report.FallbackTextCount, "no load-time fallback baking; runtime fallback chain resolves missing entries");
        Equal(0, report.SkippedEntryCount, "skipped entry count");
        Equal(0, report.ErrorCount, "error count");
        Equal(7, report.WarningCount, "missing translation warnings");
        True(report.Issues.All(issue => issue.Kind == TranslationIssueKind.MissingTranslation && issue.Severity == TranslationIssueSeverity.Warning),
            "only missing translation warnings");

        Equal("机器 {0}", ModResources.Translate("tt.machine", "zhCN"), "underscore language alias");
        Equal("Maschine {0}", ModResources.Translate("tt.machine", "deDE"), "numeric LCID alias");
        False(ModResources.TryTranslate("tt.machine", out _, "frFR"), "missing language is not baked at load time");
        True(DspCore.Resources.TryTranslateWithFallback("tt.machine", Localization.LCID_FRFR, out var frFallback) && frFallback == "Machine {0}",
            "missing language resolves through runtime fallback chain");
        Equal("機械 {{0}} {0}", ModResources.Translate("tt.machine", "ja-JP"), "escaped braces text registered");
        Equal("Plain", ModResources.Translate("tt.plain", "en-US"), "hyphen language alias");
        Equal("普通", ModResources.Translate("tt.plain", "zhCN"), "compact language alias");
        False(ModResources.TryTranslate("tt.blank-zh", out _, "zhCN"), "blank entry is not baked at load time");
        True(DspCore.Resources.TryTranslateWithFallback("tt.blank-zh", Localization.LCID_ZHCN, out var zhFallback) && zhFallback == "Fallback text",
            "blank entry resolves through runtime fallback chain");
    }

    private static void FallbackAndFormatTests()
    {
        var report = LocalizationTable.LoadTable(new Dictionary<string, Dictionary<string, string>>
        {
            ["tt.mismatch"] = new() { ["enUS"] = "{0} and {1}", ["zhCN"] = "{0}" },
            ["tt.malformed"] = new() { ["enUS"] = "{0", ["zhCN"] = "{0}" },
            ["tt.escaped"] = new() { ["enUS"] = "{{0}} {0}", ["zhCN"] = "{{0}} {0}" },
            ["tt.unknown"] = new() { ["enUS"] = "Known", ["xx"] = "?" },
            ["tt.alias"] = new() { ["enUS"] = "One", ["1033"] = "Two", ["zhCN"] = "中文" },
            [" "] = new() { ["enUS"] = "blank key" },
            ["tt.empty"] = new()
        }, fallback: "enUS", ownerModGuid: "tt-mod-c");

        False(report.Succeeded, "entry level errors fail the report");
        Equal(7, report.EntryCount, "entry count");
        Equal(5, report.RegisteredEntryCount, "registered entry count");
        Equal(9, report.RegisteredTextCount, "registered text count");
        Equal(2, report.SkippedEntryCount, "skipped entry count");
        Equal(2, report.ErrorCount, "error count");
        Equal(4, report.WarningCount, "warning count");

        var mismatch = report.Issues.Single(issue => issue.Kind == TranslationIssueKind.PlaceholderMismatch);
        Equal("tt.mismatch", mismatch.Key, "mismatch key");
        Equal("zhCN", mismatch.Language, "mismatch language");
        Equal(TranslationIssueSeverity.Warning, mismatch.Severity, "mismatch severity");

        var malformed = report.Issues.Single(issue => issue.Kind == TranslationIssueKind.MalformedFormat);
        Equal("tt.malformed", malformed.Key, "malformed key");
        Equal("enUS", malformed.Language, "malformed reference language");

        var unknown = report.Issues.Single(issue => issue.Kind == TranslationIssueKind.UnknownLanguage);
        Equal("tt.unknown", unknown.Key, "unknown language key");
        Equal("xx", unknown.Language, "unknown language code");

        var duplicate = report.Issues.Single(issue => issue.Kind == TranslationIssueKind.DuplicateLanguage);
        Equal("tt.alias", duplicate.Key, "duplicate language key");
        Equal("1033", duplicate.Language, "duplicate language code");

        var emptyKey = report.Issues.Single(issue => issue.Kind == TranslationIssueKind.EmptyKey);
        Equal(TranslationIssueSeverity.Error, emptyKey.Severity, "empty key severity");

        var emptyEntry = report.Issues.Single(issue => issue.Kind == TranslationIssueKind.MissingFallback);
        Equal("tt.empty", emptyEntry.Key, "empty entry key");
        Equal(TranslationIssueSeverity.Error, emptyEntry.Severity, "empty entry severity");
        True(report.Issues.All(issue => issue.Kind != TranslationIssueKind.MalformedFormat || issue.Key != "tt.escaped"),
            "escaped braces are not malformed");

        Equal("Two", ModResources.Translate("tt.alias", "enUS"), "later duplicate language wins");
        Equal("中文", ModResources.Translate("tt.alias", "zhCN"), "other language kept");
        Equal("Known", ModResources.Translate("tt.unknown", "enUS"), "known language registered");
        Equal("{{0}} {0}", ModResources.Translate("tt.escaped", "zhCN"), "escaped braces text registered");
        True(ModResources.TryTranslate("tt.escaped", out _, "enUS"), "escaped entry registered");
        False(ModResources.TryTranslate("tt.empty", out _, "enUS"), "empty entry not registered");
        False(ModResources.TryTranslate("tt.unknown", out _, "xx"), "unknown language not registered");
        Contains(mismatch.ToString(), "PlaceholderMismatch", "issue text names the kind");
    }

    private static void InvalidFallbackTests()
    {
        var table = new Dictionary<string, Dictionary<string, string>> { ["tt.fb"] = new() { ["enUS"] = "Text" } };
        var invalid = LocalizationTable.LoadTable(table, fallback: "xx", ownerModGuid: "tt-mod-d");
        False(invalid.Succeeded, "invalid fallback fails");
        True(invalid.Issues.Any(issue => issue.Kind == TranslationIssueKind.InvalidFallback && issue.Severity == TranslationIssueSeverity.Error),
            "invalid fallback error issue");
        Equal(0, invalid.RegisteredTextCount, "invalid fallback registers nothing");
        False(ModResources.TryTranslate("tt.fb", out _, "enUS"), "invalid fallback never registers");

        var valid = LocalizationTable.LoadTable(table, fallback: "enUS", ownerModGuid: "tt-mod-d");
        False(valid.AlreadyLoaded, "failed load is not cached for deduplication");
        True(valid.Succeeded, "same table loads with a valid fallback");
        Equal(1, valid.RegisteredTextCount, "valid fallback registers the text");

        var missingFallback = LocalizationTable.LoadTable(new Dictionary<string, Dictionary<string, string>>
        {
            ["tt.only-zh"] = new() { ["zhCN"] = "仅中文" },
            ["tt.blank-fallback"] = new() { ["enUS"] = " ", ["zhCN"] = "中文" }
        }, fallback: "enUS", requiredLanguages: new[] { "enUS", "zhCN" }, ownerModGuid: "tt-mod-b");
        True(missingFallback.Succeeded, "missing fallback produces warnings rather than failing a valid non-English mod");
        Equal(0, missingFallback.ErrorCount, "no errors when other languages exist");
        Equal(2, missingFallback.WarningCount, "missing required language warnings recorded");
        Equal(2, missingFallback.RegisteredEntryCount, "other languages still register");
        Equal(2, missingFallback.RegisteredTextCount, "only present languages register");
        True(missingFallback.Issues.All(issue => issue.Kind == TranslationIssueKind.MissingTranslation && issue.Language == "enUS"),
            "missing translation warnings name the missing language");
        False(ModResources.TryTranslate("tt.only-zh", out _, "enUS"), "no fallback text baked at load time");
        Equal("仅中文", ModResources.Translate("tt.only-zh", "zhCN"), "existing language kept");
        Equal("中文", ModResources.Translate("tt.blank-fallback", "zhCN"), "other language kept when fallback is blank");

        // 日语单语模组：测试玩家自定义回退顺序（mod / 语言顺序 / key 提前截断）与参数化 Translate(args)。
        var jpOnly = LocalizationTable.LoadTable(new Dictionary<string, Dictionary<string, string>>
        {
            ["jp.drill.name"] = new() { ["ja-JA"] = "レーザードリル {0} ({1})" }
        }, fallback: "ja-JA", ownerModGuid: "tt-mod-jp");
        True(jpOnly.Succeeded, "Japanese-only mod loads cleanly with zero errors");

        var originalOrder = LocalizationFallbackPolicy.GetActiveOrderString();
        try
        {
            // 默认顺序：mod 排前面，中文玩家能看到作者原生日语文本。
            LocalizationFallbackPolicy.SetActiveOrder("mod,en-US,zh-CN,key");
            True(DspCore.Resources.TryTranslateWithFallback("jp.drill.name", Localization.LCID_ZHCN, out var jpText) && jpText == "レーザードリル {0} ({1})",
                "default mod-first order resolves Japanese-only mod text for Chinese player");

            // key 排在语言之前：缺翻时立即停止回退，直接返回原始 key。
            LocalizationFallbackPolicy.SetActiveOrder("key,mod,en-US,ja-JA");
            False(DspCore.Resources.TryTranslateWithFallback("jp.drill.name", Localization.LCID_ZHCN, out _),
                "key-first order stops fallback immediately when current language is missing");
            Equal("jp.drill.name", LocalizationFallbackPolicy.ResolveForSlot("jp.drill.name", Localization.LCID_ZHCN,
                new Dictionary<int, string> { [Localization.LCID_JAJA] = "レーザードリル" }, Localization.LCID_JAJA),
                "slot resolution returns raw key when key stops the chain");

            // 上移下移工具与参数化 Translate(arg0, arg1) 扩展方法。
            var moved = LocalizationFallbackPolicy.Move("mod,en-US,zh-CN,key", 1, -1);
            True(moved.StartsWith("en-US,mod,", StringComparison.Ordinal), "Move(-1) swaps item up");

            LocalizationFallbackPolicy.SetActiveOrder("mod,en-US,zh-CN,key");
            Localization.CurrentLanguageLCID = Localization.LCID_ZHCN;
            Equal("レーザードリル MK2 (120)", "jp.drill.name".Translate("MK2", 120), "parameterized Translate(arg0, arg1) formats translated template");

            // 损坏格式串安全回退，不抛出 FormatException。
            ModResources.Text("tt.bad.fmt", "zh-CN", "损坏 {0", "tt-mod-jp");
            Equal("损坏 {0", "tt.bad.fmt".Translate(42), "malformed format string falls back safely without throwing");

            // 按语言分文件目录加载测试（8 国语言扁平 JSON）。
            var langDir = Path.Combine(Path.GetTempPath(), "dspcore-langdir-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(langDir);
            try
            {
                File.WriteAllText(Path.Combine(langDir, "zh-CN.json"), "{ \"dir.hello\": \"你好 {0}\" }", Encoding.UTF8);
                File.WriteAllText(Path.Combine(langDir, "en-US.json"), "{ \"dir.hello\": \"Hello {0}\" }", Encoding.UTF8);
                File.WriteAllText(Path.Combine(langDir, "ja-JA.json"), "{ \"dir.hello\": \"こんにちは {0}\" }", Encoding.UTF8);
                var dirReport = LocalizationTable.LoadDirectoryByLanguage(langDir, defaultLanguage: "zh-CN",
                    requiredLanguages: LocalizationTable.OfficialLanguages, ownerModGuid: "tt-mod-dir");
                True(dirReport.Succeeded, "per-language flat JSON directory loads without errors");
                Equal(1, dirReport.RegisteredEntryCount, "directory entry count");
                Equal(3, dirReport.RegisteredTextCount, "directory registered 3 languages");
                Equal(5, dirReport.WarningCount, "5 missing official languages reported as warnings");
                Equal("你好 世界", "dir.hello".Translate("世界"), "flat JSON key translates and formats with arguments");
            }
            finally
            {
                if (Directory.Exists(langDir)) Directory.Delete(langDir, true);
            }
        }
        finally
        {
            LocalizationFallbackPolicy.SetActiveOrder(originalOrder);
        }
    }

    private static void DeduplicationTests()
    {
        var table = new Dictionary<string, Dictionary<string, string>>
        {
            ["tt.dedup"] = new() { ["enUS"] = "Once", ["zhCN"] = "一次" }
        };
        var firstLoad = LocalizationTable.LoadTable(table, ownerModGuid: "tt-mod-e");
        True(firstLoad.Succeeded && !firstLoad.AlreadyLoaded, "first table load");
        Equal(2, firstLoad.RegisteredTextCount, "first load registers both languages");

        var secondLoad = LocalizationTable.LoadTable(table, ownerModGuid: "tt-mod-e");
        True(secondLoad.AlreadyLoaded, "identical table content is deduplicated");
        Equal(0, secondLoad.RegisteredTextCount, "deduplicated call registers nothing");
        Equal(0, secondLoad.Issues.Count, "deduplicated call has no issues");
        True(secondLoad.Succeeded, "deduplicated call succeeds");

        var otherOwner = LocalizationTable.LoadTable(table, ownerModGuid: "tt-mod-f");
        False(otherOwner.AlreadyLoaded, "deduplication is scoped per owner");
        Equal(2, otherOwner.RegisteredTextCount, "other owner registers the same content");

        var labeledFirst = LocalizationTable.LoadTable(
            new Dictionary<string, Dictionary<string, string>> { ["tt.labeled"] = new() { ["enUS"] = "A" } },
            ownerModGuid: "tt-mod-e", source: "labels");
        Equal("labels", labeledFirst.Source, "explicit source label reported");
        Equal(1, labeledFirst.RegisteredTextCount, "labeled load registers");

        var labeledSecond = LocalizationTable.LoadTable(
            new Dictionary<string, Dictionary<string, string>> { ["tt.labeled2"] = new() { ["enUS"] = "B" } },
            ownerModGuid: "tt-mod-e", source: "labels");
        True(labeledSecond.AlreadyLoaded, "same source label is deduplicated");
        False(ModResources.TryTranslate("tt.labeled2", out _, "enUS"), "deduplicated labeled table is skipped");

        var empty = LocalizationTable.LoadTable(new Dictionary<string, Dictionary<string, string>>(), ownerModGuid: "tt-mod-i");
        True(empty.Succeeded, "empty table is not an error");
        True(empty.Issues.Any(issue => issue.Kind == TranslationIssueKind.EmptyTable && issue.Severity == TranslationIssueSeverity.Warning),
            "empty table warning");

        var unknownRequired = LocalizationTable.LoadTable(
            new Dictionary<string, Dictionary<string, string>> { ["tt.req"] = new() { ["enUS"] = "Text" } },
            requiredLanguages: new[] { "enUS", "xx" }, ownerModGuid: "tt-mod-i");
        True(unknownRequired.Succeeded, "unknown required language is a warning");
        True(unknownRequired.Issues.Any(issue => issue.Kind == TranslationIssueKind.UnknownLanguage
            && issue.Severity == TranslationIssueSeverity.Warning && issue.Language == "xx"),
            "unknown required language warning");
    }

    private static void FileLoadTests()
    {
        var root = Path.Combine(BepInEx.Paths.ConfigPath, "TranslationTableTests");
        Directory.CreateDirectory(root);

        var filePath = Path.Combine(root, "translations.json");
        File.WriteAllText(filePath,
            "{\"tt.file\":{\"enUS\":\"File text {0}\",\"zhCN\":\"文件文本 {0}\"}}", new UTF8Encoding(true));
        var fileReport = LocalizationTable.LoadFile(filePath, requiredLanguages: new[] { "enUS", "zhCN" }, ownerModGuid: "tt-mod-g");
        True(fileReport.Succeeded, "file load succeeds");
        False(fileReport.AlreadyLoaded, "first file load is not deduplicated");
        Equal(Path.GetFullPath(filePath), fileReport.Source, "file report source path");
        Equal(1, fileReport.RegisteredEntryCount, "file registered entry count");
        Equal(2, fileReport.RegisteredTextCount, "file registered text count");
        Equal(0, fileReport.FallbackTextCount, "file load needs no fallback");
        Equal("文件文本 {0}", ModResources.Translate("tt.file", "zhCN"), "file text registered with BOM");

        var retryPath = Path.Combine(root, "retry.json");
        File.WriteAllText(retryPath, "{\"tt.retry\":{\"en\":\"bad\nline\"}}");
        False(LocalizationTable.LoadFile(retryPath).Succeeded, "unescaped newline rejected");
        File.WriteAllText(retryPath, "{\"tt.retry\":{}}");
        False(LocalizationTable.LoadFile(retryPath).Succeeded, "no usable text");
        File.WriteAllText(retryPath, "{\"tt.retry\":{\"en\":\"fixed\"}}");
        Equal(1, LocalizationTable.LoadFile(retryPath).RegisteredTextCount, "corrected source can be retried");

        var fileAgain = LocalizationTable.LoadFile(filePath, ownerModGuid: "tt-mod-g");
        True(fileAgain.AlreadyLoaded, "same file path is deduplicated");
        Equal(0, fileAgain.RegisteredTextCount, "deduplicated file load registers nothing");

        var missingFile = LocalizationTable.LoadFile(Path.Combine(root, "missing.json"), ownerModGuid: "tt-mod-g");
        False(missingFile.Succeeded, "missing file fails");
        True(missingFile.Issues.Any(issue => issue.Kind == TranslationIssueKind.MissingFile && issue.Severity == TranslationIssueSeverity.Error),
            "missing file error issue");
        var emptyPath = LocalizationTable.LoadFile(" ", ownerModGuid: "tt-mod-g");
        False(emptyPath.Succeeded, "blank file path fails");
        True(emptyPath.Issues.Any(issue => issue.Kind == TranslationIssueKind.MissingFile), "blank file path issue");

        var brokenPath = Path.Combine(root, "broken.json");
        File.WriteAllText(brokenPath, "{\"tt.broken\":{\"enUS\":\"x\"},\"tt.broken\":{\"enUS\":\"y\"}}");
        var broken = LocalizationTable.LoadFile(brokenPath, ownerModGuid: "tt-mod-g");
        False(broken.Succeeded, "duplicate key file fails");
        True(broken.Issues.Any(issue => issue.Kind == TranslationIssueKind.DuplicateKey && issue.Severity == TranslationIssueSeverity.Error),
            "duplicate key issue kind");
        Equal(0, broken.RegisteredTextCount, "broken file registers nothing");
        Equal(0, broken.EntryCount, "broken file reports no parsed entries");
        False(ModResources.TryTranslate("tt.broken", out _, "enUS"), "broken file never registers");
    }

    private static void EmbeddedLoadTests()
    {
        const string resource = "DSPCore.LogicTests.Fixtures.translations.json";
        var loaded = LocalizationTable.LoadEmbedded(resource, requiredLanguages: new[] { "deDE" });
        True(loaded.Succeeded, "embedded UTF-8 table loads from calling assembly");
        Equal("配方 {0}", ModResources.Translate("tt.embedded", "zhCN"), "embedded language alias");
        False(ModResources.TryTranslate("tt.embedded", out _, "deDE"), "embedded missing language is not baked at load time");
        True(DspCore.Resources.TryTranslateWithFallback("tt.embedded", Localization.LCID_DEDE, out var deEmbedded) && deEmbedded == "Recipe {0}",
            "embedded missing language resolves through runtime fallback chain");
        True(LocalizationTable.LoadEmbedded(resource).AlreadyLoaded, "embedded table deduplicated");

        var missing = LocalizationTable.LoadEmbedded("DSPCore.LogicTests.NoSuchTranslations.json", typeof(Program).Assembly,
            ownerModGuid: "tt-mod-h");
        False(missing.Succeeded, "missing embedded resource fails");
        True(missing.Issues.Any(issue => issue.Kind == TranslationIssueKind.MissingResource
            && issue.Severity == TranslationIssueSeverity.Error), "missing resource error issue");
        Equal(0, missing.RegisteredTextCount, "missing resource registers nothing");

        var defaultAssembly = LocalizationTable.LoadEmbedded("DSPCore.LogicTests.Fixtures.missing.json", ownerModGuid: "tt-mod-h");
        False(defaultAssembly.Succeeded, "default calling assembly is used");
        True(defaultAssembly.Issues.Any(issue => issue.Kind == TranslationIssueKind.MissingResource), "default assembly missing resource issue");
        Contains(defaultAssembly.Issues[0].Message, "DSPCore.LogicTests", "calling assembly name in message");

        var invalid = LocalizationTable.LoadEmbedded("DSPCore.LogicTests.Fixtures.embedded-icon.bytes", typeof(Program).Assembly,
            ownerModGuid: "tt-mod-h");
        False(invalid.Succeeded, "non-json embedded resource fails");
        True(invalid.Issues.Any(issue => issue.Kind == TranslationIssueKind.InvalidJson
            && issue.Severity == TranslationIssueSeverity.Error), "invalid json issue for embedded resource");
        Equal(0, invalid.RegisteredTextCount, "invalid embedded resource registers nothing");

        var blankName = LocalizationTable.LoadEmbedded(" ", typeof(Program).Assembly, ownerModGuid: "tt-mod-h");
        False(blankName.Succeeded, "blank resource name fails");
        True(blankName.Issues.Any(issue => issue.Kind == TranslationIssueKind.MissingResource), "blank resource name issue");
    }
}
