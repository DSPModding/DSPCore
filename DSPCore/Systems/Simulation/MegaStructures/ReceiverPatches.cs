using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal static class ReceiverPatches
{
    [HarmonyTranspiler, HarmonyPatch(typeof(PowerSystem), nameof(PowerSystem.RequestDysonSpherePower))]
    private static IEnumerable<CodeInstruction> Demand(IEnumerable<CodeInstruction> instructions) =>
        Replace(instructions, typeof(PowerGeneratorComponent), nameof(PowerGeneratorComponent.EnergyCap_Gamma_Req), nameof(Request), 1);

    [HarmonyTranspiler, HarmonyPatch(typeof(PowerGeneratorComponent), nameof(PowerGeneratorComponent.GameTick_Gamma))]
    private static IEnumerable<CodeInstruction> Output(IEnumerable<CodeInstruction> instructions) =>
        Replace(instructions, typeof(PlanetFactory), nameof(PlanetFactory.InsertInto), nameof(Insert), 6);

    private static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> instructions, Type owner, string original, string replacement, int expected)
    {
        int hits = 0;
        foreach (var i in instructions)
        {
            if (i.operand is System.Reflection.MethodInfo method && method.DeclaringType == owner && method.Name == original)
            {
                hits++;
                yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(i);
                i.opcode = OpCodes.Call;
                i.operand = AccessTools.Method(typeof(ReceiverPatches), replacement);
            }
            yield return i;
        }
        if (hits != expected) throw new InvalidOperationException("Unexpected receiver sites for " + original);
    }

    private static long Request(ref PowerGeneratorComponent gen, float x, float y, float z, float increase, float eta, PowerSystem system)
    {
        var type = MegaStructureRuntime.At(system.planet.star.index);
        bool allowed = MegaStructureRuntime.CanReceive(type, ref gen);
        if (gen.productId != 0 && MegaStructures.Ordered.Length > 1 && ReferenceEquals(type, MegaStructures.Vanilla))
        {
            var prefab = PlanetFactory.PrefabDescByModelIndex[system.factory.entityPool[gen.entityId].modelIndex];
            if (prefab != null && gen.productId == prefab.powerProductId) gen.productHeat = prefab.powerProductHeat;
            else allowed = false;
        }
        if (allowed)
            return gen.EnergyCap_Gamma_Req(x, y, z, increase, eta);
        gen.capacityCurrentTick = 0;
        gen.currentStrength = gen.warmupSpeed = 0;
        return 0;
    }

    private static int Insert(PlanetFactory factory, int target, int slot, int item, byte count, byte inc, out byte remainInc, ref PowerGeneratorComponent gen)
    {
        if (MegaStructures.Ordered.Length > 1 && target > 0 && factory.entityPool[target].beltId > 0)
        {
            var product = MegaStructureRuntime.Product(MegaStructureRuntime.At(factory.planet.star.index), item);
            if (product?.AllowAutoPile == true) count = (byte)MegaStructureRuntime.Pile(gen.productCount, GameMain.history.stationPilerLevel, true);
        }
        int inserted = factory.InsertInto(target, slot, item, count, inc, out remainInc);
        // Vanilla subtracts the first item and selects the next output port on failure.
        if (inserted <= 0) return 0;
        gen.productCount -= inserted - 1;
        return 1;
    }
}
