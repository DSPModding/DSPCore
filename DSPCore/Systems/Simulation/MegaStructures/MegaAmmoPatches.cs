using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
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

    private struct Demand
    {
        internal bool Drain;
        internal MegaStructureRuntime.AmmoRoute.Launcher? Offer;

        internal void Publish(int[]? needs, int bullet, int count)
        {
            if (Drain && needs is { Length: > 0 }) needs[0] = 0;
            else Offer?.Publish(needs, bullet, count);
        }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(SiloComponent), nameof(SiloComponent.InternalUpdate))]
    private static void Silo(ref SiloComponent __instance, DysonSphere sphere, out Demand __state)
    {
        __state = default;
        if (sphere == null || !MegaStructureRuntime.Silos.Active) return;
        int next = MegaStructureRuntime.Silos.Select(sphere, __instance.planetId, __instance.entityId,
            __instance.bulletId, __instance.bulletCount, out __state.Offer);
        if (__instance.bulletCount == 0) __instance.bulletId = next;
        else __state.Drain = next != __instance.bulletId;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(SiloComponent), nameof(SiloComponent.InternalUpdate))]
    private static void SiloNeeds(ref SiloComponent __instance, Demand __state) =>
        __state.Publish(__instance.needs, __instance.bulletId, __instance.bulletCount);

    [HarmonyPrefix, HarmonyPatch(typeof(EjectorComponent), nameof(EjectorComponent.InternalUpdate))]
    private static void Ejector(ref EjectorComponent __instance, DysonSwarm swarm, out Demand __state)
    {
        __state = default;
        if (swarm?.dysonSphere == null || !MegaStructureRuntime.Ejectors.Active) return;
        int next = MegaStructureRuntime.Ejectors.Select(swarm.dysonSphere, __instance.planetId, __instance.entityId,
            __instance.bulletId, __instance.bulletCount, out __state.Offer);
        if (__instance.bulletCount == 0) __instance.bulletId = next;
        else __state.Drain = next != __instance.bulletId;
    }

    [HarmonyPostfix, HarmonyPatch(typeof(EjectorComponent), nameof(EjectorComponent.InternalUpdate))]
    private static void EjectorNeeds(ref EjectorComponent __instance, Demand __state) =>
        __state.Publish(__instance.needs, __instance.bulletId, __instance.bulletCount);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.InsertInto),
        new[] { typeof(int), typeof(int), typeof(int), typeof(byte), typeof(byte), typeof(byte) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out })]
    private static IEnumerable<CodeInstruction> InsertEntity(IEnumerable<CodeInstruction> instructions) => PatchInsert(instructions);

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.InsertInto),
        new[] { typeof(uint), typeof(int), typeof(int), typeof(byte), typeof(byte), typeof(byte) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out })]
    private static IEnumerable<CodeInstruction> InsertTyped(IEnumerable<CodeInstruction> instructions) => PatchInsert(instructions);

    private static IEnumerable<CodeInstruction> PatchInsert(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        int silos = 0, ejectors = 0;
        for (int i = code.Count - 3; i >= 9; i--)
        {
            if (code[i].opcode != OpCodes.Ldfld || code[i].operand is not FieldInfo field || field.Name != nameof(SiloComponent.bulletId)) continue;
            string helper;
            if (field.DeclaringType == typeof(SiloComponent)) { helper = nameof(SiloNeed); silos++; }
            else if (field.DeclaringType == typeof(EjectorComponent)) { helper = nameof(EjectorNeed); ejectors++; }
            else continue;

            // needs[0] == itemId && factorySystem.pool[index].bulletId == itemId, inside the original lock.
            if (code[i - 9].opcode != OpCodes.Ldc_I4_0 || code[i - 8].opcode != OpCodes.Ldelem_I4 || !code[i - 7].IsLdarg(3) ||
                !Mismatch(code[i - 6]) || !code[i - 5].IsLdarg(0) || code[i - 4].opcode != OpCodes.Ldfld ||
                code[i - 3].opcode != OpCodes.Ldfld || !code[i - 2].IsLdloc() || code[i - 1].opcode != OpCodes.Ldelema ||
                !Equals(code[i - 1].operand, field.DeclaringType) || !code[i + 1].IsLdarg(3) || !Mismatch(code[i + 2]) ||
                !SameTarget(code, code[i - 6], code[i + 2]))
                throw new InvalidOperationException("Unexpected launcher insertion checks for " + field.DeclaringType);

            // Reuse the original component address expression. Keep both branches and all inventory arithmetic.
            var load = new List<CodeInstruction> { new(OpCodes.Ldarg_3), new(OpCodes.Ldarg_S, (byte)4) };
            for (int j = i - 5; j < i; j++) load.Add(new CodeInstruction(code[j].opcode, code[j].operand));
            code[i - 9].opcode = OpCodes.Nop;
            code[i - 8].opcode = OpCodes.Call;
            code[i - 8].operand = AccessTools.Method(typeof(MegaAmmoPatches), helper);
            code.InsertRange(i - 8, load);
        }
        if (silos != 1 || ejectors != 1) throw new InvalidOperationException("Expected one silo and one ejector insertion check.");
        return code;
    }

    private static bool Mismatch(CodeInstruction instruction) =>
        instruction.opcode == OpCodes.Bne_Un || instruction.opcode == OpCodes.Bne_Un_S;

    // Harmony can give each branch its own label even when both jump to the same instruction.
    private static bool SameTarget(List<CodeInstruction> code, CodeInstruction first, CodeInstruction second)
    {
        if (first.operand is not Label a || second.operand is not Label b) return false;
        bool found = false;
        foreach (var instruction in code)
        {
            var labels = instruction.labels;
            if (labels == null || labels.Count == 0) continue;
            bool hasA = labels.Contains(a);
            if (hasA != labels.Contains(b)) return false;
            if (!hasA) continue;
            if (found) return false;
            found = true;
        }
        return found;
    }

    private static int SiloNeed(int[] needs, int item, byte amount, ref SiloComponent silo)
    {
        return MegaStructureRuntime.Silos.PrepareInsert(silo.planetId, silo.entityId, needs, ref silo.bulletId, silo.bulletCount, item, amount);
    }

    private static int EjectorNeed(int[] needs, int item, byte amount, ref EjectorComponent ejector)
    {
        return MegaStructureRuntime.Ejectors.PrepareInsert(ejector.planetId, ejector.entityId, needs, ref ejector.bulletId, ejector.bulletCount, item, amount);
    }
}
