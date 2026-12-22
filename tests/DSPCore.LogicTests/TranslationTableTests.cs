using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void TranslationTableTests()
    {
        var codes = ModLocalization.OfficialLanguages;
        Equal(8, codes.Distinct().Count(), "official languages are unique");
        True(codes.Contains("zh-CN") && codes.Contains("en-US"), "official locale codes");
        Reject<NotSupportedException>(() => ((IList<string>)codes)[0] = "invalid");
        ParserTests();
        TableLoadTests();
        FallbackAndFormatTests();
        InvalidFallbackTests();
        DeduplicationTests();
        FileLoadTests();
        EmbeddedLoadTests();
        ModLocalizationSources();
        SingleLanguageOverridePreservesOtherVanillaTranslations();
        LoadedLanguageRefreshOnExistingKeyUpdate();
        LocaleOverrideAndRegistryTests();
        LocalizationRegistrationAtomicity();
        ResourceRegistryOwnershipAndNullLookups();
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

        var report = TranslationTableLoader.LoadTable(table, fallback: "enUS", requiredLanguages: new[] { "enUS", "zhCN", "frFR", "1049" },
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
        var report = TranslationTableLoader.LoadTable(new Dictionary<string, Dictionary<string, string>>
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
        var invalid = TranslationTableLoader.LoadTable(table, fallback: "xx", ownerModGuid: "tt-mod-d");
        False(invalid.Succeeded, "invalid fallback fails");
        True(invalid.Issues.Any(issue => issue.Kind == TranslationIssueKind.InvalidFallback && issue.Severity == TranslationIssueSeverity.Error),
            "invalid fallback error issue");
        Equal(0, invalid.RegisteredTextCount, "invalid fallback registers nothing");
        False(ModResources.TryTranslate("tt.fb", out _, "enUS"), "invalid fallback never registers");

        var valid = TranslationTableLoader.LoadTable(table, fallback: "enUS", ownerModGuid: "tt-mod-d");
        False(valid.AlreadyLoaded, "failed load is not cached for deduplication");
        True(valid.Succeeded, "same table loads with a valid fallback");
        Equal(1, valid.RegisteredTextCount, "valid fallback registers the text");

        var missingFallback = TranslationTableLoader.LoadTable(new Dictionary<string, Dictionary<string, string>>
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
        var jpOnly = TranslationTableLoader.LoadTable(new Dictionary<string, Dictionary<string, string>>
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
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("tt.bad.fmt", "zh-CN", "损坏 {0", "tt-mod-jp"));
            Equal("损坏 {0", "tt.bad.fmt".Translate(42), "malformed format string falls back safely without throwing");

            // 按语言分文件目录加载测试（8 国语言扁平 JSON）。
            var langDir = Path.Combine(Path.GetTempPath(), "dspcore-langdir-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(langDir);
            try
            {
                File.WriteAllText(Path.Combine(langDir, "zh-CN.json"), "{ \"dir.hello\": \"你好 {0}\" }", Encoding.UTF8);
                File.WriteAllText(Path.Combine(langDir, "en-US.json"), "{ \"dir.hello\": \"Hello {0}\" }", Encoding.UTF8);
                File.WriteAllText(Path.Combine(langDir, "ja-JA.json"), "{ \"dir.hello\": \"こんにちは {0}\" }", Encoding.UTF8);
                var dirReport = TranslationTableLoader.LoadDirectoryByLanguage(langDir, defaultLanguage: "zh-CN",
                    requiredLanguages: ModLocalization.OfficialLanguages, ownerModGuid: "tt-mod-dir");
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
        var firstLoad = TranslationTableLoader.LoadTable(table, ownerModGuid: "tt-mod-e");
        True(firstLoad.Succeeded && !firstLoad.AlreadyLoaded, "first table load");
        Equal(2, firstLoad.RegisteredTextCount, "first load registers both languages");

        var secondLoad = TranslationTableLoader.LoadTable(table, ownerModGuid: "tt-mod-e");
        True(secondLoad.AlreadyLoaded, "identical table content is deduplicated");
        Equal(0, secondLoad.RegisteredTextCount, "deduplicated call registers nothing");
        Equal(0, secondLoad.Issues.Count, "deduplicated call has no issues");
        True(secondLoad.Succeeded, "deduplicated call succeeds");

        var otherOwner = TranslationTableLoader.LoadTable(table, ownerModGuid: "tt-mod-f");
        False(otherOwner.AlreadyLoaded, "deduplication is scoped per owner");
        Equal(2, otherOwner.RegisteredTextCount, "other owner registers the same content");

        var labeledFirst = TranslationTableLoader.LoadTable(
            new Dictionary<string, Dictionary<string, string>> { ["tt.labeled"] = new() { ["enUS"] = "A" } },
            ownerModGuid: "tt-mod-e", source: "labels");
        Equal("labels", labeledFirst.Source, "explicit source label reported");
        Equal(1, labeledFirst.RegisteredTextCount, "labeled load registers");

        var labeledSecond = TranslationTableLoader.LoadTable(
            new Dictionary<string, Dictionary<string, string>> { ["tt.labeled2"] = new() { ["enUS"] = "B" } },
            ownerModGuid: "tt-mod-e", source: "labels");
        True(labeledSecond.AlreadyLoaded, "same source label is deduplicated");
        False(ModResources.TryTranslate("tt.labeled2", out _, "enUS"), "deduplicated labeled table is skipped");

        var empty = TranslationTableLoader.LoadTable(new Dictionary<string, Dictionary<string, string>>(), ownerModGuid: "tt-mod-i");
        True(empty.Succeeded, "empty table is not an error");
        True(empty.Issues.Any(issue => issue.Kind == TranslationIssueKind.EmptyTable && issue.Severity == TranslationIssueSeverity.Warning),
            "empty table warning");

        var unknownRequired = TranslationTableLoader.LoadTable(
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
        var fileReport = TranslationTableLoader.LoadFile(filePath, requiredLanguages: new[] { "enUS", "zhCN" }, ownerModGuid: "tt-mod-g");
        True(fileReport.Succeeded, "file load succeeds");
        False(fileReport.AlreadyLoaded, "first file load is not deduplicated");
        Equal(Path.GetFullPath(filePath), fileReport.Source, "file report source path");
        Equal(1, fileReport.RegisteredEntryCount, "file registered entry count");
        Equal(2, fileReport.RegisteredTextCount, "file registered text count");
        Equal(0, fileReport.FallbackTextCount, "file load needs no fallback");
        Equal("文件文本 {0}", ModResources.Translate("tt.file", "zhCN"), "file text registered with BOM");

        var retryPath = Path.Combine(root, "retry.json");
        File.WriteAllText(retryPath, "{\"tt.retry\":{\"en\":\"bad\nline\"}}");
        False(TranslationTableLoader.LoadFile(retryPath).Succeeded, "unescaped newline rejected");
        File.WriteAllText(retryPath, "{\"tt.retry\":{}}");
        False(TranslationTableLoader.LoadFile(retryPath).Succeeded, "no usable text");
        False(ModResources.TryTranslate("tt.retry", out _, "enUS"), "failed attempts publish no text");
        File.WriteAllText(retryPath, "{\"tt.retry\":{\"en\":\"fixed\"}}");
        Equal(1, TranslationTableLoader.LoadFile(retryPath).RegisteredTextCount, "corrected source can be retried");
        Equal("fixed", ModResources.Translate("tt.retry", "enUS"), "the corrected text reaches callers");

        File.WriteAllText(filePath, "{\"tt.peer\":{\"enUS\":\"Peer\"}}");
        var fileAgain = TranslationTableLoader.LoadFile(filePath, ownerModGuid: "tt-mod-g");
        True(fileAgain.AlreadyLoaded, "same file path is deduplicated");
        Equal(0, fileAgain.RegisteredTextCount, "deduplicated file load registers nothing");
        False(ModResources.TryTranslate("tt.peer", out _, "enUS"), "a skipped file cannot leak new entries");
        True(TranslationTableLoader.LoadFile(filePath, ownerModGuid: "tt-peer").Succeeded, "a second owner can load the same path");
        Equal("Peer", ModResources.Translate("tt.peer", "enUS"), "second owner sees current file contents");
        Equal("File text {0}", ModResources.Translate("tt.file", "enUS"), "second owner keeps earlier keys intact");

        var missingFile = TranslationTableLoader.LoadFile(Path.Combine(root, "missing.json"), ownerModGuid: "tt-mod-g");
        False(missingFile.Succeeded, "missing file fails");
        True(missingFile.Issues.Any(issue => issue.Kind == TranslationIssueKind.MissingFile && issue.Severity == TranslationIssueSeverity.Error),
            "missing file error issue");
        var emptyPath = TranslationTableLoader.LoadFile(" ", ownerModGuid: "tt-mod-g");
        False(emptyPath.Succeeded, "blank file path fails");
        True(emptyPath.Issues.Any(issue => issue.Kind == TranslationIssueKind.MissingFile), "blank file path issue");

        var brokenPath = Path.Combine(root, "broken.json");
        File.WriteAllText(brokenPath, "{\"tt.broken\":{\"enUS\":\"x\"},\"tt.broken\":{\"enUS\":\"y\"}}");
        var broken = TranslationTableLoader.LoadFile(brokenPath, ownerModGuid: "tt-mod-g");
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
        var loaded = TranslationTableLoader.LoadEmbedded(resource, requiredLanguages: new[] { "deDE" });
        True(loaded.Succeeded, "embedded UTF-8 table loads from calling assembly");
        Equal("配方 {0}", ModResources.Translate("tt.embedded", "zhCN"), "embedded language alias");
        False(ModResources.TryTranslate("tt.embedded", out _, "deDE"), "embedded missing language is not baked at load time");
        True(DspCore.Resources.TryTranslateWithFallback("tt.embedded", Localization.LCID_DEDE, out var deEmbedded) && deEmbedded == "Recipe {0}",
            "embedded missing language resolves through runtime fallback chain");
        True(TranslationTableLoader.LoadEmbedded(resource).AlreadyLoaded, "embedded table deduplicated");

        var missing = TranslationTableLoader.LoadEmbedded("DSPCore.LogicTests.NoSuchTranslations.json", typeof(Program).Assembly,
            ownerModGuid: "tt-mod-h");
        False(missing.Succeeded, "missing embedded resource fails");
        True(missing.Issues.Any(issue => issue.Kind == TranslationIssueKind.MissingResource
            && issue.Severity == TranslationIssueSeverity.Error), "missing resource error issue");
        Equal(0, missing.RegisteredTextCount, "missing resource registers nothing");

        var defaultAssembly = TranslationTableLoader.LoadEmbedded("DSPCore.LogicTests.Fixtures.missing.json", ownerModGuid: "tt-mod-h");
        False(defaultAssembly.Succeeded, "default calling assembly is used");
        True(defaultAssembly.Issues.Any(issue => issue.Kind == TranslationIssueKind.MissingResource), "default assembly missing resource issue");
        Contains(defaultAssembly.Issues[0].Message, "DSPCore.LogicTests", "calling assembly name in message");

        var invalid = TranslationTableLoader.LoadEmbedded("DSPCore.LogicTests.Fixtures.embedded-icon.bytes", typeof(Program).Assembly,
            ownerModGuid: "tt-mod-h");
        False(invalid.Succeeded, "non-json embedded resource fails");
        True(invalid.Issues.Any(issue => issue.Kind == TranslationIssueKind.InvalidJson
            && issue.Severity == TranslationIssueSeverity.Error), "invalid json issue for embedded resource");
        Equal(0, invalid.RegisteredTextCount, "invalid embedded resource registers nothing");

        var blankName = TranslationTableLoader.LoadEmbedded(" ", typeof(Program).Assembly, ownerModGuid: "tt-mod-h");
        False(blankName.Succeeded, "blank resource name fails");
        True(blankName.Issues.Any(issue => issue.Kind == TranslationIssueKind.MissingResource), "blank resource name issue");
    }

    private static void ModLocalizationSources()
    {
        var root = Path.Combine(Path.GetTempPath(), "dspcore-locales-" + Guid.NewGuid().ToString("N"));
        var directory = Directory.CreateDirectory(Path.Combine(root, "Languages"));
        try
        {
            var mod = DspCore.Bind("tt.sources", ModKind.Standard, root);
            var localization = mod.Localization;
            mod.UseResourceAssembly(new LocaleAssembly());
            localization.SetDefaultLanguage("zh-CN").Load("Fixture.Locale");
            Equal("机器 {0}", ModResources.Translate("sources.machine", "zhCN"), "companion prefix adds a dot");
            False(ModResources.TryTranslate("sources.machine", out _, "enUS"), "no synthetic translation");
            localization.SetText("sources.machine", "zhCN", "机床 {0}").Load("Fixture.Locale.");
            Equal("机床 {0}", ModResources.Translate("sources.machine", "zhCN"), "dotted prefix deduplicates");
            Equal("机床 2", "sources.machine".Translate(2), "formatting uses registered translations");

            File.WriteAllText(Path.Combine(directory.FullName, "de-DE.json"), "{\"sources.local\":\"Deutsch\"}");
            File.WriteAllText(Path.Combine(root, "extra.json"), "{\"sources.file\":{\"ru\":\"Привет\"}}");
            localization.Load("Languages").Load("extra.json");
            Equal("Deutsch", ModResources.Translate("sources.local", "de"), "relative directory");
            Equal("Привет", ModResources.Translate("sources.file", "ru"), "relative JSON file");
            localization.LoadTable(new Dictionary<string, Dictionary<string, string>>
            {
                ["sources.inline"] = new() { ["en"] = "Start", ["zh"] = "启动" }
            }).SetTexts("en", new Dictionary<string, string> { ["sources.inline"] = "Run", ["sources.second"] = "Stop" });
            Equal("Run", ModResources.Translate("sources.inline", "en"), "batch updates one language");
            Equal("启动", ModResources.Translate("sources.inline", "zh"), "other languages remain intact");
            Equal("Stop", ModResources.Translate("sources.second", "en"), "second key registered");

            localization.SetText("tt.embedded", "zh-CN", "临时");
            mod.UseResourceAssembly(mod.Assembly).Localization.Load("DSPCore.LogicTests.Fixtures.translations.json");
            Equal("配方 {0}", ModResources.Translate("tt.embedded", "zh-CN"), "single embedded table after switching assemblies");

            var retry = Path.Combine(root, "retry.json");
            File.WriteAllText(retry, "{");
            localization.Load("retry.json");
            True(DspCore.Diagnostics.GetIssues().Any(issue => issue.OwnerModGuid == "tt.sources" &&
                issue.Code == "localization.InvalidJson" && issue.Subject == retry), "invalid JSON reaches owner diagnostics");
            File.WriteAllText(retry, "{\"sources.retry\":{\"en\":\"Fixed\"}}");
            localization.Load("retry.json");
            Equal("Fixed", ModResources.Translate("sources.retry", "en"), "failed source can be retried");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class LocaleAssembly : Assembly
    {
        public override string FullName => "Fixture.Translation";
        public override AssemblyName GetName() => new(FullName);
        public override string[] GetManifestResourceNames() => ["Fixture.Locale.zh-CN.json"];
        public override Stream? GetManifestResourceStream(string name) => name == "Fixture.Locale.zh-CN.json"
            ? new MemoryStream(Encoding.UTF8.GetBytes("{\"sources.machine\":\"机器 {0}\"}")) : null;
    }

    private static void SingleLanguageOverridePreservesOtherVanillaTranslations()
    {
        DspCore.ResetForTests();
        LocalizationRuntime.ResetForTests();
        Localization.Languages =
        [
            new() { lcId = Localization.LCID_ZHCN },
            new() { lcId = Localization.LCID_ENUS },
            new() { lcId = Localization.LCID_RURU }
        ];
        Localization.namesIndexer.Add("vanilla.name", 0);
        Localization.namesIndexer.Add("vanilla.author", 1);
        Localization.strings = [new[] { "原版中文", "原版作者" }, new[] { "Vanilla Name", "Vanilla Author" }, new[] { "Игрок", "Автор" }];
        Localization.floats = [new[] { 1f, 4f }, new[] { 2f, 5f }, new[] { 3f, 6f }];
        Localization.currentStrings = Localization.strings[0];
        Localization.currentFloats = Localization.floats[0];

        DspCore.Resources.RegisterLocalizationOverride(new LocalizationEntry("vanilla.name", "zh-CN", "玩家译名", "DSPCore.LocaleOverride"));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry("vanilla.author", "zh-CN", "作者译名", "mod.b"));
        DspCore.Resources.RegisterModDefaultLanguage("mod.a", "en-US");
        DspCore.Resources.RegisterLocalization(new LocalizationEntry("mod.owned", "en-US", "Mod Text", "mod.a"));
        LocalizationRuntime.ResetForTests();
        try
        {
            LocalizationRuntime.AddKeys();
            Equal(3, Localization.namesIndexer.Count, "vanilla keys kept and mod key added");

            var seededEn = new string[3];
            LocalizationRuntime.SeedLanguage(seededEn, 1);
            True(seededEn[0] == null, "single-language override does not seed fallback into other vanilla language slot");
            True(seededEn[1] == null, "single-language author entry does not seed fallback into other vanilla language slot");
            Equal("Mod Text", seededEn[2], "owned mod key still seeds fallback for other languages");

            var seededZh = new string[3];
            LocalizationRuntime.SeedLanguage(seededZh, 0);
            Equal("玩家译名", seededZh[0], "override seeds its own language");
            Equal("作者译名", seededZh[1], "author entry seeds its own language");
            Equal("Mod Text", seededZh[2], "owned mod key fallback seeded for Chinese");

            LocalizationRuntime.ApplyLanguage(0);
            Equal("玩家译名", Localization.strings[0][0], "override applied to its language");
            Equal("Vanilla Name", Localization.strings[1][0], "English vanilla translation preserved");
            Equal("Игрок", Localization.strings[2][0], "Russian vanilla translation preserved");
            Equal("作者译名", Localization.strings[0][1], "author entry applied to its language");
            Equal("Vanilla Author", Localization.strings[1][1], "English vanilla author translation preserved");
            Equal("Автор", Localization.strings[2][1], "Russian vanilla author translation preserved");
            Equal("Mod Text", Localization.strings[0][2], "mod key fallback in Chinese");
            Equal("Mod Text", Localization.strings[1][2], "mod key direct in English");
            Equal("Mod Text", Localization.strings[2][2], "mod key fallback in Russian");
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("mod.owned", "ru-RU", "Текст", "mod.a"));
            LocalizationRuntime.ApplyLanguage(2);
            Equal("Текст", Localization.strings[2][2], "late Russian translation supersedes the cached English fallback");
            Equal("Mod Text", Localization.strings[0][2], "unrelated language keeps its English fallback");
            Equal("Автор", Localization.strings[2][1], "refresh preserves adjacent vanilla text");
            Equal(6f, Localization.floats[2][1], "expanding localization tables preserves vanilla numeric data");
        }
        finally
        {
            LocalizationRuntime.ResetForTests();
        }
    }

    private static void LoadedLanguageRefreshOnExistingKeyUpdate()
    {
        DspCore.ResetForTests();
        LocalizationRuntime.ResetForTests();
        Localization.Languages =
        [
            new() { lcId = Localization.LCID_ZHCN },
            new() { lcId = Localization.LCID_ENUS }
        ];
        Localization.namesIndexer.Add("vanilla", 0);
        Localization.strings = [new[] { "原版" }, new[] { "Vanilla" }];
        Localization.floats = [new[] { 1f }, new[] { 2f }];
        Localization.currentStrings = Localization.strings[0];
        Localization.currentFloats = Localization.floats[0];

        DspCore.Resources.RegisterLocalization(new LocalizationEntry("mod.updated", "zhCN", "旧中文", "mod.a"));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry("mod.updated", "enUS", "Old", "mod.a"));
        LocalizationRuntime.ResetForTests();
        try
        {
            LocalizationRuntime.AddKeys();
            LocalizationRuntime.ApplyLanguage(0);
            Equal("旧中文", Localization.strings[0][1], "initial Chinese translation");
            Equal("Old", Localization.strings[1][1], "initial English translation");

            DspCore.Resources.RegisterLocalization(new LocalizationEntry("mod.updated", "zhCN", "新中文", "mod.a"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("mod.updated", "enUS", "New", "mod.a"));
            Equal(2, DspCore.Resources.GetLocalizations().Count, "re-registration replaces existing entries without duplicating list items");
            var namesBefore = Localization.namesIndexer.Count;
            LocalizationRuntime.ApplyLanguage(1);
            Equal(namesBefore, Localization.namesIndexer.Count, "updated translations add no key");
            Equal("新中文", Localization.strings[0][1], "inactive loaded language refreshed when names count unchanged");
            Equal("New", Localization.strings[1][1], "active language refreshed");

            Localization.CurrentLanguageLCID = Localization.LCID_ENUS;
            Equal("New", DspCore.Resources.Translate("mod.updated"), "current language query sees updated English");
            Localization.CurrentLanguageLCID = Localization.LCID_ZHCN;
            Equal("新中文", DspCore.Resources.Translate("mod.updated"), "current language query sees updated Chinese");

            // 原版 set_CurrentLanguageIndex 对非空表跳过 LoadLanguage，切回只能读到缓存表。
            Localization.currentStrings = Localization.strings[0];
            Localization.currentFloats = Localization.floats[0];
            Equal("新中文", Localization.currentStrings[1], "switching back to loaded language sees updated text");
        }
        finally
        {
            LocalizationRuntime.ResetForTests();
        }
    }

    private static void LocaleOverrideAndRegistryTests()
    {
        DspCore.ResetForTests();
        LocalizationRuntime.ResetForTests();
        var localeDir = Path.Combine(BepInEx.Paths.ConfigPath, "DSPCore", "Locales");
        Directory.CreateDirectory(localeDir);
        File.WriteAllText(Path.Combine(localeDir, "locale-zh-CN.tsv"),
            "empty.line\t\n" +
            "blank.line\t   \n" +
            "escaped.line\t\\n\n" +
            "kept.line\t有效中文\n" +
            "vanilla.name\t玩家译名\n", Encoding.UTF8);
        File.WriteAllText(Path.Combine(localeDir, "locale-en-US.tsv"),
            "empty.line\tValid English\n", Encoding.UTF8);

        DspCore.Resources.RegisterLocalization(new LocalizationEntry("empty.line", "zhCN", "原本有效", "mod.a"));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry("empty.line", "enUS", "Author English", "mod.a"));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry("blank.line", "zhCN", "原译文", "mod.a"));
        DspCore.Resources.RegisterLocalization(new LocalizationEntry("escaped.line", "zhCN", "换行译文", "mod.a"));
        LocalizationRuntime.ResetForTests();
        LocalizationRuntime.Initialize();
        try
        {
            True(DspCore.Resources.TryTranslate("empty.line", out var emptyZh, "zhCN"), "valid translation remains queryable");
            Equal("原本有效", emptyZh, "empty tsv line does not override valid translation");
            Equal("Valid English", DspCore.Resources.Translate("empty.line", "enUS"), "other language override kept");
            var onlyOverride = DspCore.Resources.GetLocalizationOverrides().Single(entry => entry.Key == "empty.line");
            Equal("Valid English", onlyOverride.Value, "only the nonempty English override is registered");
            False(DspCore.Resources.GetLocalizationOverrides().Any(entry => entry.Key == "blank.line"), "blank tsv line not registered as override");
            False(DspCore.Resources.GetLocalizationOverrides().Any(entry => entry.Key == "escaped.line"), "newline-only tsv line not registered as override");
            True(DspCore.Resources.GetLocalizationOverrides().Any(entry => entry.Key == "kept.line"), "valid override registered");
            Equal("有效中文", DspCore.Resources.Translate("kept.line", "zhCN"), "valid override query");
            Equal("原译文", DspCore.Resources.Translate("blank.line", "zhCN"), "blank tsv line keeps valid translation");
            Equal("换行译文", DspCore.Resources.Translate("escaped.line", "zhCN"), "newline-only tsv line keeps valid translation");

            Localization.Languages = [new() { lcId = Localization.LCID_ZHCN }, new() { lcId = Localization.LCID_ENUS }];
            Localization.namesIndexer.Clear();
            Localization.strings = [new[] { "原版" }, new[] { "Vanilla" }];
            Localization.floats = [new[] { 1f }, new[] { 2f }];
            Localization.currentStrings = Localization.strings[0];
            Localization.currentFloats = Localization.floats[0];
            LocalizationRuntime.AddKeys();
            LocalizationRuntime.ApplyLanguage(0);
            var emptySlot = Localization.namesIndexer["empty.line"];
            Equal("原本有效", Localization.strings[0][emptySlot], "runtime table keeps valid Chinese translation");
            Equal("Valid English", Localization.strings[1][emptySlot], "runtime table keeps English translation");
        }
        finally
        {
            LocalizationRuntime.ResetForTests();
            foreach (var fileName in new[] { "locale-zh-CN.tsv", "locale-en-US.tsv" })
            {
                try
                {
                    File.Delete(Path.Combine(localeDir, fileName));
                }
                catch (IOException)
                {
                }
            }
        }
    }

    private static void LocalizationRegistrationAtomicity()
    {
        DspCore.ResetForTests();
        LocalizationRuntime.ResetForTests();
        try
        {
            var entriesBefore = DspCore.Resources.GetLocalizations().Count;
            Reject<ArgumentException>(() => DspCore.Resources.RegisterLocalization(new LocalizationEntry(null!, "enUS", "Text", "mod.a")));
            Equal(entriesBefore, DspCore.Resources.GetLocalizations().Count, "null key regular entry leaves no partial list entry");
            Reject<ArgumentException>(() => DspCore.Resources.RegisterLocalization(new LocalizationEntry("  ", "enUS", "Text", "mod.a")));
            Equal(entriesBefore, DspCore.Resources.GetLocalizations().Count, "blank key regular entry rejected");

            var overridesBefore = DspCore.Resources.GetLocalizationOverrides().Count;
            Reject<ArgumentException>(() => DspCore.Resources.RegisterLocalizationOverride(new LocalizationEntry(null!, "enUS", "Text", "DSPCore.LocaleOverride")));
            Equal(overridesBefore, DspCore.Resources.GetLocalizationOverrides().Count, "null key override leaves no partial list entry");

            Localization.Languages = [new() { lcId = Localization.LCID_ENUS }];
            Localization.namesIndexer.Clear();
            LocalizationRuntime.AddKeys();
            Equal(0, Localization.namesIndexer.Count, "rejected entries never reach localization key index");

            DspCore.Resources.RegisterLocalization(new LocalizationEntry("null.value", "enUS", null!, "mod.a"));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("blank.value", "enUS", "   ", "mod.a"));
            DspCore.Resources.RegisterLocalizationOverride(new LocalizationEntry("null.value", "enUS", null!, "DSPCore.LocaleOverride"));
            Equal(entriesBefore, DspCore.Resources.GetLocalizations().Count, "null or blank text is not registered");
            Equal(overridesBefore, DspCore.Resources.GetLocalizationOverrides().Count, "null override text is not registered");
            False(DspCore.Resources.TryTranslate("null.value", out _, "enUS"), "null value is not queryable");
            Equal("null.value", DspCore.Resources.Translate("null.value", "enUS"), "Translate never returns null");
            False(DspCore.Resources.TryTranslate("blank.value", out _, "enUS"), "blank value is not queryable");

            DspCore.Resources.RegisterLocalization(new LocalizationEntry("trim.a", "zhCN", "甲", " mod.trim "));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("trim.b", "zhCN", "乙", " mod.trim "));
            DspCore.Resources.RegisterLocalization(new LocalizationEntry("trim.c", "enUS", "C", " mod.trim "));
            Equal(Localization.LCID_ZHCN, DspCore.Resources.ResolveModDefaultLanguageId("mod.trim"), "owner GUID trimmed for language counts");
            LocalizationFallbackPolicy.SetActiveOrder("mod,key");
            try
            {
                True(DspCore.Resources.TryTranslateWithFallback("trim.a", Localization.LCID_RURU, out var modText) && modText == "甲", "mod fallback slot uses trimmed owner language");
            }
            finally
            {
                LocalizationFallbackPolicy.ResetForTests();
            }
        }
        finally
        {
            LocalizationRuntime.ResetForTests();
        }
    }

    private static void ResourceRegistryOwnershipAndNullLookups()
    {
        DspCore.ResetForTests();
        DspCore.Resources.RegisterResource(new ResourceDescriptor("shared", "mod.a", "assets", "a-assets", "a.bundle"));
        var resourcesBefore = DspCore.Resources.GetResources().Count;
        Reject<InvalidOperationException>(() => DspCore.Resources.RegisterResource(new ResourceDescriptor("shared", "mod.b", "assets", "b-assets")));
        Equal(resourcesBefore, DspCore.Resources.GetResources().Count, "cross-mod replacement rejected without changing registry");
        True(DspCore.Resources.TryGetResource("shared", out var kept), "original root still present");
        Equal("mod.a", kept.OwnerModGuid, "original owner preserved");
        True(DspCore.Resources.TryResolvePath("mod.a", "assets", "file.txt", out var resolved) && resolved == "a-assets/file.txt", "original root still resolves");
        True(DspCore.Resources.TryResolveBundlePath("shared", out var bundle) && bundle == "a-assets/a.bundle", "original bundle path preserved");

        DspCore.Resources.RegisterResource(new ResourceDescriptor("shared", "mod.a", "assets", "a-assets-v2"));
        True(DspCore.Resources.TryGetResource("shared", out var replaced) && replaced.RootPath == "a-assets-v2", "same owner may replace root");
        Reject<ArgumentException>(() => DspCore.Resources.RegisterResource(new ResourceDescriptor(" ", "mod.a", "assets", "x")));
        Reject<ArgumentNullException>(() => DspCore.Resources.RegisterResource(null!));

        False(DspCore.Resources.TryGetResource(null!, out var nullDescriptor), "TryGetResource(null) returns false");
        True(nullDescriptor == null, "null id lookup leaves out descriptor null");
        False(DspCore.Resources.TryResolvePath((string)null!, "icons/file.txt", out var nullResolved), "TryResolvePath(null id) returns false");
        Equal("icons/file.txt", nullResolved, "null id resolve returns normalized input");
        False(DspCore.Resources.TryResolveBundlePath(null!, out var nullBundle), "TryResolveBundlePath(null) returns false");
        Equal(string.Empty, nullBundle, "null id bundle path empty");
    }
}
