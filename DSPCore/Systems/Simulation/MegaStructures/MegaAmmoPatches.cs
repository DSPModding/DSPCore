using HarmonyLib;

namespace DSPCore;

internal static class MegaAmmoPatches
{
    private static PrefabDesc? Prefab(int planet, int entity)
    {
        var factory = GameMain.data?.galaxy?.PlanetById(planet)?.factory;
        if (factory == null || (uint)entity >= factory.entityPool.Length) return null;
        int model = factory.entityPool[entity].modelIndex;
        var prefabs = PlanetFactory.PrefabDescByModelIndex;
        return (uint)model < prefabs.Length ? prefabs[model] : null;
    }

    // Leave loaded stacks intact and stop refilling them until the old item has drained.
    [HarmonyPrefix, HarmonyPatch(typeof(SiloComponent), nameof(SiloComponent.InternalUpdate))]
    private static void Silo(ref SiloComponent __instance, DysonSphere sphere, out bool __state)
    {
        __state = false;
        if (sphere == null || !MegaStructureRuntime.Silos.Active) return;
        int next = MegaStructureRuntime.Silos.Resolve(sphere, __instance.entityId,
            Prefab(__instance.planetId, __instance.entityId)?.siloBulletId ?? __instance.bulletId, __instance.planetId);
        if (__instance.bulletCount == 0) __instance.bulletId = next;
        else __state = next != __instance.bulletId;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(SiloComponent), nameof(SiloComponent.InternalUpdate))]
    private static void SiloNeeds(ref SiloComponent __instance, bool __state)
    {
        if (__state) __instance.needs[0] = 0;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(EjectorComponent), nameof(EjectorComponent.InternalUpdate))]
    private static void Ejector(ref EjectorComponent __instance, DysonSwarm swarm, out bool __state)
    {
        __state = false;
        if (swarm?.dysonSphere == null || !MegaStructureRuntime.Ejectors.Active) return;
        int next = MegaStructureRuntime.Ejectors.Resolve(swarm.dysonSphere, __instance.entityId,
            Prefab(__instance.planetId, __instance.entityId)?.ejectorBulletId ?? __instance.bulletId, __instance.planetId);
        if (__instance.bulletCount == 0) __instance.bulletId = next;
        else __state = next != __instance.bulletId;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(EjectorComponent), nameof(EjectorComponent.InternalUpdate))]
    private static void EjectorNeeds(ref EjectorComponent __instance, bool __state)
    {
        if (__state) __instance.needs[0] = 0;
    }
}
