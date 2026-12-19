using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal static class ModelCapacityPatches
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(PrefabDesc), nameof(PrefabDesc.Free))]
    private static void FreeClone(PrefabDesc __instance) => ModelRuntime.DetachBorrowedResources(__instance);

    // 原版按数量加 64 分配，实际写入用模型 ID。只调整这一种数组长度表达式。
    [HarmonyTranspiler]
    [HarmonyPatch(typeof(ModelProtoSet), nameof(ModelProtoSet.OnAfterDeserialize))]
    private static IEnumerable<CodeInstruction> Models(IEnumerable<CodeInstruction> instructions) => Resize(instructions);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.InitPrefabDescArray))]
    private static IEnumerable<CodeInstruction> Planet(IEnumerable<CodeInstruction> instructions) => Resize(instructions);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(SpaceSector), nameof(SpaceSector.InitPrefabDescArray))]
    private static IEnumerable<CodeInstruction> Space(IEnumerable<CodeInstruction> instructions) => Resize(instructions);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(SkillSystem), MethodType.Constructor, typeof(SpaceSector))]
    private static IEnumerable<CodeInstruction> Skills(IEnumerable<CodeInstruction> instructions) => Resize(instructions, 10);

    private static IEnumerable<CodeInstruction> Resize(IEnumerable<CodeInstruction> instructions, int expected = 1)
    {
        int matches = 0;
        var capacity = AccessTools.Method(typeof(ModelCapacityPatches), nameof(EnsureCapacity));
        CodeInstruction? previous = null;
        CodeInstruction? beforePrevious = null;
        foreach (var instruction in instructions)
        {
            if (instruction.opcode == OpCodes.Newarr && previous?.opcode == OpCodes.Add && beforePrevious?.LoadsConstant(64) == true)
            {
                matches++;
                var call = new CodeInstruction(OpCodes.Call, capacity);
                call.labels.AddRange(instruction.labels);
                instruction.labels.Clear();
                yield return call;
            }
            yield return instruction;
            beforePrevious = previous;
            previous = instruction;
        }
        if (matches != expected) throw new InvalidOperationException($"Expected {expected} model array allocations, found {matches}.");
    }

    private static int EnsureCapacity(int size) => Math.Max(size, ModelProto.MAX_ARRAY_SIZE);

    [HarmonyPostfix]
    [HarmonyPatch(typeof(ModelProto), nameof(ModelProto.InitMaxModelIndex))]
    private static void IncludeUnsortedModels()
    {
        foreach (var model in LDB.models.dataArray)
            if (model != null && model.ID > ModelProto.maxModelIndex) ModelProto.maxModelIndex = model.ID;
    }
}
