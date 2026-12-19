using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal static class VeinRuntimePatches
{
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
    [HarmonyPatch(typeof(PlanetModelingManager), "LoadingPlanetFactoryMain")]
    private static IEnumerable<CodeInstruction> PatchLoadingPlanetVeinAnimState(IEnumerable<CodeInstruction> instructions)
    {
        return ReplaceVeinTypeAnimState(instructions,
            AccessTools.Method(typeof(VeinRuntime), nameof(VeinRuntime.RefVeinDataToAnimDataState)));
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.AddVeinData))]
    private static IEnumerable<CodeInstruction> PatchAddVeinDataAnimState(IEnumerable<CodeInstruction> instructions)
    {
        return ReplaceVeinTypeAnimState(instructions,
            AccessTools.Method(typeof(VeinRuntime), nameof(VeinRuntime.VeinDataToAnimDataState)));
    }
    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIPlanetDetail), "OnPlanetDataSet")]
    private static IEnumerable<CodeInstruction> PatchPlanetDetailVeinEnumLimit(IEnumerable<CodeInstruction> instructions)
    {
        return ReplaceVeinEnumUpperBound(instructions,
            AccessTools.Method(typeof(VeinRuntime), nameof(VeinRuntime.GetActiveVeinTypeCount)));
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UIStarDetail), "OnStarDataSet")]
    private static IEnumerable<CodeInstruction> PatchStarDetailVeinEnumLimit(IEnumerable<CodeInstruction> instructions)
    {
        return ReplaceVeinEnumUpperBound(instructions,
            AccessTools.Method(typeof(VeinRuntime), nameof(VeinRuntime.GetActiveVeinTypeCount)));
    }

    private static List<CodeInstruction> ReplaceVeinEnumUpperBound(IEnumerable<CodeInstruction> instructions, System.Reflection.MethodInfo getter)
    {
        var code = new List<CodeInstruction>(instructions);
        // 固定编号之间的空槽 Select 会返回 null，先替换全部 MiningItem 读取，再改写枚举上限，顺序无关。
        // Sparse fixed slots make Select return null; null-protect MiningItem in a separate pass before rewriting bounds.
        var miningItem = AccessTools.Field(typeof(VeinProto), nameof(VeinProto.MiningItem));
        var getMiningItem = AccessTools.Method(typeof(VeinRuntime), nameof(VeinRuntime.GetMiningItem));
        for (int i = 0; i < code.Count; i++)
        {
            if (code[i].LoadsField(miningItem))
            {
                code[i].opcode = OpCodes.Call;
                code[i].operand = getMiningItem;
            }
        }
        for (int i = 0; i + 1 < code.Count; i++)
        {
            if (code[i].opcode == OpCodes.Ldc_I4_S
                && code[i].operand is sbyte val && val == VeinRegistry.VanillaVeinTypeCount
                && (code[i + 1].opcode == OpCodes.Blt || code[i + 1].opcode == OpCodes.Blt_S))
            {
                code[i].opcode = OpCodes.Call;
                code[i].operand = getter;
            }
        }
        return code;
    }

    private static List<CodeInstruction> ReplaceVeinTypeAnimState(IEnumerable<CodeInstruction> instructions, System.Reflection.MethodInfo helper)
    {
        var code = new List<CodeInstruction>(instructions);
        var veinTypeField = AccessTools.Field(typeof(VeinData), nameof(VeinData.type));
        var animStateField = AccessTools.Field(typeof(AnimData), nameof(AnimData.state));
        for (int i = 0; i + 1 < code.Count; i++)
        {
            if (code[i].LoadsField(veinTypeField) && code[i + 1].StoresField(animStateField))
            {
                code[i].opcode = OpCodes.Call;
                code[i].operand = helper;
                break;
            }
        }
        return code;
    }
}
