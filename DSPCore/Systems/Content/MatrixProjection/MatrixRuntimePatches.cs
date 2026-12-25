using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

/// <summary>
/// 研究矩阵扩展的原版方法接线；未注册自定义矩阵时保持原版行为与零额外分配。
/// Vanilla method wiring for the research matrix extension; keeps vanilla behavior and zero extra allocations when no custom matrix is registered.
/// </summary>
internal static class MatrixRuntimePatches
{
    private static readonly FieldInfo MatrixIdsField = AccessTools.Field(typeof(LabComponent), nameof(LabComponent.matrixIds));
    private static readonly FieldInfo MatrixPointsField = AccessTools.Field(typeof(LabComponent), nameof(LabComponent.matrixPoints));
    private static readonly FieldInfo NeedsField = AccessTools.Field(typeof(LabComponent), nameof(LabComponent.needs));
    private static readonly FieldInfo MatrixServedField = AccessTools.Field(typeof(LabComponent), nameof(LabComponent.matrixServed));

    private static readonly MethodInfo SpeedLimitMethod = AccessTools.Method(typeof(MatrixRuntime), nameof(MatrixRuntime.ResearchSpeedLimit));
    private static readonly MethodInfo TransferMethod = AccessTools.Method(typeof(MatrixRuntime), nameof(MatrixRuntime.TransferMatrixToNext));
    private static readonly MethodInfo IndexOrDeltaMethod = AccessTools.Method(typeof(MatrixRuntime), nameof(MatrixRuntime.MatrixIndexOrDelta));
    private static readonly MethodInfo ShaderDeltaMethod = AccessTools.Method(typeof(MatrixRuntime), nameof(MatrixRuntime.ShaderDelta));
    private static readonly MethodInfo NormalizeInsertMethod = AccessTools.Method(typeof(MatrixRuntime), nameof(MatrixRuntime.NormalizeInsertItemId));
    private static readonly MethodInfo MatrixCountMethod = AccessTools.Method(typeof(MatrixRuntime), nameof(MatrixRuntime.MatrixCount));
    private static readonly MethodInfo ProductShaderSlotMethod = AccessTools.Method(typeof(MatrixRuntime), nameof(MatrixRuntime.ProductShaderSlot));
    private static readonly MethodInfo EffectCubeIndexMethod = AccessTools.Method(typeof(MatrixRuntime), nameof(MatrixRuntime.EffectCubeIndex));
    private static readonly MethodInfo EnsureResearchArraysAndGetServedMethod = AccessTools.Method(typeof(MatrixRuntime), nameof(MatrixRuntime.EnsureResearchArraysAndGetServed));

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.EntityFastFillIn))]
    private static void EntityFastFillInPrefix(PlanetFactory __instance, int entityId)
    {
        MatrixRuntime.EnsureInitialized();
        if (!MatrixRuntime.HasCustom) return;
        MatrixRuntime.EnsureEntityLabResearchArrays(__instance, entityId);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(EntityBriefInfo), nameof(EntityBriefInfo.SetBriefInfo))]
    private static void PrepareBriefInfo(PlanetFactory __0, int __1) => MatrixRuntime.EnsureEntityLabResearchArrays(__0, __1);

    [HarmonyPrefix]
    [HarmonyPatch(typeof(ProductionExtraInfoCalculator), "CalculateFactory")]
    private static void PrepareStatistics() => MatrixRuntime.EnsureInitialized();

    // CalculateFactory keeps a by-ref lab local. Expand once before its matrixPoints loop.
    [HarmonyTranspiler]
    [HarmonyPatch(typeof(ProductionExtraInfoCalculator), "CalculateFactory")]
    private static IEnumerable<CodeInstruction> PrepareStatisticsLabs(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var mode = AccessTools.Field(typeof(LabComponent), nameof(LabComponent.researchMode));
        int index = code.FindIndex(i => i.LoadsField(mode));
        if (index < 0 || code.FindLastIndex(i => i.LoadsField(mode)) != index)
            throw new InvalidOperationException("Expected one lab research branch in factory statistics.");
        code[index].opcode = OpCodes.Call;
        code[index].operand = AccessTools.Method(typeof(MatrixRuntimePatches), nameof(PrepareStatisticsLab));
        return code;
    }

    private static bool PrepareStatisticsLab(ref LabComponent lab)
    {
        if (lab.researchMode && MatrixRuntime.HasCustom) MatrixRuntime.EnsureResearchArrays(ref lab);
        return lab.researchMode;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(LabComponent), nameof(LabComponent.Import))]
    private static void RestoreResearchSlots(ref LabComponent __instance)
    {
        MatrixRuntime.EnsureInitialized();
        if (!MatrixRuntime.HasCustom || __instance.matrixServed == null) return;
        MatrixRuntime.EnsureResearchArrays(ref __instance);
        MatrixRuntime.UpdateNeedsResearch(ref __instance);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(LabComponent), nameof(LabComponent.SetFunction))]
    private static bool SetFunctionPrefix(ref LabComponent __instance, bool _researchMode)
    {
        MatrixRuntime.EnsureInitialized();
        if (!MatrixRuntime.HasCustom || !_researchMode) return true;
        MatrixRuntime.EnsureResearchArrays(ref __instance);
        return true;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(LabComponent), nameof(LabComponent.UpdateNeedsResearch))]
    private static bool UpdateNeedsResearchPrefix(ref LabComponent __instance)
    {
        MatrixRuntime.EnsureInitialized();
        if (!MatrixRuntime.HasCustom) return true;
        MatrixRuntime.UpdateNeedsResearch(ref __instance);
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(LabComponent), nameof(LabComponent.InternalUpdateResearch))]
    private static void InternalUpdateResearchPrefix()
    {
        MatrixRuntime.EnsureInitialized();
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(LabComponent), nameof(LabComponent.InternalUpdateResearch))]
    private static IEnumerable<CodeInstruction> InternalUpdateResearchTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        int sixth = FindBlockStart(code, 5, 0);
        if (sixth < 0) return code;
        if (sixth + 4 >= code.Count) return code;
        OpCode branch = code[sixth + 4].opcode;
        if (branch != OpCodes.Ble_S && branch != OpCodes.Ble) return code;
        int first = FindBlockStart(code, 0, sixth);
        if (first < 0) return code;

        object? afterBlocks = code[sixth + 4].operand;
        var injected = new List<CodeInstruction>(8)
        {
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Call, SpeedLimitMethod),
            new CodeInstruction(OpCodes.Dup),
            new CodeInstruction(OpCodes.Stloc_0),
            new CodeInstruction(OpCodes.Brtrue, afterBlocks),
            new CodeInstruction(OpCodes.Ldc_I4_0),
            new CodeInstruction(OpCodes.Ret),
        };
        code.InsertRange(first, injected);
        return code;
    }

    private static int FindBlockStart(List<CodeInstruction> code, int index, int limit)
    {
        int end = limit > 0 ? limit : code.Count;
        for (int i = 0; i + 4 < end; i++)
        {
            if (!IsLdsfld(code[i], MatrixPointsField)) continue;
            if (!IsLdcI4(code[i + 1], index)) continue;
            if (code[i + 2].opcode != OpCodes.Ldelem_I4) continue;
            if (!IsLdcI4(code[i + 3], 0)) continue;
            return i;
        }
        return -1;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(LabComponent), nameof(LabComponent.UpdateOutputToNext))]
    private static void UpdateOutputToNextPrefix()
    {
        MatrixRuntime.EnsureInitialized();
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(LabComponent), nameof(LabComponent.UpdateOutputToNext))]
    private static IEnumerable<CodeInstruction> UpdateOutputToNextTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        int blockStart = -1;
        int blockEnd = -1;
        for (int i = 0; i + 4 < code.Count; i++)
        {
            if (code[i].opcode != OpCodes.Ldfld || !Equals(code[i].operand, NeedsField)) continue;
            if (!IsLdcI4(code[i + 1], 0)) continue;
            if (code[i + 2].opcode != OpCodes.Ldelem_I4) continue;
            if (!IsLdcI4(code[i + 3], 6001)) continue;
            if (code[i + 4].opcode != OpCodes.Bne_Un && code[i + 4].opcode != OpCodes.Bne_Un_S) continue;

            for (int j = i - 1; j >= 0; j--)
            {
                if (code[j].opcode != OpCodes.Call || !(code[j].operand is MethodInfo enter)) continue;
                if (enter.Name != "Enter" || enter.DeclaringType != typeof(System.Threading.Monitor)) continue;
                blockStart = j + 1;
                break;
            }

            for (int j = i; j + 1 < code.Count; j++)
            {
                if (!IsLdcI4(code[j], 6006)) continue;
                for (int k = j + 1; k < code.Count; k++)
                {
                    if (code[k].opcode == OpCodes.Leave || code[k].opcode == OpCodes.Leave_S) blockEnd = k - 1;
                    if (blockEnd >= 0) break;
                }
                break;
            }
            break;
        }

        if (blockStart < 0 || blockEnd <= blockStart) return code;

        code[blockStart].opcode = OpCodes.Ldarg_1;
        code[blockStart].operand = null;
        for (int i = blockStart + 1; i <= blockEnd; i++)
        {
            code[i].opcode = OpCodes.Nop;
            code[i].operand = null;
        }

        code.InsertRange(blockStart + 1, new List<CodeInstruction>(2)
        {
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Call, TransferMethod),
        });
        return code;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(LabComponent), nameof(LabComponent.InternalUpdateAssemble))]
    private static void InternalUpdateAssemblePrefix()
    {
        MatrixRuntime.EnsureInitialized();
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(LabComponent), nameof(LabComponent.InternalUpdateAssemble))]
    private static IEnumerable<CodeInstruction> InternalUpdateAssembleTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        for (int i = 0; i + 6 < code.Count; i++)
        {
            if (!IsLdsfld(code[i], MatrixIdsField)) continue;
            if (!IsLdcI4(code[i + 1], 0)) continue;
            if (code[i + 2].opcode != OpCodes.Ldelem_I4) continue;
            if (code[i + 3].opcode != OpCodes.Sub) continue;
            if (!IsLdcI4(code[i + 4], 1)) continue;
            if (code[i + 5].opcode != OpCodes.Add) continue;
            if (code[i + 6].opcode != OpCodes.Ret) continue;

            code[i].opcode = OpCodes.Call;
            code[i].operand = ProductShaderSlotMethod;
            for (int k = i + 1; k <= i + 5; k++)
            {
                code[k].opcode = OpCodes.Nop;
                code[k].operand = null;
            }
            break;
        }
        return code;
    }

    // ---- FactorySystem / GameHistoryData ----

    [HarmonyPrefix]
    [HarmonyPatch(typeof(FactorySystem), nameof(FactorySystem.GameTickLabResearchMode))]
    private static void GameTickLabResearchModePrefix()
    {
        MatrixRuntime.EnsureInitialized();
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(FactorySystem), nameof(FactorySystem.GameTickLabResearchMode))]
    private static IEnumerable<CodeInstruction> GameTickLabResearchModeTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var research = AccessTools.Method(typeof(LabComponent), nameof(LabComponent.InternalUpdateResearch));
        int site = code.FindIndex(i => Equals(i.operand, research));
        if (site < 8 || code.FindLastIndex(i => Equals(i.operand, research)) != site ||
            !IsLoadLocal(code[site - 8], 30) || !IsLoadLocal(code[site - 6], 15))
            throw new InvalidOperationException("Unexpected lab research arguments.");
        var lab = code[site - 8];
        code.InsertRange(site - 5, new[]
        {
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(lab.opcode, lab.operand),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Matrices), nameof(Matrices.ResearchSpeed)))
        });
        ReplaceMatrixDeltaSub(code, ShaderDeltaMethod, allowDirectSub: true);
        ReplaceMatrixDeltaSub(code, IndexOrDeltaMethod, allowDirectSub: false);
        return code;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GameHistoryData), nameof(GameHistoryData.Import))]
    private static void HistoryImportPrefix()
    {
        MatrixRuntime.EnsureInitialized();
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(GameHistoryData), nameof(GameHistoryData.Import))]
    private static IEnumerable<CodeInstruction> HistoryImportTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        ReplaceMatrixDeltaSub(code, IndexOrDeltaMethod, allowDirectSub: false);
        return code;
    }

    /// <summary>
    /// 把 `item - LabComponent.matrixIds[0]` 的下标计算替换为矩阵下标查询。
    /// Replaces `item - LabComponent.matrixIds[0]` index computation with the matrix index lookup.
    /// </summary>
    private static void ReplaceMatrixDeltaSub(List<CodeInstruction> code, MethodInfo replacement, bool allowDirectSub)
    {
        for (int i = 0; i + 3 < code.Count; i++)
        {
            if (!IsLdsfld(code[i], MatrixIdsField)) continue;
            if (!IsLdcI4(code[i + 1], 0)) continue;
            if (code[i + 2].opcode != OpCodes.Ldelem_I4) continue;

            if (allowDirectSub)
            {
                if (code[i + 3].opcode != OpCodes.Sub) continue;
                code[i + 3].opcode = OpCodes.Call;
                code[i + 3].operand = replacement;
                return;
            }

            if (!IsStoreLocal(code[i + 3], out int stored)) continue;
            for (int j = i + 4; j + 1 < code.Count; j++)
            {
                if (!IsLoadLocal(code[j], stored)) continue;
                if (code[j + 1].opcode != OpCodes.Sub) continue;
                code[j + 1].opcode = OpCodes.Call;
                code[j + 1].operand = replacement;
                return;
            }
        }
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.InsertInto),
        new[] { typeof(int), typeof(int), typeof(int), typeof(byte), typeof(byte), typeof(byte) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out })]
    private static IEnumerable<CodeInstruction> InsertByEntity(IEnumerable<CodeInstruction> instructions) => ExpandInsert(instructions);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.InsertInto),
        new[] { typeof(uint), typeof(int), typeof(int), typeof(byte), typeof(byte), typeof(byte) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out })]
    private static IEnumerable<CodeInstruction> InsertByTarget(IEnumerable<CodeInstruction> instructions) => ExpandInsert(instructions);

    private static IEnumerable<CodeInstruction> ExpandInsert(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        for (int i = 0; i < code.Count; i++)
        {
            if (code[i].opcode != OpCodes.Ldfld || !Equals(code[i].operand, MatrixServedField)) continue;
            code[i].opcode = OpCodes.Call;
            code[i].operand = EnsureResearchArraysAndGetServedMethod;
        }
        for (int i = 0; i + 1 < code.Count; i++)
        {
            if (!IsLdcI4(code[i], 6001)) continue;
            if (code[i + 1].opcode != OpCodes.Sub) continue;

            code.Insert(i, new CodeInstruction(OpCodes.Call, NormalizeInsertMethod));
            i += 2;
            for (int j = i; j < code.Count; j++)
            {
                if (!IsLdcI4(code[j], 6)) continue;
                code[j].opcode = OpCodes.Call;
                code[j].operand = MatrixCountMethod;
                break;
            }
            break;
        }
        return code;
    }

    // ---- LabMatrixEffect ----

    [HarmonyPrefix]
    [HarmonyPatch(typeof(LabMatrixEffect), "Update")]
    private static void LabMatrixEffectUpdatePrefix(LabMatrixEffect __instance)
    {
        MatrixRuntime.EnsureInitialized();
        var cubes = __instance.techCubes;
        if (!MatrixRuntime.HasCustom || cubes == null || cubes.Length == 0 || cubes.Length >= MatrixRuntime.Count) return;
        Array.Resize(ref __instance.techCubes, MatrixRuntime.Count);
        for (int i = cubes.Length; i < MatrixRuntime.Count; i++)
        {
            var template = cubes[Matrices.Registry.EffectCubeIndex(Matrices.GetItemId(i), 6001, cubes.Length)];
            __instance.techCubes[i] = UnityEngine.Object.Instantiate(template, template.parent);
        }
    }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(LabMatrixEffect), "Update")]
    private static IEnumerable<CodeInstruction> LabMatrixEffectUpdateTranspiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        for (int i = 0; i + 3 < code.Count; i++)
        {
            if (!IsLdsfld(code[i], MatrixIdsField)) continue;
            if (!IsLdcI4(code[i + 1], 0)) continue;
            if (code[i + 2].opcode != OpCodes.Ldelem_I4) continue;
            if (code[i + 3].opcode != OpCodes.Sub) continue;
            code[i + 3].opcode = OpCodes.Call;
            code[i + 3].operand = EffectCubeIndexMethod;
            break;
        }
        return code;
    }

    // ---- TechProto ----

    [HarmonyPostfix]
    [HarmonyPatch(typeof(TechProto), "GenPropertyOverrideItems")]
    private static void GenPropertyOverrideItemsPostfix(TechProto __instance)
    {
        MatrixRuntime.EnsureInitialized();
        if (!MatrixRuntime.HasCustom) return;
        MatrixRuntime.ApplyPropertyOverrideItems(__instance);
    }

    // ---- IL helpers ----

    private static bool IsLdsfld(CodeInstruction instruction, FieldInfo field) =>
        instruction.opcode == OpCodes.Ldsfld && Equals(instruction.operand, field);

    private static bool IsLdcI4(CodeInstruction instruction, int value)
    {
        OpCode op = instruction.opcode;
        if (op == OpCodes.Ldc_I4_M1) return value == -1;
        if (op == OpCodes.Ldc_I4_0) return value == 0;
        if (op == OpCodes.Ldc_I4_1) return value == 1;
        if (op == OpCodes.Ldc_I4_2) return value == 2;
        if (op == OpCodes.Ldc_I4_3) return value == 3;
        if (op == OpCodes.Ldc_I4_4) return value == 4;
        if (op == OpCodes.Ldc_I4_5) return value == 5;
        if (op == OpCodes.Ldc_I4_6) return value == 6;
        if (op == OpCodes.Ldc_I4_7) return value == 7;
        if (op == OpCodes.Ldc_I4_8) return value == 8;
        if (op == OpCodes.Ldc_I4_S) return instruction.operand is sbyte small && small == value;
        if (op == OpCodes.Ldc_I4) return instruction.operand is int full && full == value;
        return false;
    }

    private static bool IsStoreLocal(CodeInstruction instruction, out int index)
    {
        index = -1;
        OpCode op = instruction.opcode;
        if (op == OpCodes.Stloc_0) { index = 0; return true; }
        if (op == OpCodes.Stloc_1) { index = 1; return true; }
        if (op == OpCodes.Stloc_2) { index = 2; return true; }
        if (op == OpCodes.Stloc_3) { index = 3; return true; }
        if (op != OpCodes.Stloc_S && op != OpCodes.Stloc) return false;
        return TryLocalIndex(instruction.operand, out index);
    }

    private static bool IsLoadLocal(CodeInstruction instruction, int expected)
    {
        OpCode op = instruction.opcode;
        if (op == OpCodes.Ldloc_0) return expected == 0;
        if (op == OpCodes.Ldloc_1) return expected == 1;
        if (op == OpCodes.Ldloc_2) return expected == 2;
        if (op == OpCodes.Ldloc_3) return expected == 3;
        if (op != OpCodes.Ldloc_S && op != OpCodes.Ldloc) return false;
        return TryLocalIndex(instruction.operand, out int index) && index == expected;
    }

    private static bool TryLocalIndex(object? operand, out int index)
    {
        index = -1;
        if (operand is LocalVariableInfo local)
        {
            index = local.LocalIndex;
            return true;
        }
        if (operand is int intValue)
        {
            index = intValue;
            return true;
        }
        if (operand is byte byteValue)
        {
            index = byteValue;
            return true;
        }
        return false;
    }
}
