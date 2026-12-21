using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void GroupedBuildBarTests()
    {
        foreach (var reverse in new[] { false, true })
        {
            CheckGroups(5, 2, reverse);
            CheckGroups(8, 8, reverse);
            CheckGroups(12, 8, reverse);
        }

        ResetBuildBarTestState(sandbox: false);
        var mod = BuildBarOwner("grouped.alpha");
        var other = BuildBarOwner("grouped.beta");
        True(mod.RegisterInventoryDisplay(_ => 2, _ => true), "inventory owner registered");
        try
        {
            False(other.RegisterInventoryDisplay(_ => 3, _ => false), "other mod cannot replace provider");
            False(other.UnregisterInventoryDisplay(), "other mod cannot remove provider");
            Equal(2, InventoryDisplay.Count(1001) ?? 0, "original provider still active");
        }
        finally
        {
            mod.UnregisterInventoryDisplay();
        }
        var first = LDB.items.Select(1001)!;
        var second = LDB.items.Select(1002)!;
        var vanilla = LDB.items.Select(2001)!;
        UIBuildMenu.protos[3, 1] = vanilla;
        True(mod.BindBuildBar(new BuildBarSlot(3, 1, 3), 1131).Applied, "fixed slot");
        True(new BuildBarSlot(3, 1, 4).SetPlayerOverride(0), "explicit empty");
        True(new BuildBarSlot(3, 1, 5).SetPlayerOverride(1132), "player slot");
        var deferred = new ItemProto();
        True(deferred.BindBuildBarWhenReady(new BuildBarSlot(3, 1, 6)), "unresolved fixed slot");
        False(mod.RegisterBuildBarItem(0, first), "zero category");
        False(mod.RegisterBuildBarItem(10, first), "no custom categories");
        False(mod.RegisterBuildBarItem(1, null!), "null proto");
        True(mod.RegisterBuildBarItem(3, vanilla), "already present in vanilla");
        True(mod.RegisterBuildBarItem(3, LDB.items.Select(1131)!), "already explicitly bound");
        True(other.RegisterBuildBarItem(3, second), "cross-owner duplicate before alpha");
        True(mod.RegisterBuildBarItem(3, second), "locked item");
        True(mod.RegisterBuildBarItem(3, first), "first item");
        True(mod.RegisterBuildBarItem(9, first), "separate category");
        True(mod.RegisterBuildBarItem(3, new ItemProto { ID = int.MaxValue }), "invalid final ID checked at layout");
        BuildBarRuntime.Apply();
        True(UIBuildMenu.protos[3, 7] == null, "early projection waits for load completion");
        BuildBarRuntime.CompleteLoading();
        True(ReferenceEquals(vanilla, UIBuildMenu.protos[3, 1]), "vanilla preserved");
        True(UIBuildMenu.protos[3, 2] == null, "one-slot gap cannot split a pair");
        Equal(1131, UIBuildMenu.protos[3, 3].ID, "fixed preserved");
        True(UIBuildMenu.protos[3, 4] == null, "player clear preserved");
        Equal(1132, UIBuildMenu.protos[3, 5].ID, "player override preserved");
        Equal(first.ID, UIBuildMenu.protos[3, 7].ID, "pair after reserved slot");
        Equal(second.ID, UIBuildMenu.protos[3, 8].ID, "locked item holds position");
        Equal(first.ID, UIBuildMenu.protos[9, 4].ID, "both migration slots reserved");
        Equal(307, first.BuildIndex, "the lowest first-row slot is the stable native index across categories");
        Equal(4, BuildBar.GetAll().Count, "no duplicate fixed or vanilla items");
        GameMain.history!.unlockedItems.Add(second.ID);
        deferred.ID = 1132;
        new BuildBarSlot(3, 1, 7).SetPlayerOverride(0);
        BuildBarRuntime.CompleteLoading();
        BuildBarRuntime.Apply();
        Equal(1132, UIBuildMenu.protos[3, 6].ID, "late explicit binding resolves");
        True(UIBuildMenu.protos[3, 7] == null, "runtime clear masks grouped default");
        Equal(second.ID, UIBuildMenu.protos[3, 8].ID, "unlock does not reflow");
        BuildBarRuntime.UseDefault(new BuildBarSlot(3, 1, 7));
        Equal(first.ID, UIBuildMenu.protos[3, 7].ID, "restored grouped default");
        Equal(307, first.BuildIndex, "restoring the default also restores its native index");
        ResetBuildBarTestState(sandbox: false);
    }

    private static ModContext BuildBarOwner(string guid) =>
        new(guid, ModKind.Standard, AppContext.BaseDirectory, typeof(Program).Assembly, null);

    private static void CheckGroups(int a, int b, bool reverse)
    {
        ResetBuildBarTestState(sandbox: false);
        var alpha = BuildBarOwner("grouped.alpha");
        var beta = BuildBarOwner("grouped.beta");
        var items = Enumerable.Range(0, a + b).Select(i => new ItemProto()).ToArray();
        foreach (var i in Enumerable.Range(0, items.Length))
        {
            var index = reverse ? items.Length - 1 - i : i;
            var owner = index < a ? alpha : beta;
            True(owner.RegisterBuildBarItem(3, items[index]), "accept before ID allocation");
            True(owner.RegisterBuildBarItem(3, items[index]), "idempotent declaration");
            items[index].ID = 4000 + index;
        }
        LDB.items.dataArray = items;
        UIBuildMenu.staticLoaded = false;
        BuildBarRuntime.CompleteLoading();
        False(alpha.RegisterBuildBarItem(3, new ItemProto { ID = 5000 }), "late declaration refused");
        Equal(0, BuildBar.GetAll().Count, "wait for static table");
        UIBuildMenu.staticLoaded = true;
        BuildBarRuntime.Apply();
        var slots = BuildBar.GetAll();
        Equal(a + b, slots.Count, "one binding per item");
        Equal(a == 5 ? 1 : 2, DspCore.BuildBar.GetMaxRow(), "compact rows");
        for (var i = 0; i < a; i++)
        {
            var slot = i < 10 ? new BuildBarSlot(3, 1, i + 1) : new BuildBarSlot(3, 2, i - 1);
            Equal(4000 + i, slots[slot], "alpha full group or remainder");
        }
        for (var i = 0; i < b; i++)
            Equal(4000 + a + i, slots[new BuildBarSlot(3, a == 5 ? 1 : 2, (a == 5 ? 6 : 1) + i)], "beta contiguous group");
        var version = DspCore.BuildBar.Version;
        BuildBarRuntime.CompleteLoading();
        BuildBarRuntime.Apply();
        Equal(version, DspCore.BuildBar.Version, "repeated callbacks leave layout intact");
    }
}
