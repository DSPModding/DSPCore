using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void WorldProjectionBoundaries()
    {
        BirthResourcePointRoundTrip();
        var mod = DspCore.Bind("test.world", ModKind.Standard);
        var peer = DspCore.Bind("test.world.peer", ModKind.Standard);
        var lab = new LabComponent { matrixServed = [3600, 0, 0, 0, 0, 0, 7200, 10800], matrixIncServed = [7200, 0, 0, 0, 0, 0, 0, 21600] };
        mod.RegisterMatrix(7211, default);
        MatrixRuntime.UpdateNeedsResearch(ref lab);
        Equal(7211, lab.needs![6], "missing needs rebuilt after import");
        peer.RegisterMatrix(8222, default);
        MatrixRuntime.UpdateNeedsResearch(ref lab);
        Equal((8222, 10800, 21600), (lab.needs![7], lab.matrixServed![7], lab.matrixIncServed![7]), "later registration retains saved stock and spray");
        Matrices.ResetForTests();

        var table = (VeinProto[,])typeof(UISandboxMenu).GetField("veinProtos", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        var original = (VeinProto[,])table.Clone();
        try
        {
            LDB.veins.dataArray = Enumerable.Range(1, 14).Select(id => new VeinProto { ID = id, Name = "vein" + id }).ToArray();
            for (int i = 1; i <= 14; i++) table[i <= 6 ? 1 : 2, i <= 6 ? i : i - 6] = LDB.veins.Select(i)!;
            var draft = mod.CreateVein("first", 1101, VeinCategory.Normal, default);
            draft.Register();
            for (int i = 1; i < 49; i++) peer.CreateVein("ore" + i, 1102, VeinCategory.Rare, default).ShowInSandbox(i != 3).Register();
            var theme = new ThemeProto { ID = 1 };
            LDB.themes.dataArray = [theme];
            mod.DataFinalFixes(_ => mod.ModifyPlanetTheme(1, t => t.SetRareVein(8, 0.1f, 0.4f, 0.2f, 0.8f)));
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.PostLoad);
            SequenceEqual(new[] { 0.1f, 0.4f, 0.2f, 0.8f }, theme.RareSettings, "theme callback runs during final projection");
            Reject<InvalidOperationException>(() => draft.Register());
            Reject<InvalidOperationException>(() => mod.SetVeinColor(EVeinType.Fractal, default));
            Reject<InvalidOperationException>(() => mod.ModifyAllPlanetThemes(_ => { }));
            Reject<InvalidOperationException>(() => theme.RemoveRareVein(8));
            Equal(8, theme.RareVeins.Single(), "retained theme stays sealed");

            VeinRuntime.PopulateSandboxVeins();
            var seen = new System.Collections.Generic.List<int>();
            do
            {
                for (int i = 1; i <= 8; i++) if (table[1, i] is { } vein) seen.Add(vein.ID);
                True(seen.Count <= 54, "sandbox pages terminate");
                Equal(14, table[2, 8].ID, "second category remains intact");
            } while (VeinRuntime.NextSandboxPage());
            SequenceEqual(Enumerable.Range(1, 6).Concat(Enumerable.Range(15, 49).Where(id => id != 18)), seen, "every visible brush is reachable once");
            Equal(1, table[1, 1].ID, "closing restores iron");
        }
        finally
        {
            VeinRuntime.RestoreSandboxPage();
            Array.Copy(original, table, original.Length);
        }
    }

    private static void BirthResourcePointRoundTrip()
    {
        var slots = BirthResourcePointFields.PlanetSlots;
        var saved = (BirthResourcePointFields.Slot?[])slots.Clone();
        var previous = GameMain.data;
        var source = new PlanetData { id = 101 };
        var target = new PlanetData { id = 102 };
        var first = new NewGameBirthProbeFull { birthResourcePoint4 = new Vector3(1, 2, 3) };
        var second = new NewGameBirthProbeFull { birthResourcePoint1 = new Vector3(4, 5, 6) };
        var fields = BirthResourcePointFields.Resolve(typeof(NewGameBirthProbeFull));
        try
        {
            for (int i = 0; i < slots.Length; i++)
            {
                var field = fields[i]!;
                slots[i] = new BirthResourcePointFields.Slot(typeof(PlanetData),
                    p => field.Read(ReferenceEquals(p, source) ? first : second),
                    (p, value) => field.Write(ReferenceEquals(p, source) ? first : second, value));
            }
            GameMain.data = new GameData { galaxy = new GalaxyData { stars = [new StarData { planets = [source, target] }] } };
            BirthResourcePointFields.CopyInjected(slots, source, target);
            Equal(first.birthResourcePoint4, target.GetBirthResourcePoint(4), "scanned copy carries the highest slot");
            source.SetBirthResourcePoint(2, new Vector3(7, 8, 9));
            var handler = new BirthResourcePointSave();
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            handler.Export(writer);
            handler.IntoOtherSave();
            False(handler.HasData, "absent block clears injected coordinates only");
            stream.Position = 0;
            using var reader = new BinaryReader(stream);
            handler.Import(reader);
            Equal(new Vector3(7, 8, 9), source.GetBirthResourcePoint(2), "source coordinates restored by planet ID");
            Equal(default(Vector3), target.GetBirthResourcePoint(2), "unassigned neighbor remains empty");
            Equal(new Vector3(1, 2, 3), target.GetBirthResourcePoint(4), "copied coordinate persists");
            Equal(new Vector3(4, 5, 6), target.GetBirthResourcePoint(1), "vanilla coordinate unaffected");
            stream.SetLength(stream.Length - 1);
            stream.Position = 0;
            Reject<InvalidDataException>(() => handler.Import(reader));
            Equal(new Vector3(1, 2, 3), target.GetBirthResourcePoint(4), "truncation cannot partially replace coordinates");
        }
        finally
        {
            Array.Copy(saved, slots, slots.Length);
            GameMain.data = previous;
        }
    }
}
