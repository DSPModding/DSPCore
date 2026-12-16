using System;
using HarmonyLib;

namespace DSPCore;

internal static class CombatPatches
{
    [HarmonyPrefix, HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.DamageObject))]
    internal static bool DamageObject(ref SkillSystem __instance, ref int damage, ref int slice, ref SkillTarget target, ref SkillTarget caster)
    {
        if (Multiplayer.IsClient) return true;
        foreach (var hooks in CombatHooks.Snapshot)
        {
            if (hooks.BeforeDamage == null) continue;
            try
            {
                if (!hooks.BeforeDamage(ref __instance, ref damage, ref slice, ref target, ref caster)) return false;
            }
            catch (Exception ex) { DspCore.Errors.ReportException(hooks.OwnerModGuid, ex); }
        }
        return true;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.DamageGroundObjectByLocalCaster))]
    internal static bool DamageGroundObjectByLocalCaster(ref SkillSystem __instance, PlanetFactory factory, ref int damage, ref int slice, ref SkillTargetLocal target, ref SkillTargetLocal caster)
    {
        if (Multiplayer.IsClient) return true;
        foreach (var hooks in CombatHooks.Snapshot)
        {
            if (hooks.BeforeLocalDamage == null) continue;
            try
            {
                if (!hooks.BeforeLocalDamage(ref __instance, factory, ref damage, ref slice, ref target, ref caster)) return false;
            }
            catch (Exception ex) { DspCore.Errors.ReportException(hooks.OwnerModGuid, ex); }
        }
        return true;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(SkillSystem), nameof(SkillSystem.DamageGroundObjectByRemoteCaster))]
    internal static bool DamageGroundObjectByRemoteCaster(ref SkillSystem __instance, PlanetFactory factory, ref int damage, ref int slice, ref SkillTargetLocal target, ref SkillTarget caster)
    {
        if (Multiplayer.IsClient) return true;
        foreach (var hooks in CombatHooks.Snapshot)
        {
            if (hooks.BeforeRemoteDamage == null) continue;
            try
            {
                if (!hooks.BeforeRemoteDamage(ref __instance, factory, ref damage, ref slice, ref target, ref caster)) return false;
            }
            catch (Exception ex) { DspCore.Errors.ReportException(hooks.OwnerModGuid, ex); }
        }
        return true;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(CombatStat), nameof(CombatStat.HandleZeroHp))]
    internal static bool HandleZeroHp(ref CombatStat __instance, GameData gameData, SkillSystem skillSystem)
    {
        if (Multiplayer.IsClient) return true;
        foreach (var hooks in CombatHooks.Snapshot)
        {
            if (hooks.BeforeZeroHp == null) continue;
            try
            {
                if (!hooks.BeforeZeroHp(ref __instance, gameData, skillSystem)) return false;
            }
            catch (Exception ex) { DspCore.Errors.ReportException(hooks.OwnerModGuid, ex); }
        }
        return true;
    }

    [HarmonyPrefix, HarmonyPatch(typeof(TurretComponent), nameof(TurretComponent.LoadAmmo))]
    internal static bool LoadAmmo(ref TurretComponent __instance, ref int[] consumeRegister)
    {
        if (Multiplayer.IsClient) return true;
        foreach (var hooks in CombatHooks.Snapshot)
        {
            if (hooks.BeforeLoadAmmo == null) continue;
            try
            {
                if (!hooks.BeforeLoadAmmo(ref __instance, ref consumeRegister)) return false;
            }
            catch (Exception ex) { DspCore.Errors.ReportException(hooks.OwnerModGuid, ex); }
        }
        return true;
    }
}
