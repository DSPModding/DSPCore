using System;
using System.Linq;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void VeinRegistrationTests()
    {
        var slots = new VeinRegistry();
        int ore = slots.Register(new VeinDescriptor(" ore ", " A ", "Ore", "", 1101));
        var theme = new ThemeProto().SetVeinDistribution(ore, 2, 1, 1).SetRareVein(ore, 1, 0, 0, 1);
        NamedSaveExpect<ArgumentException>(() => slots.Register(new VeinDescriptor("A:ore", "B", "Fake", "", 1102)), "cannot impersonate another owner");
        NamedSaveExpect<ArgumentException>(() => slots.Register(new VeinDescriptor("B: ", "B", "Empty", "", 1102)), "empty qualified key");
        NamedSaveExpect<InvalidOperationException>(() => slots.Register(new VeinDescriptor("salt", "B", "Salt", "", 1102) { FixedVeinId = ore }), "fixed claim cannot move published slot");
        True(slots.TryGetVeinId(" A ", " ore ", out int resolved) && resolved == ore && theme.VeinSpot[ore - 1] == 2 && theme.RareVeins[0] == ore, "theme keeps dynamic ID");
        Equal(ore, slots.Register(new VeinDescriptor("A : ore", "A", "Updated", "", 1101)), "qualified fragments normalized");
        slots.Register(new VeinDescriptor("ore", "B", "Other", "", 1103));
        False(slots.TryGetVeinId("", "ore", out int ambiguous), "ambiguous short lookup");
        Equal(0, ambiguous, "no arbitrary winner");
        True(slots.TryGetVeinId("", "A:ore", out int qualified) && qualified == ore, "cross-mod qualified lookup");
        var planned = new VeinRegistry();
        planned.ReserveFixed(" B ", " salt ", 15);
        planned.ReserveFixed("B", "B:salt", 15);
        Equal(15, planned.VeinTypeCount, "reservation does not publish a phantom vein");
        False(planned.TryGetVeinId("B", "salt", out _), "reserved slot is not registered");
        Reject<InvalidOperationException>(() => planned.ReserveFixed("A", "ore", 15));
        Reject<InvalidOperationException>(() => planned.ReserveFixed("B", "salt", 16));
        Equal(16, planned.Register(new VeinDescriptor("ore", "A", "Ore", "", 1101) { PreferredVeinId = 15 }), "preferred skips reservation");
        Equal(15, planned.Register(new VeinDescriptor("salt", "B", "Salt", "", 1102) { FixedVeinId = 15 }), "fixed registration can run last");
        Reject<InvalidOperationException>(() => planned.ReserveFixed("C", "metal", 16));
        var reverse = new VeinRegistry();
        reverse.Register(new VeinDescriptor("salt", "B", "Salt", "", 1102) { FixedVeinId = 15 });
        Equal(16, reverse.Register(new VeinDescriptor("ore", "A", "Ore", "", 1101)), "dynamic skips prior fixed slot");

        LDB.veins.dataArray = Enumerable.Range(1, 14).Select(id => new VeinProto { ID = id, Name = "V" + id }).ToArray();

        var fractal = new VeinData { type = EVeinType.Fractal, modelIndex = 4 };
        DspCore.Bind("test.tint", ModKind.Standard).SetVeinColor(fractal.type, new Color32(1, 2, 3, 255));
        VeinRuntime.Apply();
        Equal(10u, VeinRuntime.VeinDataToAnimDataState(fractal), "crystal shader indexes its own color slot");
        var crystal = new Material();
        LDB.veins.Select(10)!.ModelIndex = 4;
        var models = LDB.models.dataArray;
        LDB.models.dataArray = [new ModelProto { ID = 4, prefabDesc = new PrefabDesc { materials = [crystal] } }];
        try { VeinRuntime.ApplyMinerColorTextures(); }
        finally { LDB.models.dataArray = models; }
        Equal((byte)2, crystal.Colors[Shader.PropertyToID("_Color10")].g, "fractal tint reaches the shared crystal material");
        Equal(1, crystal.Colors.Count, "other crystal slots remain unchanged");
        False(VeinRuntime.HasCustomVeins, "a tint does not add a vein type");

        // 1. Fixed vein IDs are honored exactly and drive the lock-free counts.
        int aluminumId = Veins.AddVein("aluminum", "mod.a", "Aluminum", "Al", 1101, new Color32(140, 155, 170, 255), fixedVeinId: 20);
        Equal(20, aluminumId, "fixed vein ID 20 honored");
        Equal(21, Veins.GetVeinTypeCount(), "type count follows highest fixed ID");
        Equal(21, Veins.GetActiveVeinTypeCount(), "lock-free active count follows the registry snapshot before runtime apply");

        // 2. A conflicting fixed ID fails immediately and names both owners.
        try
        {
            Veins.AddVein("copper", "mod.b", "Copper", "Cu", 1102, new Color32(240, 220, 60, 255), fixedVeinId: 20);
            throw new InvalidOperationException("expected a fixed vein ID conflict");
        }
        catch (InvalidOperationException ex)
        {
            Contains(ex.Message, "mod.a:aluminum", "conflict names the first owner");
            Contains(ex.Message, "mod.b:copper", "conflict names the second owner");
        }

        False(Veins.TryGetVeinId("mod.b", "copper", out _), "rejected fixed declaration leaves no allocation behind");
        Equal(21, Veins.GetVeinTypeCount(), "rejected fixed declaration leaves the count untouched");

        // 3. Re-registering the same vein keeps its own fixed slot.
        Equal(20, Veins.AddVein("aluminum", "mod.a", "Aluminum", "Al", 1101, new Color32(140, 155, 170, 255), fixedVeinId: 20), "same owner and key may re-register its fixed ID");
        True(DspCore.Veins.TryGetDescriptor(20, out var aluminumDescriptor) && aluminumDescriptor.Id == "aluminum", "fixed slot resolves to its descriptor");

        // 4. Preferred IDs keep their fallback when the slot is already fixed or taken.
        int preferredFallback = Veins.AddVein("sulfur", "mod.a", "Sulfur", "S", 1103, new Color32(240, 220, 60, 255), preferredVeinId: 20);
        Equal(15, preferredFallback, "preferred vein ID 20 falls back to the first contiguous slot");

        int preferredTaken = Veins.AddVein("titan", "mod.a", "Titan", "Ti", 1104, new Color32(200, 200, 200, 255), preferredVeinId: 16);
        Equal(16, preferredTaken, "preferred vein ID 16 honored while free");

        // A fixed claim must not invalidate an ID already returned to another author.
        Reject<InvalidOperationException>(() => Veins.AddVein("iron", "mod.b", "Iron", "Fe", 1105,
            new Color32(120, 150, 220, 255), fixedVeinId: 16));
        True(Veins.TryGetVeinId("mod.a", "titan", out int retainedId), "prior declaration remains registered");
        Equal(16, retainedId, "allocated ID remains stable");

        // 6. Range validation for fixed IDs.
        Reject<ArgumentOutOfRangeException>(() => Veins.AddVein("low", "mod.c", "Low", "L", 1106, new Color32(1, 2, 3, 255), fixedVeinId: 14));
        Reject<ArgumentOutOfRangeException>(() => Veins.AddVein("high", "mod.c", "High", "H", 1107, new Color32(1, 2, 3, 255), fixedVeinId: 64));

        Equal(17, Veins.AddVein("late", "mod.b", "Late", "", 1106, new Color32(1, 2, 3, 255), preferredVeinId: 15),
            "late preference falls back instead of displacing an automatic allocation");
        True(Veins.TryGetVeinId("mod.a", "sulfur", out int sulfur) && sulfur == preferredFallback, "theme references stay valid");

        Equal(20, Veins.AddVein("aluminum", "mod.a", "Aluminum", "Al", 1101, default,
            preferredVeinId: 19, configure: proto => proto.ID = 19), "replacement retains published theme ID");
        Reject<InvalidOperationException>(() => Veins.AddVein("aluminum", "mod.a", "Aluminum", "Al", 1101, default, fixedVeinId: 18));

        // 7. Runtime apply expands LDB.veins and publishes the active enum bound.
        VeinRuntime.Apply();
        True(VeinRuntime.HasCustomVeins, "runtime applied custom veins");
        fractal.modelIndex = 1;
        Equal(0xff030201u, VeinRuntime.RefVeinDataToAnimDataState(ref fractal), "vanilla tint survives custom vein registration");
        Equal(21, Veins.GetActiveVeinTypeCount(), "active enum bound follows the highest custom vein ID after apply");
        var fixedProto = LDB.veins.Select(20);
        True(fixedProto != null && fixedProto.ID == 20, "LDB.veins exposes the fixed vein proto");
        Equal(1101, fixedProto!.MiningItem, "fixed vein proto keeps its mining item");
        Equal(0, VeinRuntime.GetMiningItem(LDB.veins.Select(19)), "detail panels skip sparse vein ID");
        Equal(1101, VeinRuntime.GetMiningItem(fixedProto), "detail panels retain the next occupied slot");

        // 8. The hot-path counter is lock-free and allocation-free.
        int sink = Veins.GetActiveVeinTypeCount();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1024; i++)
        {
            sink += Veins.GetActiveVeinTypeCount();
        }
        long after = GC.GetAllocatedBytesForCurrentThread();
        Equal(before, after, "GetActiveVeinTypeCount allocates nothing on the hot path");
        True(sink > 0, "hot-path counter stayed usable");
    }
}
