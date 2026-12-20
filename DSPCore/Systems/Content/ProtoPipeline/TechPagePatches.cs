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

internal static class TechVisibilityPatch
{
    [HarmonyPrefix, HarmonyPatch(typeof(UITechNode), nameof(UITechNode.DetermineTechVisible))]
    internal static bool Prefix(UITechNode __instance, ref bool __result)
    {
        if (!TechPageRuntime.TryGetVisibility(__instance.techProto, out var visible)) return true;
        // _OnUpdate 忽略返回值，节点还要同步 ManualBehaviour 的活动状态。
        if (visible) __instance._Open();
        else __instance._Close();
        __result = visible;
        return false;
    }

    [HarmonyTranspiler, HarmonyPatch(typeof(UITechNode), nameof(UITechNode.UpdateConnDynamic))]
    internal static List<CodeInstruction> RewriteConnections(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        static bool Local(CodeInstruction instruction, OpCode opcode, int index) =>
            instruction.opcode == opcode && (instruction.operand is System.Reflection.LocalVariableInfo local
                ? local.LocalIndex == index : Convert.ToInt32(instruction.operand) == index);

        // UpdateConnDynamic checks each child twice. V_18 also controls the selected-node layout.
        int layout = code.FindIndex(i => Local(i, OpCodes.Stloc_S, 18));
        int arrow = code.FindIndex(i => Local(i, OpCodes.Stloc_S, 35));
        int first = code.FindIndex(i => Local(i, OpCodes.Stloc_S, 16));
        int second = code.FindIndex(i => Local(i, OpCodes.Stloc_S, 33));
        if (first < 0 || layout <= first || layout + 4 >= second || arrow <= second ||
            !Local(code[layout + 1], OpCodes.Ldloc_S, 17) || code[layout + 2].opcode != OpCodes.Brtrue_S ||
            !Local(code[layout + 3], OpCodes.Ldloc_S, 18) || code[layout + 4].opcode != OpCodes.Brfalse)
            throw new InvalidOperationException("Unexpected tech connection layout gate.");
        int active = code.FindIndex(arrow + 1, i => Local(i, OpCodes.Ldloc_S, 34));
        if (active < 0 || active + 2 >= code.Count || !Local(code[active + 1], OpCodes.Ldloc_S, 35) ||
            code[active + 2].opcode != OpCodes.Or)
            throw new InvalidOperationException("Unexpected tech connection activation gate.");

        var check = AccessTools.Method(typeof(TechPageRuntime), nameof(TechPageRuntime.ConnectionVisible));
        // V_34 and V_35 are used only as a disjunction for the arrow and the single-child output line.
        code.InsertRange(arrow + 1, new[]
        {
            new CodeInstruction(OpCodes.Ldloc_S, code[second].operand),
            new CodeInstruction(OpCodes.Ldloc_S, code[active].operand),
            new CodeInstruction(OpCodes.Ldloc_S, code[arrow].operand),
            new CodeInstruction(OpCodes.Or), new CodeInstruction(OpCodes.Call, check),
            new CodeInstruction(OpCodes.Stloc_S, code[active].operand),
            new CodeInstruction(OpCodes.Ldc_I4_0), new CodeInstruction(OpCodes.Stloc_S, code[arrow].operand)
        });
        code[layout + 2].opcode = OpCodes.Ldloc_S;
        code[layout + 2].operand = code[layout].operand;
        code[layout + 3].opcode = OpCodes.Or;
        code[layout + 3].operand = null;
        code.Insert(layout + 4, new CodeInstruction(OpCodes.Call, check));
        code.Insert(layout + 1, new CodeInstruction(OpCodes.Ldloc_S, code[first].operand));
        return code;
    }

    // Vanilla hides the shared stem only for a single child. Track just the groups we closed.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<UITechNode, object> HiddenGroups = new();

    [HarmonyPostfix, HarmonyPatch(typeof(UITechNode), nameof(UITechNode.UpdateConnDynamic))]
    internal static void RefreshGroup(UITechNode __instance, UnityEngine.RectTransform[] ___arrows)
    {
        var children = __instance.techProto.postTechArray;
        if (children.Length < 2 || children.Length != ___arrows.Length) return;
        bool controlled = false, visible = false;
        for (int i = 0; i < children.Length; i++)
        {
            controlled |= TechPageRuntime.HasVisibility(children[i]);
            visible |= ___arrows[i].gameObject.activeSelf;
        }
        var group = __instance.connGroup.gameObject;
        if (!controlled || visible)
        {
            if (HiddenGroups.Remove(__instance)) group.SetActive(true);
        }
        else if (group.activeSelf)
        {
            HiddenGroups.GetOrCreateValue(__instance);
            group.SetActive(false);
        }
    }
}

internal static class TechPrerequisitePatch
{
    // 缩放面板按等级索引原版产量数组。自定义判定只接管按钮，绝不引导它访问这组数组。
    [HarmonyPrefix, HarmonyPatch(typeof(UITechNode), "SetTechPrerequisite")]
    internal static void FilterMetadataText(ref TechProto? __0)
    {
        if (TechPageRuntime.HasPrerequisiteOverride(__0)) __0 = null;
    }

    [HarmonyTranspiler, HarmonyPatch(typeof(UITechNode), "UpdateLayoutDynamic")]
    private static IEnumerable<CodeInstruction> FilterLayout(IEnumerable<CodeInstruction> instructions) =>
        RewriteRequirement(instructions, nameof(FilterMetadataPanel));

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(UITechNode), nameof(UITechNode.UpdateInfoDynamic))]
    private static IEnumerable<CodeInstruction> IncludeCustomRequirement(IEnumerable<CodeInstruction> instructions) =>
        RewriteRequirement(instructions, nameof(HasRequirement));

    private static IEnumerable<CodeInstruction> RewriteRequirement(IEnumerable<CodeInstruction> instructions, string filter)
    {
        var has = AccessTools.Method(typeof(UITechNode), "HasPrerequisite");
        int matched = 0;
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if ((instruction.opcode != OpCodes.Call && instruction.opcode != OpCodes.Callvirt) || !Equals(instruction.operand, has)) continue;
            matched++;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(TechPrerequisitePatch), filter));
        }
        if (matched != 1) throw new InvalidOperationException($"HasPrerequisite matched {matched}, expected 1.");
    }

    internal static bool HasRequirement(bool vanilla, UITechNode node) =>
        TechPageRuntime.RequiresCheck(node.techProto, vanilla);

    internal static bool FilterMetadataPanel(bool vanilla, UITechNode node) =>
        vanilla && !TechPageRuntime.HasPrerequisiteOverride(node.techProto);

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
    [HarmonyPostfix, HarmonyPatch(typeof(UITechNode), "UpdateInfoComplete")]
    private static void Info(UITechNode __instance) => TechPageRuntime.NotifyUpdate(__instance, TechNodeUpdate.Info);

    [HarmonyPostfix, HarmonyPatch(typeof(UITechNode), "UpdateLayoutDynamic")]
    private static void Layout(UITechNode __instance) => TechPageRuntime.NotifyUpdate(__instance, TechNodeUpdate.Layout);

    [HarmonyPostfix, HarmonyPatch(typeof(UITechNode), nameof(UITechNode.UpdateConnDynamic))]
    private static void Connections(UITechNode __instance) => TechPageRuntime.NotifyUpdate(__instance, TechNodeUpdate.Connections);

    [HarmonyPostfix, HarmonyPatch(typeof(GameHistoryData), "NotifyTechUnlock")]
    private static void Unlocked(int __0, int __1, bool __2) => TechPageRuntime.NotifyUnlock(__0, __1, __2);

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
