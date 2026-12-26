using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ExclusiveDomainsTests()
    {
        const string domain = ExclusiveDomains.GalaxyGeneration;
        string[] compatible = [" mod.c ", "MOD.C"];
        DspCore.Diagnostics.ClaimExclusiveDomain(" mod.a ", "  vanilla:galaxy-gen ", "first", compatible);
        compatible[0] = "mod.b";
        var first = Diagnostics.GetExclusiveDomainClaims().Single();
        DspCore.Diagnostics.ClaimExclusiveDomain("MOD.A", domain.ToUpperInvariant(), "new", "mod.d", "mod.c");
        DspCore.Diagnostics.ClaimExclusiveDomain("mod.a", domain, "  ", "MOD.D");
        var updated = Diagnostics.GetExclusiveDomainClaims().Single();
        Equal("first", first.Reason, "claim snapshot");
        Equal("new", updated.Reason, "last nonempty reason");
        Equal("mod.a", updated.OwnerModGuid, "trimmed owner");
        Equal(domain, updated.DomainId, "trimmed domain");
        True(updated.CompatibleModGuids.SequenceEqual(["mod.c", "mod.d"]), "idempotent union");
        DspCore.Diagnostics.DeclareDomainCompatibleWith("helper", domain, "mod.a");
        Equal(1, Diagnostics.GetExclusiveDomainClaims().Count, "compatibility alone does not claim a domain");
        DspCore.Diagnostics.DeclareDomainCompatibleWith("MOD.C", domain, "helper");
        DspCore.Diagnostics.ClaimExclusiveDomain("MOD.C", domain);
        Equal("helper", Diagnostics.GetExclusiveDomainClaims()[1].CompatibleModGuids.Single(), "compatibility before claim");
        DspCore.Diagnostics.ClaimExclusiveDomain("mod.b", domain, "second", "mod.c");
        DspCore.Diagnostics.ClaimExclusiveDomain("mod.a", ExclusiveDomains.VanillaOverhaul);
        Equal(1, Diagnostics.GetExclusiveDomainConflicts().Count, "one unordered pair");
        for (int i = 0; i < 2; i++)
        {
            Equal(DiagnosticSeverity.Error, Diagnostics.RunBuiltInChecks().Single(x => x.Code == "mod.conflict.exclusiveDomain").Severity, "stable domain error");
            False(ConflictAlertRuntime.CheckEntry(), "each entry attempt checks the same unresolved pair even before UI creation");
        }
        string text = ErrorDiagnosticText.Build("", 1, 0);
        True(text.Contains("== Conflict Governance ==") && text.Contains(domain + " | mod.a (new) | mod.b (second)"), "domain snapshot with reasons");

        UIDialogGroup.Instance = new();
        Resources.MessageBox = new GameObject { Component = new UIMessageBox() };
        Application.isBatchMode = true;
        ConflictAlertRuntime.Postfix();
        Application.isBatchMode = false;
        Resources.MessageBox.Component = null;
        ConflictAlertRuntime.Postfix();
        Equal(0, UIMessageBox.Messages.Count, "headless and missing components");
        Resources.MessageBox.Component = new UIMessageBox();
        ConflictAlertRuntime.Postfix();
        ConflictAlertRuntime.Postfix();
        True(UIMessageBox.Messages.Single().Contains("mod.b (second)"), "one alert per startup");
        ConflictAlertRuntime.ResetForTests();
        Localization.isZHCN = true;
        ConflictAlertRuntime.Postfix();
        True(UIMessageBox.Messages[1].Contains("模组冲突"), "Chinese alert");
        UIMessageBox.Messages.Clear();
        Localization.isZHCN = false;
        Resources.MessageBox = null;
        UIDialogGroup.Instance = null;

        DspCore.Diagnostics.DeclareDomainCompatibleWith("mod.b", domain, " MOD.A ");
        Equal(0, Diagnostics.GetExclusiveDomainConflicts().Count, "unilateral compatibility");
        True(ConflictAlertRuntime.CheckEntry(), "the next attempt uses the resolved claims");
        False(Diagnostics.RunBuiltInChecks().Any(i => i.Code == "mod.conflict.exclusiveDomain"),
            "one compatibility declaration also clears the previous diagnostic");
        DspCore.Diagnostics.DeclareDomainCompatibleWith("mod.a", domain, "mod.b");
        Equal(0, Diagnostics.RunBuiltInChecks().Count(i => i.Code == "mod.conflict.exclusiveDomain"), "bilateral resolution removes stale errors");
        DspCore.Diagnostics.ClaimExclusiveDomain("mod.b", ExclusiveDomains.VanillaOverhaul);
        Equal(ExclusiveDomains.VanillaOverhaul, Diagnostics.GetExclusiveDomainConflicts().Single().DomainId, "compatibility scoped to domain");
        DspCore.Diagnostics.DeclareDomainCompatibleWith("mod.a", ExclusiveDomains.VanillaOverhaul, "mod.b");
        Equal(1, Diagnostics.GetExclusiveDomainConflicts().Count, "overhauls cannot waive exclusivity");
        Reject<ArgumentException>(() => DspCore.Diagnostics.ClaimExclusiveDomain(" ", domain));
        Reject<ArgumentException>(() => DspCore.Diagnostics.ClaimExclusiveDomain("mod.a", " "));
    }

    private static void DefaultModKindAndConflictGate()
    {
        var normal = new BepInEx.BaseUnityPlugin();
        normal.Info.Metadata.GUID = "normal";
        normal.Info.Location = System.IO.Path.Combine("demo", "normal.dll");
        var standard = DspCore.Bind(normal);
        Equal(ModKind.Standard, standard.Kind, "ordinary plugin only needs its instance");
        Equal("demo", standard.RootPath, "default assets beside the plugin");
        var pack = standard.Resources;
        True(ReferenceEquals(pack, pack.SetRootDirectory("art").SetRootDirectory("assets")), "root directory configuration keeps the same resource pack");
        Equal("demo/assets", pack.RootPath, "repeated paths are relative to the plugin, including earlier pack references");
        Reject<ArgumentException>(() => pack.SetRootDirectory(" "));
        Equal("demo/assets", standard.RootPath, "invalid directory preserves the last root");
        False(typeof(ModResources).GetMethods().Any(m => m.Name == "Assets"), "ambiguous ModContext.Assets helper stays removed");
        Equal(0, Diagnostics.GetExclusiveDomainClaims().Count, "ordinary binding claims no overhaul domain");
        False(typeof(Veins).GetMethods().Any(m => m.Name == "SetColor" && m.GetParameters()[0].ParameterType == typeof(string)), "vein color must take its owner from mod");
        var plugins = BepInEx.Bootstrap.Chainloader.PluginInfos;
        plugins["a"] = new BepInEx.PluginInfo { Metadata = new() { GUID = "a" }, Instance = new(), Dependencies = [new(DSPCorePlugin.PluginGuid)] };
        False(ConflictAlertRuntime.CheckEntry(), "missing binding blocks even without a dialog");
        var plugin = plugins["a"].Instance!;
        plugin.Info.Metadata.GUID = "a";
        Reject<ArgumentNullException>(() => DspCore.Bind(null!));
        Reject<ArgumentException>(() => standard.CompatibleWith(ExclusiveDomain.GalaxyGeneration, " "));
        Reject<ArgumentNullException>(() => standard.Exclusive(null!));
        Equal(0, Diagnostics.GetExclusiveDomainClaims().Count, "failed binding leaves no partial claims");
        False(ConflictAlertRuntime.CheckEntry(), "a failed bind cannot satisfy the plugin binding requirement");
        Reject<ArgumentException>(() => ExclusiveDomain.Custom(" VANILLA:OVERHAUL "));
        Reject<ArgumentException>(() => ExclusiveDomain.Custom(" Resource:vein:1 "));
        False(Achievements.ShouldBlockCompetitiveUpload() || DspCore.Achievements.ShouldBlockAchievementAccess(), "invalid configuration leaves policies untouched");
        var bound = DspCore.Bind(plugin).AsVanillaOverhaul()
            .CompatibleWith(ExclusiveDomain.GalaxyGeneration, "ally").Exclusive(ExclusiveDomain.GalaxyGeneration)
            .SetCompetitiveUploadBlocked(true).SetVanillaAchievementsEnabled(false, "sandbox");
        bound.Resources.SetRootDirectory("art");
        True(bound.RootPath.EndsWith("art") && Achievements.ShouldBlockCompetitiveUpload() && DspCore.Achievements.ShouldBlockAchievementAccess(), "binding commits assets and both policies");
        True(Diagnostics.GetExclusiveDomainClaims().Single(c => c.DomainId == ExclusiveDomain.GalaxyGeneration.Id).CompatibleModGuids.Contains("ally"), "compatibility can precede a claim");
        Equal("a", bound.Guid, "plugin identity comes from metadata");
        bound.AsVanillaOverhaul();
        Equal(ModKind.VanillaOverhaul, DspCore.Bind(plugin).Kind, "repeated binding cannot downgrade an overhaul");
        Equal("demo/assets", DspCore.Bind(normal).RootPath, "repeated binding keeps the configured assets");
        Equal(2, Diagnostics.GetExclusiveDomainClaims().Count, "automatic and extra domains bound once");
        True(ConflictAlertRuntime.CheckEntry(), "one overhaul and one regular mod coexist");
        var other = new BepInEx.BaseUnityPlugin();
        other.Info.Metadata.GUID = "b";
        DspCore.Bind(other).AsVanillaOverhaul();
        Application.isBatchMode = true;
        False(ConflictAlertRuntime.CheckEntry(), "headless conflict is fatal");
        Application.isBatchMode = false;
        UIDialogGroup.Instance = new();
        Resources.MessageBox = new GameObject { Component = new UIMessageBox() };
        UIMessageBox.Messages.Clear();
        bool result = true;
        DSPGame.IsMenuDemo = false;
        False(SaveRuntimePatches.AllowNewGame(), "new game blocked");
        False(SaveRuntimePatches.PreLoadCurrentGame("test", ref result, out var state), "load blocked before callbacks");
        True(!result && state == null, "no stale save context");
        Equal(2, UIMessageBox.Messages.Count, "each attempt alerts again");
        DSPGame.IsMenuDemo = true;
        True(SaveRuntimePatches.AllowNewGame(), "menu demo still loads");
        DSPGame.IsMenuDemo = false;
        UIMessageBox.Messages.Clear();
        UIDialogGroup.Instance = null;
        Resources.MessageBox = null;
        foreach (var order in new[] { new[] { "a", "b" }, new[] { "b", "a" } })
        {
            DspCore.ResetForTests();
            var first = DspCore.Bind(order[0], ModKind.Standard);
            var second = DspCore.Bind(order[1], ModKind.Standard);
            first.Warn("test.owner", "first");
            second.Warn("test.owner", "second");
            SequenceEqual(order, Diagnostics.GetIssues().Where(i => i.Code == "test.owner").Select(i => i.OwnerModGuid), "each report keeps its bound owner");
            int allocated = first.CreateVein("ore", 1001, VeinCategory.Normal, default).Name("Ore").Register();
            True(first.TryGetVeinId("ore", out int id) && id == allocated, "local lookup inherits owner");
            False(second.TryGetVeinId("ore", out _), "second mod cannot resolve the first mod's local key");
            first.SetVeinColor(EVeinType.Copper, default);
            first.SetVeinColor(EVeinType.Copper, default);
            second.SetVeinColor(EVeinType.Iron, default);
            True(ConflictAlertRuntime.CheckEntry(), "different veins and repeated owner are allowed");
            second.SetVeinColor(EVeinType.Copper, default);
            False(ConflictAlertRuntime.CheckEntry(), "same vein blocks regardless of order");
            True(Diagnostics.GetExclusiveDomainConflicts().Single().DomainId.StartsWith("resource:vein:"), "vein identity visible");
        }
        DspCore.ResetForTests();
        var vein = new VeinProto { ID = (int)EVeinType.Copper };
        LDB.veins.dataArray = [vein];
        DspCore.ProtoRegistration.Data("a", _ => vein.MiningTime++);
        DspCore.ProtoRegistration.DataFinalFixes("b", _ => vein.MiningItem++);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
        False(ConflictAlertRuntime.CheckEntry(), "vanilla vein audit across phases and fields");
    }

    private static void HarmonyCollisionTests()
    {
        var target = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;
        var skip = typeof(bool).GetMethod(nameof(bool.Parse), [typeof(string)])!;
        var plain = typeof(GC).GetMethod(nameof(GC.Collect), Type.EmptyTypes)!;
        var a = new Patch(plain, "a");
        var b = new Patch(plain, "b");
        var c = new Patch(plain, "c");
        var gate = new Patch(target, "a", before: ["b"]);
        HarmonyPatchCollision? Classify(Patch[]? prefixes = null, Patch[]? postfixes = null, Patch[]? transpilers = null) =>
            HarmonyConflictAudit.Classify(target, new(prefixes, postfixes, transpilers, null));
        True(Classify(postfixes: [a, b]) == null, "postfix only");
        True(Classify([a, b], [c], [a, a]) == null, "void prefixes with one transpiler owner");
        True(Classify([gate], [a]) == null, "same owner");
        foreach (var owners in new[] { new[] { b, a, b }, new[] { a, b, b } })
        {
            var trans = Classify(transpilers: owners)!;
            SequenceEqual(new[] { "a", "b" }, trans.Owners, "owners deduplicate independently of patch order");
            True(trans.TranspilerCount == 3 && !trans.HasBoolPrefix && !trans.IsOrdered, "count every transpiler even for repeated owners");
        }
        True(Classify([gate], [b]) is { HasBoolPrefix: true, IsOrdered: true }, "bool prefix with before edge");
        False(Classify([gate], [b, c])!.IsOrdered, "all conflicting pairs require an edge");
        var orderedC = new Patch(plain, "c", after: ["a"]);
        True(Classify([gate], [b, orderedC])!.IsOrdered, "postfix pair does not require an edge");
        True(Classify([gate], [orderedC, b])!.IsOrdered, "reverse enumeration keeps both independent ordering edges");
        var patches = new HarmonyLib.Patches([gate], [b], null, null);
        Harmony.SetPatchesForTests(target, patches);
        Harmony.SetPatchesForTests(skip, new(null, [a, b], null, null));
        try
        {
            DiagnosticRuntime.RunPostLoadChecks();
            DiagnosticRuntime.RunPostLoadChecks();
            Equal(DiagnosticSeverity.Info, Diagnostics.GetIssues().Single(i => i.Code == "harmony.patch.collision").Severity, "informational severity");
            True(ConflictAlertRuntime.CheckEntry(), "an ordered patch collision remains advisory");
            Equal(0, DspCore.Errors.Reports.Count, "no error popup");
            string method = Diagnostics.GetHarmonyPatchCollisions().Single().TargetMethod;
            var text = ErrorDiagnosticText.Build("", 1, 0).Split("== Conflict Governance ==")[1];
            True(text.Contains(method + " | a, b") && text.Contains("ordered=True"), "patch details independent of map limit");
        }
        finally { Harmony.ResetPatchesForTests(); }
    }
}
