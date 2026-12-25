using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal static class MegaEnergyPatches
{
    [HarmonyPostfix, HarmonyPatch(typeof(DysonSphere), nameof(DysonSphere.DrawModel))]
    private static void Draw(DysonSphere __instance)
    {
        if (DSPGame.IsMenuDemo || GameCamera.sceneIndex == 2 ||
            (DysonSphere.renderPlace == ERenderPlace.Starmap && UIStarmap.isChangingToMilkyWay)) return;
        MegaStructureRuntime.Draw(__instance);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(DysonSphere), nameof(DysonSphere.BeforeGameTick))]
    private static void Before(DysonSphere __instance)
    {
        if (DSPGame.IsMenuDemo) return;
        var type = MegaStructureRuntime.ForSphere(__instance);
        try { type.OnBeforeGameTick?.Invoke(__instance); }
        catch (Exception ex) { DspCore.Errors.ReportException(type.OwnerModGuid, ex); }
        MegaStructures.BeforeGameTick(__instance);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(DysonSphere), nameof(DysonSphere.GameTick))]
    private static void Tick(DysonSphere __instance, long gameTick)
    {
        if (DSPGame.IsMenuDemo) return;
        var type = MegaStructureRuntime.ForSphere(__instance);
        try { type.OnGameTick?.Invoke(__instance, gameTick); }
        catch (Exception ex) { DspCore.Errors.ReportException(type.OwnerModGuid, ex); }
        MegaStructures.GameTick(__instance, gameTick);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(SpaceSector), nameof(SpaceSector.GameTick))]
    private static void Galaxy(long time)
    {
        if (DSPGame.IsMenuDemo) return;
        MegaStructureSync.ApplyPending();
        foreach (var type in MegaStructures.Ordered)
        {
            try { type.OnGalaxyTick?.Invoke(time); }
            catch (Exception ex) { DspCore.Errors.ReportException(type.OwnerModGuid, ex); }
        }
        MegaStructures.GalaxyTick(time);
    }

    // Keep the swarm simulation intact. Only its contribution to generation and the hive ratio changes.
    [HarmonyTranspiler, HarmonyPatch(typeof(DysonSphere), nameof(DysonSphere.BeforeGameTick))]
    private static IEnumerable<CodeInstruction> Generation(IEnumerable<CodeInstruction> instructions)
    {
        var getter = AccessTools.PropertyGetter(typeof(DysonSwarm), nameof(DysonSwarm.energyGenCurrentTick));
        int hits = 0;
        foreach (var i in instructions)
        {
            yield return i;
            if (!i.Calls(getter)) continue;
            hits++;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return CodeInstruction.Call(typeof(MegaEnergyPatches), nameof(Contribution));
        }
        if (hits != 1) throw new InvalidOperationException("Unexpected swarm generation sites");
    }

    private static long Contribution(long raw, DysonSphere sphere) => MegaStructureRuntime.At(sphere.starData.index).CountSwarmEnergy ? raw : 0;
    private static long Swarm(DysonSphere sphere) => Contribution(sphere.energyGenCurrentTick_Swarm, sphere);

    [HarmonyTranspiler, HarmonyPatch(typeof(UIDEPowerDesc), nameof(UIDEPowerDesc.UpdateUI))]
    private static IEnumerable<CodeInstruction> Display(IEnumerable<CodeInstruction> instructions) => Breakdown(instructions);

    [HarmonyTranspiler, HarmonyPatch(typeof(DysonSphere), nameof(DysonSphere.energyDFHivesDebuffCoef), MethodType.Getter)]
    private static IEnumerable<CodeInstruction> Breakdown(IEnumerable<CodeInstruction> instructions)
    {
        var getter = AccessTools.PropertyGetter(typeof(DysonSphere), nameof(DysonSphere.energyGenCurrentTick_Swarm));
        foreach (var i in instructions)
        {
            if (i.Calls(getter)) { i.opcode = OpCodes.Call; i.operand = AccessTools.Method(typeof(MegaEnergyPatches), nameof(Swarm)); }
            yield return i;
        }
    }
}
