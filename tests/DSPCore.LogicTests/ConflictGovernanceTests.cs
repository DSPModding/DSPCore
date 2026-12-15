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
        Diagnostics.ClaimExclusiveDomain(" mod.a ", "  vanilla:galaxy-gen ", "first", compatible);
        compatible[0] = "mod.b";
        var first = Diagnostics.GetExclusiveDomainClaims().Single();
        Diagnostics.ClaimExclusiveDomain("MOD.A", domain.ToUpperInvariant(), "new", "mod.d", "mod.c");
        Diagnostics.ClaimExclusiveDomain("mod.a", domain, "  ", "MOD.D");
        var updated = Diagnostics.GetExclusiveDomainClaims().Single();
        Equal("first", first.Reason, "claim snapshot");
        Equal("new", updated.Reason, "last nonempty reason");
        Equal("mod.a", updated.OwnerModGuid, "trimmed owner");
        Equal(domain, updated.DomainId, "trimmed domain");
        True(updated.CompatibleModGuids.SequenceEqual(["mod.c", "mod.d"]), "idempotent union");
        Diagnostics.DeclareDomainCompatibleWith("helper", domain, "mod.a");
        Equal(1, Diagnostics.GetExclusiveDomainClaims().Count, "compatibility alone does not claim a domain");
        Diagnostics.DeclareDomainCompatibleWith("MOD.C", domain, "helper");
        Diagnostics.ClaimExclusiveDomain("MOD.C", domain);
        Equal("helper", Diagnostics.GetExclusiveDomainClaims()[1].CompatibleModGuids.Single(), "compatibility before claim");
        Diagnostics.ClaimExclusiveDomain("mod.b", domain, "second", "mod.c");
        Diagnostics.ClaimExclusiveDomain("mod.a", ExclusiveDomains.VanillaOverhaul);
        Equal(1, Diagnostics.GetExclusiveDomainConflicts().Count, "one unordered pair");
        for (int i = 0; i < 2; i++)
            Equal(DiagnosticSeverity.Error, Diagnostics.RunBuiltInChecks().Single(x => x.Code == "mod.conflict.exclusiveDomain").Severity, "stable domain error");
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

        Diagnostics.DeclareDomainCompatibleWith("mod.b", domain, " MOD.A ");
        Equal(0, Diagnostics.GetExclusiveDomainConflicts().Count, "unilateral compatibility");
        Diagnostics.DeclareDomainCompatibleWith("mod.a", domain, "mod.b");
        Equal(0, Diagnostics.RunBuiltInChecks().Count(i => i.Code == "mod.conflict.exclusiveDomain"), "bilateral resolution removes stale errors");
        Diagnostics.ClaimExclusiveDomain("mod.b", ExclusiveDomains.VanillaOverhaul);
        Equal(ExclusiveDomains.VanillaOverhaul, Diagnostics.GetExclusiveDomainConflicts().Single().DomainId, "compatibility scoped to domain");
        Reject<ArgumentException>(() => Diagnostics.ClaimExclusiveDomain(" ", domain));
        Reject<ArgumentException>(() => Diagnostics.ClaimExclusiveDomain("mod.a", " "));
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
        var trans = Classify(transpilers: [b, a, b])!;
        True(trans.Owners.SequenceEqual(["a", "b"]) && trans.TranspilerCount == 3 && !trans.HasBoolPrefix && !trans.IsOrdered, "transpiler owners and count");
        True(Classify([gate], [b]) is { HasBoolPrefix: true, IsOrdered: true }, "bool prefix with before edge");
        False(Classify([gate], [b, c])!.IsOrdered, "all conflicting pairs require an edge");
        True(Classify([gate], [b, new Patch(plain, "c", after: ["a"])])!.IsOrdered, "postfix pair does not require an edge");
        var patches = new HarmonyLib.Patches([gate], [b], null, null);
        Harmony.SetPatchesForTests(target, patches);
        Harmony.SetPatchesForTests(skip, new(null, [a, b], null, null));
        try
        {
            DiagnosticRuntime.RunPostLoadChecks();
            DiagnosticRuntime.RunPostLoadChecks();
            Equal(DiagnosticSeverity.Info, Diagnostics.GetIssues().Single(i => i.Code == "harmony.patch.collision").Severity, "informational severity");
            Equal(0, DspCore.Errors.Reports.Count, "no error popup");
            string method = Diagnostics.GetHarmonyPatchCollisions().Single().TargetMethod;
            var text = ErrorDiagnosticText.Build("", 1, 0).Split("== Conflict Governance ==")[1];
            True(text.Contains(method + " | a, b") && text.Contains("ordered=True"), "patch details independent of map limit");
        }
        finally { Harmony.ResetPatchesForTests(); }
    }
}
