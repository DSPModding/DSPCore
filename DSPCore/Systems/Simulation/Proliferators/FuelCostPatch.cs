using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

[HarmonyPatch(typeof(PowerGeneratorComponent), nameof(PowerGeneratorComponent.GenEnergyByFuel))]
internal static class FuelCostPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var table = AccessTools.Field(typeof(Cargo), nameof(Cargo.incFastDivisionNumerator));
        var generation = AccessTools.Field(typeof(PowerGeneratorComponent), nameof(PowerGeneratorComponent.genEnergyPerTick));
        var level = AccessTools.Field(typeof(PowerGeneratorComponent), nameof(PowerGeneratorComponent.fuelIncLevel));
        var cost = AccessTools.Method(typeof(ProliferatorRuntime), nameof(ProliferatorRuntime.FuelCost));
        int matches = 0;
        // Both the current fuel and its replacement consume the same demand already on the stack.
        for (int i = code.Count - 7; i >= 5; i--)
        {
            if (!code[i].LoadsField(table) || !code[i - 5].LoadsConstant(Cargo.incFastDivisionDenominator)
                || code[i - 4].opcode != OpCodes.Conv_I8 || code[i - 3].opcode != OpCodes.Mul
                || code[i - 2].opcode != OpCodes.Ldarg_0 || !code[i - 1].LoadsField(generation)
                || code[i + 1].opcode != OpCodes.Ldarg_0 || !code[i + 2].LoadsField(level)
                || code[i + 3].opcode != OpCodes.Ldelem_I4 || code[i + 4].opcode != OpCodes.Conv_I8
                || code[i + 5].opcode != OpCodes.Mul || code[i + 6].opcode != OpCodes.Div) continue;
            for (int j = i - 5; j <= i + 6; j++)
            {
                if (code[j].labels.Count != 0 || code[j].blocks.Count != 0)
                    throw new InvalidOperationException("Unexpected branch inside fuel cost calculation.");
            }
            code[i + 6] = new CodeInstruction(OpCodes.Call, cost);
            code.RemoveRange(i + 3, 3);
            code.RemoveAt(i);
            code.RemoveRange(i - 5, 3);
            matches++;
            i -= 5;
        }
        if (matches != 2) throw new InvalidOperationException($"Expected both fuel cost calculations, found {matches}.");
        return code;
    }
}
