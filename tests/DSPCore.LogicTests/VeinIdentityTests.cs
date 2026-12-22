using System.IO;
using System.Linq;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void VeinIdentityTests()
    {
        static int Ore(string owner, int product) => DspCore.Bind(owner, ModKind.Standard)
            .CreateVein("ore", product, VeinCategory.Rare, default).Name(owner).Register();
        int a = Ore("a", 1101), b = Ore("b", 1102);
        VeinRuntime.Apply();
        Directory.CreateDirectory(BepInEx.Paths.ConfigPath);
        string path = Path.Combine(BepInEx.Paths.ConfigPath, "vein.dsv");
        ProtoIdSnapshot saved;
        try
        {
            using (var writer = new BinaryWriter(File.Create(path))) ProtoIdSaveRuntime.WriteFooter(writer);
            DspCore.ResetForTests();
            Equal(b, Ore("b", 1102), "reverse order must not give B the saved A slot");
            Equal(a, Ore("a", 1101), "reverse order preserves A");
            Ore("extra", 1103);
            VeinRuntime.Apply();
            Equal(1101, LDB.veins.Select(a)!.MiningItem, "saved A still mines A's product");
            Equal(1102, LDB.veins.Select(b)!.MiningItem, "saved B still mines B's product");
            saved = ProtoIdSaveRuntime.ReadFooter(path)!;
        }
        finally { File.Delete(path); }
        Equal(2, saved.Entries.Count, "both projected veins participate in the save snapshot");
        void ValidateCompatibleProfile()
        {
            try
            {
                ProtoIdSaveRuntime.Validate(saved);
                var pending = ProtoIdSaveRuntime.Pending!;
                True(pending.TryMap(ProtoKind.Vein, a, out int first) && first == a, "load keeps A in its saved slot");
                True(pending.TryMap(ProtoKind.Vein, b, out int second) && second == b, "load keeps B in its saved slot");
            }
            finally
            {
                ProtoIdSaveRuntime.Pending = null;
                ProtoIdLoadContext.Clear();
            }
        }
        ValidateCompatibleProfile();
        Equal("a", saved.Entries.Single(e => e.RuntimeId == a).OwnerModGuid, "save retains A despite equal local keys");
        Equal("b", saved.Entries.Single(e => e.RuntimeId == b).OwnerModGuid, "save retains B");
        var swapped = new ProtoIdSnapshot(saved.Entries.Select(e => e with { RuntimeId = e.RuntimeId == a ? b : a }));
        try
        {
            ProtoIdSaveRuntime.Validate(swapped);
            throw new System.InvalidOperationException("swapped vein IDs must block load");
        }
        catch (InvalidDataException ex)
        {
            Contains(ex.Message, "a:ore", "first affected identity");
            Contains(ex.Message, "b:ore", "second affected identity");
        }
        True(ProtoIdSaveRuntime.Pending == null, "no pending load after unsafe swap");
        True(ProtoIdLoadContext.Current == null, "unsafe swap cannot install import state");
        ValidateCompatibleProfile();

        var theme = new ThemeProto { ID = 1, RareVeins = [a, b, a], RareSettings = [1, 2, 3, 4, 5, 6, 7, 8, 9] };
        LDB.themes.dataArray = [theme];
        DspCore.Bind("a", ModKind.Standard).ModifyPlanetTheme(1, t => t.SetRareVein(a, 10, 11, 12, 13));
        PlanetThemeRuntime.Apply();
        PlanetThemeRuntime.Apply();
        SequenceEqual(new[] { a, b }, theme.RareVeins, "one rare entry per vein");
        SequenceEqual(new float[] { 10, 11, 12, 13, 5, 6, 7, 8 }, theme.RareSettings, "keep updated tuple and neighbor");
        theme.RareVeins = [b, a, b];
        theme.RemoveRareVein(b);
        SequenceEqual(new[] { a }, theme.RareVeins, "remove all occurrences");
        SequenceEqual(new float[] { 5, 6, 7, 8 }, theme.RareSettings, "remove matching tuples only");
        theme.RareVeins = [b, b, a];
        theme.RareSettings = [1, 2, 3, 4, 9, 9, 9, 9];
        PlanetThemeRuntime.Apply();
        SequenceEqual(new[] { b, a }, theme.RareVeins, "final projection filters raw duplicates");
        SequenceEqual(new float[] { 1, 2, 3, 4, 10, 11, 12, 13 }, theme.RareSettings, "first raw tuple wins");
        DspCore.ResetForTests();
        Ore("b", 1102);
        VeinRuntime.Apply();
        Reject<InvalidDataException>(() => ProtoIdSaveRuntime.Validate(saved));

        DspCore.ResetForTests();
        var copper = new VeinProto { ID = (int)EVeinType.Copper, name = "Copper deposit" };
        LDB.veins.dataArray = [copper];
        var tint = DspCore.Bind("mod.tint", ModKind.Standard);
        tint.SetVeinColor(EVeinType.Copper, default);
        tint.SetVeinColor(EVeinType.Copper, default);
        True(ConflictAlertRuntime.CheckEntry(), "same owner may repeat a tint");
        DspCore.ProtoRegistration.Data("mod.product", _ => copper.MiningItem++);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        UIDialogGroup.Instance = new();
        Resources.MessageBox = new GameObject { Component = new UIMessageBox() };
        UIMessageBox.Messages.Clear();
        try
        {
            ConflictAlertRuntime.ResetForTests();
            ConflictAlertRuntime.Postfix();
            False(ConflictAlertRuntime.CheckEntry(), "mixed vein writers block entry");
            Equal(2, UIMessageBox.Messages.Count, "menu and entry both warn");
            foreach (string text in UIMessageBox.Messages)
            {
                Contains(text, "Copper deposit", "translated vein name");
                Contains(text, "mod.tint", "tint owner");
                Contains(text, "mod.product", "audited owner");
            }
        }
        finally
        {
            UIMessageBox.Messages.Clear();
            Resources.MessageBox = null;
            UIDialogGroup.Instance = null;
            ConflictAlertRuntime.ResetForTests();
        }
    }
}
