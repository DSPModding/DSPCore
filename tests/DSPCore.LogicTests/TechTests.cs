using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ContentPresentation()
    {
        ContentPresentationRuntime.ResetForTests();
        var owner = DspCore.Bind("owner", ModKind.Standard);
        var second = DspCore.Bind("other", ModKind.Standard);
        int installs = 0, total = 0;
        ContentPresentationRuntime.OnFirstRegistration(() => installs++);
        True(owner.RegisterTechUnlockEffect(771, (_, value, level) => total += (int)value * level), "register effect");
        False(second.RegisterTechUnlockEffect(771, (_, _, _) => total = -1), "another owner cannot replace effect");
        ContentPresentationRuntime.ApplyUnlockEffect(new GameHistoryData(), 771, 2, 3);
        Equal(6, total, "effect applied");
        True(owner.RegisterTechUnlockEffect(771, text: (_, value) => $"Slots +{value}"), "same owner adds panel text");
        False(second.RegisterTechUnlockEffect(771, text: (_, _) => "wrong"), "another owner cannot replace panel text");
        ContentPresentationRuntime.ApplyUnlockEffect(new GameHistoryData(), 771, 2, 1);
        Equal(8, total, "adding text preserves the effect callback");
        int[] gifts = [1101], quantities = [2];
        var reward = new TechProto();
        True(ReferenceEquals(reward, reward.GrantItems(gifts, quantities)), "grant returns the same tech");
        gifts[0] = 1102;
        quantities[0] = 3;
        Reject<ArgumentException>(() => reward.GrantItems(gifts, []));
        Equal(1101, reward.AddItems[0], "failed replacement and source edits preserve item");
        Equal(2, reward.AddItemCounts[0], "grant snapshots quantities");
        var tech = new TechProto { UnlockFunctions = [1, 771], UnlockValues = [1, 2] };
        Equal("original\r\nSlots +2", ContentPresentationRuntime.AppendUnlockEffectText(tech, "original"), "preserve vanilla text");
        var item = new ItemProto { ID = 42, DescFields = [1, 80] };
        new ItemProtoBuilder(owner.Guid, "item", item).PropertyDisplay(80, () => "Capacity", () => "20");
        False(second.SetPropertyDisplay(42, 80, name: () => "Wrong"), "another owner cannot replace property");
        Equal("Capacity", ContentPresentationRuntime.ResolveItemPropertyName(item, 1, ""), "custom label");
        Equal("20", ContentPresentationRuntime.ResolveItemPropertyValue(item, 1, ""), "custom value");
        Equal("old", ContentPresentationRuntime.ResolveItemPropertyValue(item, 0, "old"), "vanilla field");
        item.ID++;
        Equal("20", ContentPresentationRuntime.ResolveItemPropertyValue(item, 1, "old"), "same item after ID reassignment");
        var other = new ItemProto { ID = 42, DescFields = [1, 80] };
        Equal("old", ContentPresentationRuntime.ResolveItemPropertyValue(other, 1, "old"), "different item reusing old ID");
        Equal(1, installs, "install patches once");
        ContentPresentationRuntime.ResetForTests();
    }

    private static void TechPages()
    {
        var vanilla = new TechProto { ID = 1999 };
        var legacy = new TechProto { ID = 2000 };
        var moved = new TechProto().SetPage(TechPage.Technology);
        moved.ID = 8100;
        LDB.techs.dataArray = [vanilla, legacy, moved];
        var directory = Directory.CreateDirectory(Path.Combine(BepInEx.Paths.ConfigPath, "DSPCore"));
        File.WriteAllText(Path.Combine(directory.FullName, "StableProtoIds.tsv"), "Tech\tmod\tpreferred\t1500\n");
        var mod = DspCore.Bind("mod", ModKind.Standard);
        var data = mod.TestPhase();
        var dynamicTech = data.CreateTech("dynamic");
        var next = data.CreateTech("tech-1951").PreTech("tech-1952").Matrix(6001, 10);
        var prior = data.CreateTech("tech-1952");
        var preferred = data.CreateTech(new ProtoStableId("preferred", 3401));
        var occupied = data.CreateTech(new ProtoStableId("occupied", 1999));
        var upgrade = data.CreateTech(new ProtoStableId("upgrade", 1002)).Page(TechPage.Upgrade);
        var explicitTech = data.CreateTech(new ProtoStableId("high", 3100)).Page(TechPage.Upgrade).Page(TechPage.Technology);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        True(dynamicTech.Id is >= 9000 and < 12000 && occupied.Id >= 9000, "automatic tech range");
        Equal(1500, preferred.Id, "persisted ID wins over preference");
        var updates = mod.TestPhase(CoreDataPhase.DataUpdates);
        True(updates.TryGetTechId("tech-1952", out int resolved), "layout reference resolves after Data");
        Equal(prior.Id, resolved, "edited prerequisite uses assigned ID");
        Equal(prior.Id, next.Proto.PreTechs.Single(), "new prerequisite uses assigned ID");
        Equal(10, next.Proto.ItemPoints.Single(), "matrix points retained");
        foreach (var tech in new[] { vanilla, moved, dynamicTech.Proto, explicitTech.Proto, occupied.Proto })
        {
            Equal(0, TechPageRuntime.PageForProto(tech), "technology object");
            Equal(0, TechPageRuntime.PageForId(tech.ID), "technology lookup");
        }
        foreach (var tech in new[] { legacy, preferred.Proto, upgrade.Proto })
        {
            Equal(1, TechPageRuntime.PageForProto(tech), "upgrade object");
            Equal(1, TechPageRuntime.PageForId(tech.ID), "upgrade lookup");
        }
        var saved = new ProtoIdSnapshot([new(ProtoKind.Tech, "mod", "dynamic", 8101)]);
        var remap = new ProtoIdRemapTable(saved, ProtoIds.GetSnapshot());
        Equal(dynamicTech.Id, remap.MapTech(8101), "saved identity remapped");
        Equal(0, TechPageRuntime.PageForId(remap.MapTech(8101)), "page follows remapped ID");
        moved.ID = 8102;
        TechPageRuntime.Rebuild();
        Equal(1, TechPageRuntime.PageForId(8100), "old slot released");
        Equal(0, TechPageRuntime.PageForId(8102), "new slot follows object");
        moved.SetPage(TechPage.Upgrade);
        Equal(1, TechPageRuntime.PageForId(8102), "latest page wins");
        Reject<ArgumentOutOfRangeException>(() => moved.SetPage((TechPage)2));
    }

    private static void TechVisibility()
    {
        int installed = 0;
        TechPageRuntime.OnFirstPredicate(() => installed++);
        var mod = DspCore.Bind("mod", ModKind.Standard);
        var other = DspCore.Bind("other", ModKind.Standard);
        var data = mod.TestPhase();
        var builder = data.CreateTech("visible").Hidden();
        var node = new UITechNode { techProto = builder.Proto };
        LDB.techs.dataArray = [node.techProto];
        TechPageRuntime.Rebuild();
        Equal(0, installed, "no hook without predicates");
        bool result = false;
        True(TechVisibilityPatch.Prefix(node, ref result), "unregistered uses vanilla");
        builder.VisibleWhen(history => history.currentTech == 7);
        GameMain.history.currentTech = 7;
        False(TechVisibilityPatch.Prefix(node, ref result), "predicate replaces vanilla");
        True(result && node.active, "force hidden node open");
        GameMain.history = new GameHistoryData();
        builder.Hidden(false);
        False(TechVisibilityPatch.Prefix(node, ref result), "predicate can hide ordinary node");
        False(result || node.active, "close even when caller ignores result");
        node.techProto.VisibleWhen(_ => true);
        Equal(1, installed, "install only once");
        TechVisibilityPatch.Prefix(node, ref result);
        long start = GC.GetAllocatedBytesForCurrentThread();
        int sum = 0;
        for (int i = 0; i < 10000; i++)
        {
            sum += TechPageRuntime.PageForId(builder.Id) + TechPageRuntime.PageForProto(builder.Proto);
            TechVisibilityPatch.Prefix(node, ref result);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
        Equal(0L, allocated, "page and predicate steady allocation");
        True(sum == 0 && result && node.active, "latest predicate wins");
        builder.VisibleWhen(_ => throw new InvalidOperationException());
        True(TechVisibilityPatch.Prefix(node, ref result), "failed predicate falls back");
        True(TechVisibilityPatch.Prefix(node, ref result), "failed predicate disabled");
        Equal(1, DspCore.Errors.Reports.Count, "reported once");

        builder.WithoutPrerequisite().PrerequisiteWhen(_ => false);
        True(TechPrerequisitePatch.HasRequirement(false, node), "unmet requirement must not skip the check");
        var vanilla = new UITechNode { techProto = new TechProto { ID = 2701 } };
        vanilla.techProto.PrerequisiteWhen(_ => true);
        False(TechPrerequisitePatch.FilterMetadataPanel(true, vanilla), "replaced vanilla prerequisite hides production panel");
        TechProto? text = vanilla.techProto;
        TechPrerequisitePatch.FilterMetadataText(ref text);
        True(text == null, "use native clear-text branch");
        vanilla.techProto.WithoutPrerequisite();
        False(TechPrerequisitePatch.HasRequirement(true, vanilla), "disable vanilla check");
        vanilla.techProto.PrerequisiteWhen(_ => false);
        True(TechPrerequisitePatch.HasRequirement(true, vanilla), "later predicate re-enables check");
        var untouched = new UITechNode { techProto = new TechProto { ID = 2706 } };
        True(TechPrerequisitePatch.FilterMetadataPanel(true, untouched), "vanilla sibling retains metadata");
        int updates = 0, unlocks = 0;
        using var throwing = mod.OnTechNodeUpdate((_, _) => throw new InvalidOperationException());
        using var layout = other.OnTechNodeUpdate((n, step) => { if (n == vanilla && step == TechNodeUpdate.Layout) updates++; });
        IDisposable? lateUnlock = null;
        using var registerUnlock = mod.OnTechUnlocked((_, _, _) => lateUnlock = mod.OnTechUnlocked((_, _, _) => unlocks += 100));
        using var directUnlock = other.OnTechUnlocked((id, level, direct) => { if (id == 2701 && level == 1 && direct) unlocks++; });
        TechPageRuntime.NotifyUpdate(vanilla, TechNodeUpdate.Layout);
        TechPageRuntime.NotifyUnlock(2701, 1, true);
        Equal(1, updates, "throwing decorator does not block next mod");
        Equal(1, unlocks, "reentrant registration waits for next unlock");
        lateUnlock?.Dispose();
        int hits = 0, localHits = 0, observedLocalHits = 0;
        var lateRefresh = new List<IDisposable>();
        using var local = builder.Proto.OnNodeRefresh(_ =>
        {
            localHits++;
            lateRefresh.Add(other.OnTechNodeRefresh(_ => { hits++; observedLocalHits = localHits; }));
        });
        TechPageRuntime.NotifyNodeRefresh(node);
        Equal(0, hits, "new callbacks start next refresh");
        TechPageRuntime.NotifyNodeRefresh(node);
        Equal(1, hits, "previous registration runs once");
        Equal(2, localHits, "the node callback runs on each refresh");
        Equal(2, observedLocalHits, "the node callback precedes the global callback");
        local.Dispose();
        local.Dispose();
        TechPageRuntime.NotifyNodeRefresh(node);
        Equal(2, localHits, "disposed node callback stays detached");
        Equal(3, hits, "disposing the node callback preserves both global registrations");
        foreach (var subscription in lateRefresh) subscription.Dispose();

        TechPageRuntime.ResetForTests();
        int duplicateHits = 0;
        Action<UITechNode> callback = _ => duplicateHits++;
        var first = mod.OnTechNodeRefresh(callback);
        using var duplicate = other.OnTechNodeRefresh(callback);
        first.Dispose();
        first.Dispose();
        TechPageRuntime.NotifyNodeRefresh(node);
        Equal(1, duplicateHits, "disposing a duplicate only removes its own registration");
        duplicate.Dispose();
        TechPageRuntime.NotifyNodeRefresh(node);
        Equal(1, duplicateHits, "no refresh after disposal");

        IDisposable? self = null;
        self = mod.OnTechNodeUpdate((_, _) => { updates++; self!.Dispose(); });
        using var following = other.OnTechNodeUpdate((_, _) => updates += 10);
        TechPageRuntime.NotifyUpdate(node, TechNodeUpdate.Layout);
        TechPageRuntime.NotifyUpdate(node, TechNodeUpdate.Layout);
        Equal(22, updates, "self-disposal preserves the next listener and affects the next notification");
        var unlock = mod.OnTechUnlocked((_, _, _) => unlocks++);
        unlock.Dispose();
        TechPageRuntime.NotifyUnlock(2701, 1, true);
        Equal(1, unlocks, "no unlock notification after disposal");
    }

    private static void TechRequirements()
    {
        var data = DspCore.Bind("mod", ModKind.Standard).TestPhase();
        var other = DspCore.Bind("other", ModKind.Standard).TestPhase();
        var builder = data.CreateTech("target").HashNeeded(7200);
        True(builder.Proto.Published && builder.Proto.IsLabTech, "builder defaults");
        Equal(7200L, builder.Proto.HashNeeded, "explicit research cost");
        builder.LabTech(false).Published(false).RequirePreTechsMax()
            .PreTech("base").PreTech(1303).PreTechImplicit(1001).PreTechImplicit("other:parent")
            .PreItem("ore").PreItem(1002).Matrix("other:plate", 5).Matrix("missing", 90)
            .Matrix(1001, 3).Matrix("ore", 2);
        var tech = builder.Proto;
        False(tech.IsLabTech || tech.Published, "item unlock and unpublished");
        True(tech.PreTechsMax, "max-level prerequisite");
        var edited = data.CreateTech("edited").PreTech(1303).Matrix("ore", 1).Proto;
        edited.PreTechs = [1001];
        tech.ItemPoints[0] = 7;
        var parent = other.CreateTech("parent");
        var first = data.CreateTech("base");
        var ore = data.CreateItem("ore");
        var plate = other.CreateItem("plate");
        var attached = other.CreateRecipe("attached").UnlockByTech("mod:target");
        builder.UnlockRecipe("later");
        var later = data.CreateRecipe("later");
        ProtoBuilderResolutionRuntime.ResolvePendingReferences();
        SequenceEqual(new[] { later.Id, attached.Id }, tech.UnlockRecipes, "forward reference keeps cross-mod unlock");
        SequenceEqual(new[] { 1001 }, edited.PreTechs, "late cost resolution respects prerequisite edits");
        SequenceEqual(new[] { ore.Id }, edited.Items, "late cost resolved");
        SequenceEqual(new[] { first.Id, 1303 }, tech.PreTechs, "explicit prerequisites");
        SequenceEqual(new[] { 1001, parent.Id }, tech.PreTechsImplicit, "implicit prerequisites");
        SequenceEqual(new[] { ore.Id, 1002 }, tech.PreItem, "visibility items");
        SequenceEqual(new[] { plate.Id, 1001, ore.Id }, tech.Items, "cost order");
        SequenceEqual(new[] { 5, 7, 2 }, tech.ItemPoints, "drop missing cost and retain later point edits");
        builder.LabTech().Published().RequirePreTechsMax(false);
        True(tech.IsLabTech && tech.Published && !tech.PreTechsMax, "flags reversible");
    }

    private static void TechDependencies()
    {
        var parent = new TechProto { ID = 1303, Items = [6001], ItemPoints = [1], IconPath = "custom" };
        var other = new TechProto { ID = 2500 };
        var child = new TechProto { ID = 2501, PreTechs = [1303], preTechArray = [parent] };
        var descendant = new TechProto { ID = 2502, PreTechsImplicit = [2501] };
        parent.postTechArray = [child];
        LDB.techs.dataArray = [parent, other, child, descendant];
        var icon = UnityEngine.Sprite.Create(new(1, 1, UnityEngine.TextureFormat.ARGB32, true), default, default, 100);
        AccessTools.Field(typeof(TechProto), "_iconSprite")!.SetValue(parent, icon);
        var mod = DspCore.Bind("mod", ModKind.Standard);
        var added = mod.TestPhase().CreateTech("new").PreTech(1303).Proto;
        mod.ModifyProtos(d => d.GetTech(2501)!.PreTechs = [2500, 11000]);
        DspCore.Bind("mod.balance", ModKind.Standard).FinalizeProtos(d => d.GetTech(2501)!.SetPreTechsImplicit(1303));
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        SequenceEqual(new[] { added }, parent.postTechArray, "replace stale dependency with declared child");
        SequenceEqual(new[] { other }, child.preTechArray, "skip missing parent");
        SequenceEqual(new[] { child }, other.postTechArray, "other mod parent refreshed");
        SequenceEqual(new[] { 1 }, descendant.unlockNeedItemArray, "implicit costs reach descendants");
        var unchanged = other.postTechArray;
        Reject<InvalidOperationException>(() => mod.TestPhase().CreateTech("late"));
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        SequenceEqual(new[] { added }, parent.postTechArray, "vanilla parent gains registered child");
        SequenceEqual(new[] { parent }, added.preTechArray, "child gains vanilla parent");
        True(ReferenceEquals(unchanged, other.postTechArray), "unchanged connection arrays preserved");
        True(parent.Preload2Calls > 0, "vanilla dependencies refreshed");
        True(ReferenceEquals(icon, parent.IconSprite) && parent.IconPath == "custom", "custom icon preserved");
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        SequenceEqual(new[] { child }, other.postTechArray, "rebuild never duplicates peer's explicit branch");
        SequenceEqual(new[] { added }, parent.postTechArray, "implicit costs never create a second visible arrow");
        SequenceEqual(new[] { 1 }, descendant.unlockNeedItemArray, "rebuild does not accumulate inherited cost");
        SequenceEqual(new[] { 2500, 11000 }, child.PreTechs, "unresolved declared dependency survives cache refresh");
        False(DspCore.Errors.Reports.Any(), "dependency refresh succeeded");
    }

    private static void TechBranches()
    {
        foreach (var (limit, branch, expected) in new[] { (2000, OpCodes.Blt_S, OpCodes.Brfalse),
            (1999, OpCodes.Bgt_S, OpCodes.Brtrue), (2000, OpCodes.Ble_S, OpCodes.Brfalse) })
        {
            var target = new object();
            var code = TechPagePatches.Rewrite([new(OpCodes.Ldc_I4, limit), new(branch, target)], 1, branch == OpCodes.Ble_S);
            Equal(OpCodes.Call, code[0].opcode, "replace threshold with page");
            Equal(expected, code[1].opcode, "correct page branch");
            True(ReferenceEquals(target, code[1].operand), "original branch target");
        }
        Reject<InvalidOperationException>(() => TechPagePatches.Rewrite([new(OpCodes.Ldc_I4, 2000), new(OpCodes.Add)], 1));
    }
}
