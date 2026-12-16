using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void OptionScopeTests()
    {
        const string modA = "mod.alpha";
        const string modB = "mod.beta";
        const string sharedSection = "config";

        var fileA = new BepInEx.Configuration.ConfigFile();
        var fileB = new BepInEx.Configuration.ConfigFile();
        OptionRuntime.BindForTests();
        Options.UseConfigFile(modA, sharedSection, fileA);
        Options.UseConfigFile(modB, sharedSection, fileB);
        var pageA = Options.Page("settings", modA, "Alpha Settings");
        var pageB = Options.Page("settings", modB, "Beta Settings");
        var sectionA = pageA.Section(sharedSection);
        var sectionB = pageB.Section(sharedSection);

        var configA = sectionA.BindBool("Config", true, "Alpha config toggle.");
        var configB = sectionB.BindBool("Config", false, "Beta config toggle.");
        var messageA = sectionA.BindBool("ShowMessageBox", true, "Alpha message toggle.");
        var messageB = sectionB.BindBool("ShowMessageBox", false, "Beta message toggle.");
        int uniqueCount = pageA.Section("AlphaOnly").Int("Count", 7, "Alpha-only count.");

        Equal(7, uniqueCount, "scoped short entry reads its default");
        True(configA.Value, "mod A config default");
        False(configB.Value, "mod B config default");
        True(messageA.Value, "mod A ShowMessageBox default");
        False(messageB.Value, "mod B ShowMessageBox default");

        int changedA = 0;
        int changedB = 0;
        messageA.Changed += _ => changedA++;
        messageB.Changed += _ => changedB++;
        configA.Value = false;
        configB.Value = true;
        messageA.Value = false;
        messageB.Value = true;

        False(configA.Value, "mod A config updated independently");
        True(configB.Value, "mod B config updated independently");
        False(messageA.Value, "mod A ShowMessageBox updated independently");
        True(messageB.Value, "mod B ShowMessageBox updated independently");
        Equal(1, changedA, "mod A ShowMessageBox change handler fired once");
        Equal(1, changedB, "mod B ShowMessageBox change handler fired once");

        False(fileA.Bind("config", "ShowMessageBox", true, "").Value, "dedicated file A");
        True(fileB.Bind("config", "ShowMessageBox", false, "").Value, "dedicated file B");
        var snapshot = Options.ExportText();
        messageA.Reset(); messageB.Reset();
        Options.ImportText(snapshot);
        True(!messageA.Value && messageB.Value, "mod-scoped text round trip");
        var scopeA = Options.Scope(modA);
        var scopeB = Options.Scope(modB);
        True(ReferenceEquals(scopeA, Options.Scope(modA)), "scope views are cached per mod");
        Equal(modA, scopeA.OwnerModGuid, "scope owner A");
        Equal(modB, scopeB.OwnerModGuid, "scope owner B");
        Equal(string.Empty, DspCore.Options.OwnerModGuid, "global registry has no owner");
        False(scopeA.GetBool(sharedSection, "Config", true), "scoped lookup A config");
        True(scopeB.GetBool(sharedSection, "Config", false), "scoped lookup B config");
        False(scopeA.GetBool(sharedSection, "ShowMessageBox", true), "scoped lookup A ShowMessageBox");
        True(scopeB.GetBool(sharedSection, "ShowMessageBox", false), "scoped lookup B ShowMessageBox");

        Equal(3, scopeA.GetAll().Count, "scope A owns three options");
        Equal(2, scopeB.GetAll().Count, "scope B owns two options");
        True(scopeA.GetAll().All(option => option.OwnerModGuid == modA), "scope A snapshot owners");
        True(scopeB.GetAll().All(option => option.OwnerModGuid == modB), "scope B snapshot owners");
        Equal(5, DspCore.Options.GetAll().Count, "global snapshot keeps all scoped options");

        Equal(1, scopeA.GetPages().Count, "scope A page snapshot count");
        Equal("Alpha Settings", scopeA.GetPages().Single().Title, "scope A page title");
        Equal(1, scopeB.GetPages().Count, "scope B page snapshot count");
        Equal("Beta Settings", scopeB.GetPages().Single().Title, "scope B page title");
        Equal(2, DspCore.Options.GetPages().Count, "same page id isolated across mods");

        Options.RegisterVersion(modA, "1");
        Options.RegisterVersion(modB, "2");
        Equal("1", scopeA.GetVersions().Single().Version, "scope A version snapshot");
        Equal("2", scopeB.GetVersions().Single().Version, "scope B version snapshot");
        Equal(2, DspCore.Options.GetVersions().Count, "global version snapshot");

        var exportedA = scopeA.ExportValues();
        var exportedB = scopeB.ExportValues();
        Equal(3, exportedA.Count, "scope A export count");
        Equal(2, exportedB.Count, "scope B export count");
        True(exportedA.All(value => value.OwnerModGuid == modA), "scope A export owner metadata");
        True(exportedB.All(value => value.OwnerModGuid == modB), "scope B export owner metadata");
        Equal("False", exportedA.Single(value => value.Key == "Config").Value, "scope A exported config");
        Equal("True", exportedB.Single(value => value.Key == "Config").Value, "scope B exported config");
        Equal("False", exportedA.Single(value => value.Key == "ShowMessageBox").Value, "scope A exported ShowMessageBox");
        Equal("True", exportedB.Single(value => value.Key == "ShowMessageBox").Value, "scope B exported ShowMessageBox");

        var globalExport = Options.ExportValues();
        Equal(5, globalExport.Count, "global export count");
        Equal(2, globalExport.Count(value => value.Key == "ShowMessageBox"), "global export keeps both ShowMessageBox entries");
        True(Options.ExportText().Contains('\t'), "global text export includes delimiter");
        True(scopeA.ExportText().Split('\n').Count(line => line.Contains('\t')) >= 3, "scope A text export has rows");

        Options.String("Legacy", "Key", "legacy-default", "Legacy option.");
        Equal("legacy-default", Options.GetString("Legacy", "Key"), "legacy unscoped lookup preserved");
        Equal("legacy-default", DspCore.Options.GetString("Legacy", "Key"), "legacy registry lookup preserved");
        Equal("7", Options.GetString("AlphaOnly", "Count"), "backward compatible lookup finds unique scoped option");
        Equal(7, Options.GetInt("AlphaOnly", "Count"), "backward compatible int lookup finds unique scoped option");
        Equal(6, DspCore.Options.GetAll().Count, "global snapshot includes legacy option");
        True(scopeA.GetAll().All(option => option.OwnerModGuid == modA), "legacy option stays outside mod scope");

        sectionB.BindEnum("Mode", TestMode.Second, "Scoped mode");
        Equal(TestMode.Second, Options.GetEnum(sharedSection, "Mode", TestMode.First), "legacy enum lookup finds scoped option");
        var first = sectionA.BindInt("Count", 12, "Dedicated key");
        var other = sectionB.BindInt("Count", 23, "Different dedicated key");
        scopeA.ImportValues(scopeB.ExportValues());
        Equal(12, first.Value, "scope import ignores values owned by another mod");
        Equal(23, other.Value, "cross-scope import leaves source intact");
        var sharedA = pageA.Section("common").BindBool("ShowMessageBox", true, "Shared file A");
        var sharedB = pageB.Section("common").BindBool("ShowMessageBox", false, "Shared file B");
        sharedA.Value = false;
        sharedB.Value = true;
        True(!sharedA.Value && sharedB.Value, "shared file sections remain independent");
        var replacement = new BepInEx.Configuration.ConfigFile();
        replacement.Bind("config", "Count", 91, "");
        Options.UseConfigFile(modA, sharedSection, replacement);
        Equal(91, first.Value, "existing handles follow a new config file");
        long before = GC.GetAllocatedBytesForCurrentThread();
        int sum = 0;
        for (int i = 0; i < 10000; i++) sum += first.Value;
        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before, "reactive option reads do not serialize or box");
        Equal(910000, sum, "cached typed reads");
        True(ThrowsArgumentException(() => Options.Scope(" ")), "blank scope owner rejected");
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
