using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void MegaPresetTests()
    {
        var game = Stars(4);
        var a = new ModContext("preset.a", ModKind.Standard, "", typeof(Program).Assembly, null);
        var b = new ModContext("preset.b", ModKind.Standard, "", typeof(Program).Assembly, null);
        int builds = 0, draws = 0, opens = 0, other = 0, assignedNodes = -1;
        bool nested = true;
        MegaStructureRuntime.Set(1, "preset.a:ring", true, true);
        MegaStructureRuntime.Set(2, "preset.b:late", true, true);
        b.RegisterMegaStructure(new MegaStructureDescriptor("ring", "B")
        {
            BuildPreset = _ => other++, OnDraw = _ => draws++, OpenEditor = _ => opens++
        });
        a.RegisterMegaStructure(new MegaStructureDescriptor("ring", "A")
        {
            BuildPreset = sphere =>
            {
                builds++;
                b.RegisterMegaStructure(new MegaStructureDescriptor("late", "Late") { BuildPreset = _ => other++ });
                nested = MegaStructures.Assign(sphere.starData.index, "preset.b:ring", true).Allowed;
                sphere.totalNodeCount = 3;
            },
            OnAssigned = sphere => assignedNodes = sphere.totalNodeCount,
            OnDraw = _ => draws++, OpenEditor = _ => opens++,
            FormatPowerValues = sphere => new MegaStructurePowerValues(Value1: sphere.totalNodeCount.ToString()),
            FormatPowerLabels = _ => new MegaStructurePowerLabels(Label2: "Swarm") { Label1 = "Nodes" },
            RocketItemIds = [8101], SailItemIds = [8201]
        });
        Equal(0, builds, "late registration restores a key without constructing");
        Equal("preset.a:ring", MegaStructures.GetAssigned(1).Key, "late type restored");
        True(MegaStructures.Assign(0, "preset.a:ring").Allowed, "fresh assignment builds");
        False(nested, "preset cannot reassign its own star");
        Equal("preset.b:late", MegaStructures.GetAssigned(2).Key, "other mod restores during construction");
        Equal(3, assignedNodes, "assignment observes completed plan");
        True(MegaStructures.Assign(0, "preset.a:ring").Allowed, "duplicate selection");
        False(MegaStructures.Assign(0, "preset.b:ring", true).Allowed, "force cannot overwrite a plan");
        Equal(0, other, "no foreign build");
        var sphere = game.dysonSpheres[0];
        MegaStructureRuntime.Draw(sphere);
        MegaStructureRuntime.Draw(game.CreateDysonSphere(3));
        MegaStructureRuntime.OpenEditor(sphere);
        Equal(1, draws, "vanilla unaffected");
        Equal(1, opens, "only explicit open");
        Equal(8101, MegaStructures.ResolveSiloAmmo(sphere, 101, 75, 1503), "preset rocket route");
        Equal(8201, MegaStructures.ResolveEjectorAmmo(sphere, 101, 75, 1501), "preset sail route");
        var type = MegaStructures.GetAssigned(0);
        True(type.FormatPowerValues!(sphere) is { Value1: "3", Value2: null }, "custom value and vanilla fallback");
        True(type.FormatPowerLabels!(sphere) is { Label1: "Nodes", Label2: "Swarm" }, "old and new labels coexist");
        var save = new MegaStructureSync();
        var bytes = Multiplayer.Write(save.Export);
        save.IntoOtherSave();
        Multiplayer.Read(bytes, save.Import);
        Equal("preset.a:ring", MegaStructures.GetAssignedKey(0), "save restored");
        var transport = new S43SyncTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            Stars(4);
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 8, new ushort[] { 8 }));
            False(MegaStructures.Assign(0, "preset.b:ring", true).Allowed, "client cannot force construction");
            MegaStructureSync.Receive(Multiplayer.Write(w => { w.Write((byte)0); w.Write(0); w.Write("preset.b:ring"); }), true);
            Multiplayer.Read(bytes, MegaStructureSync.Join);
            Equal("preset.b:ring", MegaStructures.GetAssignedKey(0), "early live state wins after snapshot");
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
        a.RegisterMegaStructure(new MegaStructureDescriptor("broken", "Broken")
        {
            BuildPreset = s => { s.totalNodeCount = 1; throw new InvalidOperationException(); }
        });
        False(MegaStructures.Assign(0, "preset.a:broken").Allowed, "partial build rejected");
        Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(0), "failed assignment kept old key");
        True(MegaStructures.Assign(1, "preset.b:ring").Allowed, "another star can build after failure");
        Equal(1, other, "second owner builds independently");
        a.RegisterMegaStructure(new MegaStructureDescriptor("exit", "Exit") { BuildPreset = _ => Stars(2) });
        False(MegaStructures.Assign(1, "preset.a:exit").Allowed, "world switch cancels assignment");
        Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(1), "new world unchanged");
        MegaStructureSync.Teardown();
        GameMain.data = null;
    }
}
