using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal static class VirtualStatsPatches
{
    [HarmonyPrefix, HarmonyPatch(typeof(GameLogic), nameof(GameLogic.LogicFrame))]
    private static void BeginFrame(out bool __state)
    {
        VirtualStatsRuntime.BeginTick();
        __state = true;
    }

    [HarmonyFinalizer, HarmonyPatch(typeof(GameLogic), nameof(GameLogic.LogicFrame))]
    private static void EndFrame(bool __state)
    {
        if (__state) VirtualStatsRuntime.EndTick();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(GameStatData), nameof(GameStatData.Init))]
    private static void Init(GameStatData __instance) => VirtualStatsRuntime.Attach(__instance);

    [HarmonyPrefix, HarmonyPatch(typeof(GameStatData), nameof(GameStatData.Free))]
    private static void Free(GameStatData __instance)
    {
        if (!ReferenceEquals(__instance, VirtualStatsRuntime.Owner)) return;
        VirtualStatsRuntime.Detach(__instance);
        VirtualStatsView.Clear();
    }

    // Production iterates the dense factory count. Expand the work range before vanilla partitions it.
    [HarmonyPatch]
    internal static class Production
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ProductionStatistics), nameof(ProductionStatistics.PrepareTick));
            yield return AccessTools.Method(typeof(ProductionStatistics), nameof(ProductionStatistics.PrepareTick_Parallel));
            yield return AccessTools.Method(typeof(ProductionStatistics), nameof(ProductionStatistics.GameTick));
            yield return AccessTools.Method(typeof(ProductionStatistics), nameof(ProductionStatistics.GameTick_Parallel));
        }

        internal static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int counts = 0, reads = 0;
            var field = AccessTools.Field(typeof(GameData), nameof(GameData.factoryCount));
            foreach (var i in instructions)
            {
                if (i.LoadsField(field))
                {
                    counts++;
                    i.opcode = OpCodes.Call;
                    i.operand = AccessTools.Method(typeof(VirtualStatsPatches), nameof(Count));
                }
                if (i.opcode == OpCodes.Ldelem_Ref)
                {
                    reads++;
                    yield return CodeInstruction.Call(typeof(VirtualStatsRuntime), nameof(VirtualStatsRuntime.Physical)).MoveLabelsFrom(i);
                }
                yield return i;
            }
            if (counts != 1 || (reads != 1 && reads != 3)) throw new InvalidOperationException("Unexpected production statistics loop");
        }
    }

    internal static int Count(GameData data) => ReferenceEquals(data, VirtualStatsRuntime.Owner?.gameData)
        ? data.factoryCount + VirtualStatsRuntime.Active.Count : data.factoryCount;

    // Traffic simulation already traverses the full pool. Only the vanilla export needs its original length.
    [HarmonyTranspiler, HarmonyPatch(typeof(TrafficStatistics), nameof(TrafficStatistics.Export))]
    private static IEnumerable<CodeInstruction> Traffic(IEnumerable<CodeInstruction> instructions)
    {
        bool pool = false;
        int hits = 0;
        var field = AccessTools.Field(typeof(TrafficStatistics), nameof(TrafficStatistics.factoryTrafficPool));
        foreach (var i in instructions)
        {
            if (pool && i.opcode == OpCodes.Ldlen)
            {
                i.opcode = OpCodes.Call;
                i.operand = AccessTools.Method(typeof(VirtualStatsRuntime), nameof(VirtualStatsRuntime.ExportLength));
                hits++;
            }
            pool = i.LoadsField(field);
            yield return i;
        }
        if (hits != 1) throw new InvalidOperationException("Unexpected traffic export length");
    }
}
