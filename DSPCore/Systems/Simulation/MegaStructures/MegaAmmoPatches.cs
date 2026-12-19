using HarmonyLib;

namespace DSPCore;

internal static class MegaAmmoPatches
{
    [HarmonyPrefix, HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.RemoveEntityWithComponents))]
    private static void ForgetAmmo(PlanetFactory __instance, int id)
    {
        if (__instance.planet == null || id <= 0) return;
        MegaStructureRuntime.Silos.Forget(__instance.planet.id, id);
        MegaStructureRuntime.Ejectors.Forget(__instance.planet.id, id);
    }

    // Leave loaded stacks intact and stop refilling them until the old item has drained.
    [HarmonyPrefix, HarmonyPatch(typeof(SiloComponent), nameof(SiloComponent.InternalUpdate))]
    private static void Silo(ref SiloComponent __instance, DysonSphere sphere, out bool __state)
    {
        __state = false;
        if (sphere == null || !MegaStructureRuntime.Silos.Active) return;
        int next = MegaStructureRuntime.Silos.Select(sphere, __instance.planetId, __instance.entityId,
            __instance.bulletId, __instance.bulletCount);
        if (__instance.bulletCount == 0) __instance.bulletId = next;
        else __state = next != __instance.bulletId;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(SiloComponent), nameof(SiloComponent.InternalUpdate))]
    private static void SiloNeeds(ref SiloComponent __instance, bool __state)
    {
        if (__state && __instance.needs is { Length: > 0 }) __instance.needs[0] = 0;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(EjectorComponent), nameof(EjectorComponent.InternalUpdate))]
    private static void Ejector(ref EjectorComponent __instance, DysonSwarm swarm, out bool __state)
    {
        __state = false;
        if (swarm?.dysonSphere == null || !MegaStructureRuntime.Ejectors.Active) return;
        int next = MegaStructureRuntime.Ejectors.Select(swarm.dysonSphere, __instance.planetId, __instance.entityId,
            __instance.bulletId, __instance.bulletCount);
        if (__instance.bulletCount == 0) __instance.bulletId = next;
        else __state = next != __instance.bulletId;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(EjectorComponent), nameof(EjectorComponent.InternalUpdate))]
    private static void EjectorNeeds(ref EjectorComponent __instance, bool __state)
    {
        if (__state && __instance.needs is { Length: > 0 }) __instance.needs[0] = 0;
    }
}
