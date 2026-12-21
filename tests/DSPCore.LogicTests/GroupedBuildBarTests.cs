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
            var offline = true;
            var warnings = DspCore.Logger!.WarningCount;
            True(mod.RegisterInventoryDisplay(id => offline ? throw new InvalidOperationException() : id == 1001 ? 4 : 0), "refresh provider");
            for (int frame = 0; frame < 2; frame++)
            {
                True(InventoryDisplay.Count(1001) == null, "unavailable count falls back to backpack");
                False(InventoryDisplay.HasItem(1001), "failed query cannot enable selection");
            }
            Equal(warnings + 2, DspCore.Logger.WarningCount, "one warning per failing callback");
            offline = false;
            True(InventoryDisplay.HasItem(1001) && !InventoryDisplay.HasItem(1002), "picker recovers using item-specific counts");
            Equal(4, InventoryDisplay.Count(1001) ?? 0, "menu recovers without registration");
            True(mod.UnregisterInventoryDisplay(), "release provider");
            True(other.RegisterInventoryDisplay(_ => 3, _ => false), "next owner takes over");
            False(mod.UnregisterInventoryDisplay(), "stale cleanup cannot remove successor");
            Equal(3, InventoryDisplay.Count(1001) ?? 0, "new count survives cleanup");
            False(InventoryDisplay.HasItem(1001), "explicit ownership predicate takes priority");
        }
        finally
        {
            mod.UnregisterInventoryDisplay();
            other.UnregisterInventoryDisplay();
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
        True(other.RegisterBuildBarItem(3, new ItemProto { ID = 11999 }), "missing LDB entry checked at layout");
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
        int[][] rows = (a, b) switch
        {
            (5, 2) => [[4000, 4001, 4002, 4003, 4004, 4005, 4006]],
            (8, 8) => [[4000, 4001, 4002, 4003, 4004, 4005, 4006, 4007],
                       [4008, 4009, 4010, 4011, 4012, 4013, 4014, 4015]],
            (12, 8) => [[4000, 4001, 4002, 4003, 4004, 4005, 4006, 4007, 4008, 4009],
                        [4012, 4013, 4014, 4015, 4016, 4017, 4018, 4019, 4010, 4011]],
            _ => throw new ArgumentOutOfRangeException()
        };
        Equal(rows.Length, DspCore.BuildBar.GetMaxRow(), "compact rows");
        for (int row = 0; row < rows.Length; row++)
        for (int column = 0; column < rows[row].Length; column++)
        {
            int id = rows[row][column];
            Equal(id, slots[new BuildBarSlot(3, row + 1, column + 1)], "owner group layout");
            if (row == 0) True(ReferenceEquals(items[id - 4000], UIBuildMenu.protos[3, column + 1]), "vanilla menu uses the allocated proto");
        }
        var version = DspCore.BuildBar.Version;
        BuildBarRuntime.CompleteLoading();
        BuildBarRuntime.Apply();
        Equal(version, DspCore.BuildBar.Version, "repeated callbacks leave layout intact");
    }
}
