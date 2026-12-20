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
        var factory = system?.factory;
        var planet = system?.planet;
        bool allowed = false;
        if (factory != null && planet?.star != null)
        {
            var type = MegaStructureRuntime.At(planet!.star.index);
            allowed = MegaStructureRuntime.CanReceive(type, ref gen, factory);
        }
        if (allowed)
            return gen.EnergyCap_Gamma_Req(x, y, z, increase, eta);
        gen.capacityCurrentTick = 0;
        gen.currentStrength = gen.warmupSpeed = 0;
        return 0;
    }

    private static int Insert(PlanetFactory factory, int target, int slot, int item, byte count, byte inc, out byte remainInc, ref PowerGeneratorComponent gen) =>
        MegaStructureRuntime.InsertReceiverOutput(factory, target, slot, item, count, inc, out remainInc, ref gen);
}
