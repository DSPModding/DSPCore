using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void OptionScopeTests()
    {
        const string modAId = "mod.alpha";
        const string modBId = "mod.beta";
        const string sharedSection = "config";

        var fileA = new BepInEx.Configuration.ConfigFile();
        var fileB = new BepInEx.Configuration.ConfigFile();
        OptionRuntime.BindForTests();
        var modA = new ModContext(modAId, ModKind.Standard, "", typeof(Program).Assembly, fileA);
        var modB = new ModContext(modBId, ModKind.Standard, "", typeof(Program).Assembly, fileB);
        var sectionA = modA.OptionsSection(sharedSection, "Alpha Settings", pageId: "settings");
        var sectionB = modB.OptionsSection(sharedSection, "Beta Settings", pageId: "settings");
        var pageA = sectionA.Page;
        var pageB = sectionB.Page;

        var configA = sectionA.BindBool("Config", true, "Alpha config toggle.");
        var configB = sectionB.BindBool("Config", false, "Beta config toggle.");
        var messageA = sectionA.BindBool("ShowMessageBox", true, "Alpha message toggle.");
        var messageB = sectionB.BindBool("ShowMessageBox", false, "Beta message toggle.");
        int uniqueCount = pageA.Section("AlphaOnly").BindInt("Count", 7, "Alpha-only count.");

        Equal(7, uniqueCount, "scoped option handle converts to its default value");
        True(configA.Value, "mod A config default");
        False(configB.Value, "mod B config default");
        True(messageA.Value, "mod A ShowMessageBox default");
        False(messageB.Value, "mod B ShowMessageBox default");

        var notifications = new System.Collections.Generic.List<string>();
        messageA.Changed += value => notifications.Add("A=" + value);
        messageB.Changed += value => notifications.Add("B=" + value);
        configA.Value = false;
        configB.Value = true;
        Equal(0, notifications.Count, "unrelated keys never trigger message handlers");
        messageB.Value = true;
        True(messageA.Value, "beta edit leaves alpha untouched");
        messageA.Value = false;
        Equal("B=True,A=False", string.Join(",", notifications), "each file delivers its own change exactly once");
        True(!configA.Value && configB.Value && !messageA.Value && messageB.Value, "opposite edits survive together");

        False(fileA.Bind("config", "ShowMessageBox", true, "").Value, "dedicated file A");
        True(fileB.Bind("config", "ShowMessageBox", false, "").Value, "dedicated file B");
        var snapshot = Options.ExportText();
        messageA.Reset(); messageB.Reset();
        Options.ImportText(snapshot);
        True(!messageA.Value && messageB.Value, "mod-scoped text round trip");
        var scopeA = modA.OptionsScope();
        var scopeB = modB.OptionsScope();
        True(ReferenceEquals(scopeA, modA.OptionsScope()), "scope views are cached per mod");
        Equal(modAId, scopeA.OwnerModGuid, "scope owner A");
        Equal(modBId, scopeB.OwnerModGuid, "scope owner B");
        Equal(string.Empty, DspCore.Options.OwnerModGuid, "global registry has no owner");
        False(scopeA.GetBool(sharedSection, "Config", true), "scoped lookup A config");
        True(scopeB.GetBool(sharedSection, "Config", false), "scoped lookup B config");
        False(scopeA.GetBool(sharedSection, "ShowMessageBox", true), "scoped lookup A ShowMessageBox");
        True(scopeB.GetBool(sharedSection, "ShowMessageBox", false), "scoped lookup B ShowMessageBox");

        Equal(3, scopeA.GetAll().Count, "scope A owns three options");
        Equal(2, scopeB.GetAll().Count, "scope B owns two options");
        True(scopeA.GetAll().All(option => option.OwnerModGuid == modAId), "scope A snapshot owners");
        True(scopeB.GetAll().All(option => option.OwnerModGuid == modBId), "scope B snapshot owners");
        Equal(5, DspCore.Options.GetAll().Count, "global snapshot keeps all scoped options");

        Equal(1, scopeA.GetPages().Count, "scope A page snapshot count");
        Equal("Alpha Settings", scopeA.GetPages().Single().Title, "scope A page title");
        Equal(1, scopeB.GetPages().Count, "scope B page snapshot count");
        Equal("Beta Settings", scopeB.GetPages().Single().Title, "scope B page title");
        Equal(2, DspCore.Options.GetPages().Count, "same page id isolated across mods");

        var exportedA = scopeA.ExportValues();
        var exportedB = scopeB.ExportValues();
        Equal(3, exportedA.Count, "scope A export count");
        Equal(2, exportedB.Count, "scope B export count");
        True(exportedA.All(value => value.OwnerModGuid == modAId), "scope A export owner metadata");
        True(exportedB.All(value => value.OwnerModGuid == modBId), "scope B export owner metadata");
        Equal("False", exportedA.Single(value => value.Key == "Config").Value, "scope A exported config");
        Equal("True", exportedB.Single(value => value.Key == "Config").Value, "scope B exported config");
        Equal("False", exportedA.Single(value => value.Key == "ShowMessageBox").Value, "scope A exported ShowMessageBox");
        Equal("True", exportedB.Single(value => value.Key == "ShowMessageBox").Value, "scope B exported ShowMessageBox");

        var globalExport = Options.ExportValues();
        Equal(5, globalExport.Count, "global export count");
        Equal(2, globalExport.Count(value => value.Key == "ShowMessageBox"), "global export keeps both ShowMessageBox entries");
        True(Options.ExportText().Contains('\t'), "global text export includes delimiter");
        True(scopeA.ExportText().Split('\n').Count(line => line.Contains('\t')) >= 3, "scope A text export has rows");

        DspCore.Options.Register(new OptionDescriptor("Legacy", "Key", "legacy-default", "Legacy option."));
        Equal("legacy-default", DspCore.Options.GetString("Legacy", "Key"), "legacy root registry lookup preserved");
        Equal("7", DspCore.Options.GetString("AlphaOnly", "Count"), "root lookup finds unique scoped option");
        Equal(7, DspCore.Options.GetInt("AlphaOnly", "Count"), "root int lookup finds unique scoped option");
        Equal(6, DspCore.Options.GetAll().Count, "global snapshot includes legacy option");
        True(scopeA.GetAll().All(option => option.OwnerModGuid == modAId), "legacy option stays outside mod scope");

        var scopedMode = sectionB.BindEnum("Mode", TestMode.Second, "Scoped mode");
        Equal(TestMode.Second, scopedMode.Value, "scoped enum default value");
        Equal("Second", DspCore.Options.GetString(sharedSection, "Mode"), "root lookup finds scoped enum");
        var first = sectionA.BindInt("Count", 12, "Dedicated key");
        var other = sectionB.BindInt("Count", 23, "Different dedicated key");
        var foreign = scopeA.ImportValues(scopeB.ExportValues());
        Equal(0, foreign.AppliedCount, "no foreign rows applied");
        Equal(12, first.Value, "scope import ignores values owned by another mod");
        Equal(23, other.Value, "cross-scope import leaves source intact");
        var mixed = scopeA.ImportValues([
            new OptionValueSnapshot(sharedSection, "Count", "45") { OwnerModGuid = modBId },
            new OptionValueSnapshot(sharedSection, "Count", "17") { OwnerModGuid = modAId },
            new OptionValueSnapshot(sharedSection, "Count", "bad") { OwnerModGuid = modAId }]);
        Equal(1, mixed.AppliedCount, "only valid local row applies");
        Equal(2, mixed.SkippedCount, "report accounts for foreign and malformed rows");
        Equal(17, first.Value, "malformed tail cannot undo a successful write");
        Equal(23, other.Value, "rejected foreign row cannot edit source");
        var sharedA = pageA.Section("common").BindBool("ShowMessageBox", true, "Shared file A");
        var sharedB = pageB.Section("common").BindBool("ShowMessageBox", false, "Shared file B");
        sharedA.Value = false;
        sharedB.Value = true;
        True(!sharedA.Value && sharedB.Value, "shared file sections remain independent");
        var replacement = new BepInEx.Configuration.ConfigFile();
        replacement.Bind("config", "Count", 91, "");
        OptionRuntime.RegisterSectionConfig(modAId, sharedSection, replacement);
        Equal(91, first.Value, "existing handles follow a new config file");
        var detached = fileA.Bind(sharedSection, "Count", 0, "");
        Equal(17, detached.Value, "old file retains last imported value");
        detached.Value = 37;
        Equal(91, first.Value, "late edits from old file cannot update live handle");
        first.Value = 88;
        Equal(88, replacement.Bind(sharedSection, "Count", 0, "").Value, "handle writes to replacement file");
        Equal(37, detached.Value, "writing live handle cannot change detached file");
        first.Value = 91;
        long before = GC.GetAllocatedBytesForCurrentThread();
        int sum = 0;
        for (int i = 0; i < 10000; i++) sum += first.Value;
        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before, "reactive option reads do not serialize or box");
        Equal(910000, sum, "cached typed reads");
        True(ThrowsArgumentException(() => DspCore.Options.Scope(" ")), "blank scope owner rejected");
        True(ThrowsArgumentException(() => modA.OptionsPage(" ")), "blank option page title rejected");
    }

    private static bool ThrowsArgumentException(Action action)
    {
        try
        {
            action();
        }
        catch (ArgumentException)
        {
            return true;
        }

        return false;
    }
}
