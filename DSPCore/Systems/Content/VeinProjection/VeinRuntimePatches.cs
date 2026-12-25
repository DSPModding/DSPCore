using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal static class VeinRuntimePatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(PlanetData), nameof(PlanetData.CopyScannedDataFrom))]
    private static void CopyBirthResourcePoints(PlanetData __instance, PlanetData __0) =>
        BirthResourcePointFields.CopyInjected(BirthResourcePointFields.PlanetSlots, __0, __instance);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(PlanetAlgorithm), nameof(PlanetAlgorithm.GenerateVeins))]
    [HarmonyPatch(typeof(PlanetAlgorithm7), nameof(PlanetAlgorithm7.GenerateVeins))]
    [HarmonyPatch(typeof(PlanetAlgorithm11), nameof(PlanetAlgorithm11.GenerateVeins))]
    [HarmonyPatch(typeof(PlanetAlgorithm12), nameof(PlanetAlgorithm12.GenerateVeins))]
    [HarmonyPatch(typeof(PlanetAlgorithm13), nameof(PlanetAlgorithm13.GenerateVeins))]
    private static IEnumerable<CodeInstruction> PatchGenerateVeinsLimit(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var getter = AccessTools.Method(typeof(VeinRuntime), nameof(VeinRuntime.GetVeinTypeCount));
        for (int i = 0; i + 1 < code.Count; i++)
        {
            if (code[i].opcode == OpCodes.Ldc_I4_S
                && code[i].operand is sbyte val && val == 15
                && (code[i + 1].opcode == OpCodes.Bge || code[i + 1].opcode == OpCodes.Bge_S))
            {
                code[i].opcode = OpCodes.Call;
                code[i].operand = getter;
                break;
            }
        }
        return code;
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UISandboxMenu), nameof(UISandboxMenu.StaticLoad))]
    private static IEnumerable<CodeInstruction> ClampSandboxVanillaVeinLoop(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var veinsGetter = AccessTools.PropertyGetter(typeof(LDB), nameof(LDB.veins));
        for (int i = 0; i + 4 < code.Count; i++)
        {
            if (code[i].opcode == OpCodes.Ldloc_0
                && code[i + 1].Calls(veinsGetter)
                && code[i + 2].opcode == OpCodes.Ldfld
                && code[i + 3].opcode == OpCodes.Ldlen)
            {
                code[i + 1].opcode = OpCodes.Ldc_I4_S;
                code[i + 1].operand = (sbyte)14;
                code[i + 2].opcode = OpCodes.Nop;
                code[i + 2].operand = null;
                code[i + 3].opcode = OpCodes.Nop;
                code[i + 3].operand = null;
                if (code[i + 4].opcode == OpCodes.Conv_I4)
                {
                    code[i + 4].opcode = OpCodes.Nop;
                    code[i + 4].operand = null;
                }
                break;
            }
        }
        return code;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UISandboxMenu), nameof(UISandboxMenu.OnCategoryButtonClick))]
    private static void PageSandboxVeins(int __0, ref int ___currentCategory)
    {
        if (__0 == 1 && ___currentCategory == 1)
        {
            // Make the vanilla click handler refresh the buttons instead of closing the category.
            if (VeinRuntime.NextSandboxPage()) ___currentCategory = 0;
        }
        else VeinRuntime.RestoreSandboxPage();
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UISandboxMenu), "_OnClose")]
    private static void CloseSandboxVeins() => VeinRuntime.RestoreSandboxPage();

    [HarmonyPostfix]
    [HarmonyPatch(typeof(PlanetModelingManager), "PrepareWorks")]
    private static void RefreshPlanetModelingVeinCaches()
    {
        if (VeinRuntime.HasCustomVeins)
        {
            VeinRuntime.RefreshPlanetModelingCaches();
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UISandboxMenu), nameof(UISandboxMenu.StaticLoad))]
    private static void PopulateSandboxCustomVeins()
    {
        VeinRuntime.PopulateSandboxVeins();
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIPlanetDetail), "OnPlanetDataSet")]
    private static IEnumerable<CodeInstruction> PatchPlanetDetailVeinEnumLimit(IEnumerable<CodeInstruction> instructions)
    {
        var code = PrepareDetailLoops(instructions);
        PatchDetailLoop(code, (int)EVeinType.Coal);
        PatchDetailLoop(code, VeinRegistry.VanillaVeinTypeCount);
        return code;
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIStarDetail), "OnStarDataSet")]
    private static IEnumerable<CodeInstruction> PatchStarDetailVeinEnumLimit(IEnumerable<CodeInstruction> instructions)
    {
        var code = PrepareDetailLoops(instructions);
        var index = PatchDetailLoop(code, VeinRegistry.VanillaVeinTypeCount);
        var normal = AccessTools.Method(typeof(VeinRuntime), nameof(VeinRuntime.IsNormalDetailVein));
        int matches = 0;
        for (int i = 1; i + 1 < code.Count; i++)
        {
            if (!code[i - 1].IsLdloc() || !Equals(code[i - 1].operand, index) || !code[i].LoadsConstant((int)EVeinType.Oil)) continue;
            // Only change the observation gate and label highlight. Oil rate tests compare for equality.
            var comparison = code[i + 1];
            if (comparison.opcode == OpCodes.Bge || comparison.opcode == OpCodes.Bge_S) comparison.opcode = OpCodes.Brfalse;
            else if (comparison.opcode == OpCodes.Clt) comparison.opcode = OpCodes.Nop;
            else continue;
            code[i].opcode = OpCodes.Call;
            code[i].operand = normal;
            matches++;
        }
        if (matches != 2) throw new InvalidOperationException($"Unexpected star detail vein comparisons: {matches}.");
        return code;
    }

    private static List<CodeInstruction> PrepareDetailLoops(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var miningItem = AccessTools.Field(typeof(VeinProto), nameof(VeinProto.MiningItem));
        var getMiningItem = AccessTools.Method(typeof(VeinRuntime), nameof(VeinRuntime.GetMiningItem));
        foreach (var instruction in code)
        {
            if (!instruction.LoadsField(miningItem)) continue;
            instruction.opcode = OpCodes.Call;
            instruction.operand = getMiningItem;
        }
        return code;
    }

    // Replace only index++ and the bound. Keep the real vein ID in every vanilla lookup and row.
    private static object PatchDetailLoop(List<CodeInstruction> code, int bound)
    {
        bool zeroBased = bound == (int)EVeinType.Coal;
        for (int i = 5; i + 1 < code.Count; i++)
        {
            if (!code[i].LoadsConstant(bound) || (code[i + 1].opcode != OpCodes.Blt && code[i + 1].opcode != OpCodes.Blt_S) ||
                !code[i - 1].IsLdloc() || !code[i - 2].IsStloc() || code[i - 3].opcode != OpCodes.Add ||
                !code[i - 4].LoadsConstant(1) || !code[i - 5].IsLdloc()) continue;
            var index = code[i - 1].operand;
            if (!Equals(index, code[i - 2].operand) || !Equals(index, code[i - 5].operand)) continue;
            code[i - 4].opcode = OpCodes.Call;
            code[i - 4].operand = AccessTools.Method(typeof(VeinRuntime),
                zeroBased ? nameof(VeinRuntime.NextPlanetNormalIndex) : nameof(VeinRuntime.NextDetailVeinId));
            code[i - 3].opcode = OpCodes.Nop;
            code[i].opcode = zeroBased ? OpCodes.Ldc_I4_S : OpCodes.Call;
            code[i].operand = zeroBased ? (sbyte)VeinRegistry.MaxVeinId : AccessTools.Method(typeof(VeinRuntime), nameof(VeinRuntime.GetActiveVeinTypeCount));
            return index;
        }
        throw new InvalidOperationException($"Missing detail vein loop with bound {bound}.");
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIPlanetDetail), nameof(UIPlanetDetail.RefreshDynamicProperties))]
    [HarmonyPatch(typeof(UIStarDetail), nameof(UIStarDetail.RefreshDynamicProperties))]
    private static IEnumerable<CodeInstruction> PatchDetailVeinVisibility(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var refId = AccessTools.Field(typeof(UIResAmountEntry), nameof(UIResAmountEntry.refId));
        var rare = AccessTools.Method(typeof(VeinRuntime), nameof(VeinRuntime.IsRareDetailVein));
        int matches = 0;
        for (int i = 1; i + 1 < code.Count; i++)
        {
            if (!code[i - 1].LoadsField(refId) || !code[i].LoadsConstant((int)EVeinType.Oil)) continue;
            var branch = code[i + 1];
            if (branch.opcode != OpCodes.Ble && branch.opcode != OpCodes.Ble_S) continue;
            code[i].opcode = OpCodes.Call;
            code[i].operand = rare;
            branch.opcode = OpCodes.Brfalse;
            matches++;
        }
        if (matches != 2) throw new InvalidOperationException($"Unexpected unobserved vein comparisons: {matches}.");
        return code;
    }
}
