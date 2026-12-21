using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void MegaPresetTests()
    {
        var game = Stars(4);
        var a = DspCore.Bind("preset.a", ModKind.Standard);
        var b = DspCore.Bind("preset.b", ModKind.Standard);
        int builds = 0, draws = 0, opens = 0, other = 0, assignedNodes = -1;
        bool nested = true;
        MegaStructureRuntime.Set(1, "preset.a:ring", true, true);
        MegaStructureRuntime.Set(2, "preset.b:late", true, true);
        var ringB = b.CreateMegaStructure("ring", "B")
            .BuildPreset(_ => other++).OnDraw(_ => draws++).OpenEditor(_ => opens++).Register();
        var ringA = a.CreateMegaStructure("ring", "A")
            .BuildPreset(sphere =>
            {
                builds++;
                b.CreateMegaStructure("late", "Late").BuildPreset(_ => other++).Register();
                nested = b.AssignMegaStructure(sphere.starData.index, ringB.Key, true).Allowed;
                sphere.totalNodeCount = 3;
            })
            .OnAssigned(sphere => assignedNodes = sphere.totalNodeCount)
            .OnDraw(_ => draws++).OpenEditor(_ => opens++)
            .FormatPowerValues(sphere => new MegaStructurePowerValues { Value1 = sphere.totalNodeCount.ToString() })
            .FormatPowerLabels(_ => new MegaStructurePowerLabels
            {
                Label1 = "Nodes", Label2 = "Swarm", Label3 = "Shell", Label4 = "Output",
                CircleLabel = "Total", ShowLegend4 = false
            })
            .Rockets(8101).Sails(8201).Register();
        Equal("preset.b:ring", ringB.Key, "second preset owner qualifies the shared local key");
        Equal(0, builds, "late registration restores a key without constructing");
        Equal("preset.a:ring", MegaStructures.GetAssigned(1).Key, "late type restored");
        True(a.AssignMegaStructure(0, ringA.Key).Allowed, "fresh assignment builds");
        False(nested, "preset cannot reassign its own star");
        Equal("preset.b:late", MegaStructures.GetAssigned(2).Key, "other mod restores during construction");
        Equal(3, assignedNodes, "assignment observes completed plan");
        True(a.AssignMegaStructure(0, ringA.Key).Allowed, "duplicate selection");
        False(b.AssignMegaStructure(0, ringB.Key, true).Allowed, "force cannot overwrite a plan");
        Equal(0, other, "no foreign build");
        var sphere = game.dysonSpheres[0];
        MegaStructureRuntime.Draw(sphere);
        MegaStructureRuntime.Draw(game.CreateDysonSphere(3));
        MegaStructureRuntime.OpenEditor(sphere);
        Equal(1, draws, "vanilla unaffected");
        Equal(1, opens, "only explicit open");
        Equal(8101, sphere.ResolveSiloAmmo(101, 75, 1503), "preset rocket route");
        Equal(8201, sphere.ResolveEjectorAmmo(101, 75, 1501), "preset sail route");
        var type = MegaStructures.GetAssigned(0);
        True(type.FormatPowerValues!(sphere) is { Value1: "3", Value2: null }, "custom value and vanilla fallback");
        True(type.FormatPowerLabels!(sphere) is { Label1: "Nodes", Label2: "Swarm", Label3: "Shell", Label4: "Output", CircleLabel: "Total", ShowLegend4: false }, "power labels follow display order");
        var save = new MegaStructureSync();
        var bytes = Multiplayer.Write(save.Export);
        save.IntoOtherSave();
        Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(0), "other save cannot inherit a built preset");
        Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(2), "late owner cleared with the world");
        Multiplayer.Read(bytes, save.Import);
        Equal("preset.a:ring", MegaStructures.GetAssignedKey(0), "save restored");
        var transport = new S43SyncTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            Stars(4);
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 8, new ushort[] { 8 }));
            False(b.AssignMegaStructure(0, ringB.Key, true).Allowed, "client cannot force construction");
            MegaStructureSync.Receive(Multiplayer.Write(w => { w.Write((byte)0); w.Write(0); w.Write("preset.b:ring"); }), true);
            Multiplayer.Read(bytes, MegaStructureSync.Join);
            Equal("preset.b:ring", MegaStructures.GetAssignedKey(0), "early live state wins after snapshot");
            Equal("preset.a:ring", MegaStructures.GetAssignedKey(1), "live update does not suppress snapshot restoration on other stars");
            Equal("preset.b:late", MegaStructures.GetAssignedKey(2), "late owner survives save and join");
            Equal(0, other, "client does not build on live update");
            Equal(1, builds, "duplicate, import and join never rebuild");
            MegaStructureRuntime.Draw(sphere);
            MegaStructureRuntime.OpenEditor(sphere);
            Equal(1, draws, "old world draw ignored");
            Equal(1, opens, "old world click ignored");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            MegaStructureSync.Teardown();
        }
        Stars(2);
        var broken = a.CreateMegaStructure("broken", "Broken")
            .BuildPreset(s => { s.totalNodeCount = 1; throw new InvalidOperationException(); }).Register();
        Equal("preset.a:broken", broken.Key, "failed preset uses the registered key");
        False(a.AssignMegaStructure(0, broken.Key).Allowed, "partial build rejected");
        Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(0), "failed assignment kept old key");
        True(b.AssignMegaStructure(1, ringB.Key).Allowed, "another star can build after failure");
        Equal(1, other, "second owner builds independently");
        var exit = a.CreateMegaStructure("exit", "Exit").BuildPreset(_ => Stars(2)).Register();
        Equal("preset.a:exit", exit.Key, "world switch preset uses the registered key");
        True(b.AssignMegaStructure(1, MegaStructures.VanillaDysonSphereKey).Allowed, "release the empty plan before testing world replacement");
        var beforeExit = GameMain.data;
        False(a.AssignMegaStructure(1, exit.Key).Allowed, "world switch cancels assignment");
        False(ReferenceEquals(beforeExit, GameMain.data), "assignment reached the preset that replaced the world");
        Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(1), "new world unchanged");
        MegaStructureSync.Teardown();
        GameMain.data = null;
    }
}
