using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal static class TechPagePatches
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(TechProto), nameof(TechProto.page), MethodType.Getter)]
    private static bool Page(TechProto __instance, ref int __result)
    {
        __result = TechPageRuntime.PageForProto(__instance);
        return false;
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UITechTree), "_OnOpen")]
    private static IEnumerable<CodeInstruction> Open(IEnumerable<CodeInstruction> instructions) => Rewrite(instructions, 1);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UITechTree), nameof(UITechTree.OnPageChanged))]
    private static IEnumerable<CodeInstruction> ChangePage(IEnumerable<CodeInstruction> instructions) => Rewrite(instructions, 1);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UITechTree), "_OnUpdate")]
    private static IEnumerable<CodeInstruction> Update(IEnumerable<CodeInstruction> instructions) => Rewrite(instructions, 2);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UITechTree), "_OnLateUpdate")]
    private static IEnumerable<CodeInstruction> LateUpdate(IEnumerable<CodeInstruction> instructions) => Rewrite(instructions, 2);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UISignalPicker), "RefreshIcons")]
    private static IEnumerable<CodeInstruction> Signals(IEnumerable<CodeInstruction> instructions) => Rewrite(instructions, 3);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UISignalTagPicker), "RefreshIcons")]
    private static IEnumerable<CodeInstruction> Tags(IEnumerable<CodeInstruction> instructions) => Rewrite(instructions, 3);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(GD_GroupUpgrade), "CheckUpgradeTech")]
    private static IEnumerable<CodeInstruction> UpgradeGoal(IEnumerable<CodeInstruction> instructions) => Rewrite(instructions, 1, true);

    // 保留跳转目标、标签和异常块。页码 0 对应 id < 2000，页码 1 对应 id > 1999。
    internal static List<CodeInstruction> Rewrite(IEnumerable<CodeInstruction> instructions, int expected, bool goal = false)
    {
        var code = new List<CodeInstruction>(instructions);
        var lookup = AccessTools.Method(typeof(TechPageRuntime), nameof(TechPageRuntime.PageForId));
        int matched = 0;
        for (int i = 0; i + 1 < code.Count; i++)
        {
            var op = code[i + 1].opcode;
            bool upgrade = !goal && code[i].LoadsConstant(1999) && (op == OpCodes.Bgt || op == OpCodes.Bgt_S);
            bool technology = code[i].LoadsConstant(2000) && (goal
                ? op == OpCodes.Ble || op == OpCodes.Ble_S
                : op == OpCodes.Blt || op == OpCodes.Blt_S);
            if (!technology && !upgrade) continue;

            code[i].opcode = OpCodes.Call;
            code[i].operand = lookup;
            code[i + 1].opcode = upgrade ? OpCodes.Brtrue : OpCodes.Brfalse;
            matched++;
        }
        if (matched != expected) throw new InvalidOperationException($"Tech page comparisons matched {matched}, expected {expected}.");
        return code;
    }
}

[HarmonyPatch(typeof(UITechNode), nameof(UITechNode.DetermineTechVisible))]
internal static class TechVisibilityPatch
{
    internal static bool Prefix(UITechNode __instance, ref bool __result)
    {
        if (!TechPageRuntime.TryGetVisibility(__instance.techProto, out var visible)) return true;
        // _OnUpdate 忽略返回值，节点还要同步 ManualBehaviour 的活动状态。
        if (visible) __instance._Open();
        else __instance._Close();
        __result = visible;
        return false;
    }
}

internal static class TechPrerequisitePatch
{
    // 仅扩展按钮判定。缩放时的原版条件面板按科技等级索引元数据数组，只适用于 2701..2706。
    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UITechNode), nameof(UITechNode.UpdateInfoDynamic))]
    private static IEnumerable<CodeInstruction> IncludeCustomRequirement(IEnumerable<CodeInstruction> instructions)
    {
        var has = AccessTools.Method(typeof(UITechNode), "HasPrerequisite");
        int matched = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if ((instruction.opcode != OpCodes.Call && instruction.opcode != OpCodes.Callvirt) || !Equals(instruction.operand, has)) continue;
            matched++;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(TechPrerequisitePatch), nameof(HasRequirement)));
        }
        if (matched != 1) throw new InvalidOperationException($"HasPrerequisite matched {matched}, expected 1.");
    }

    internal static bool HasRequirement(bool vanilla, UITechNode node) =>
        vanilla || TechPageRuntime.HasPrerequisiteOverride(node.techProto);

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UITechNode), "DeterminePrerequisiteSuffice")]
    private static bool OverridePrerequisite(UITechNode __instance, ref bool __result)
    {
        if (!TechPageRuntime.TryGetPrerequisiteSuffice(__instance.techProto, out var suffices))
        {
            return true;
        }

        __result = suffices;
        return false;
    }
}

internal static class TechNodeRefreshPatch
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(UITechNode), nameof(UITechNode.UpdateInfoDynamic))]
    private static void OnNodeUpdated(UITechNode __instance)
    {
        TechPageRuntime.NotifyNodeRefresh(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UITechTree), nameof(UITechTree.OnPageChanged))]
    [HarmonyPatch(typeof(UITechTree), "OnTechUnlocked")]
    private static void OnTreeRefreshed(UITechTree __instance)
    {
        if (__instance?.nodes == null) return;
        foreach (var pair in __instance.nodes)
        {
            TechPageRuntime.NotifyNodeRefresh(pair.Value);
        }
    }
}
