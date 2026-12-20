using System;

namespace DSPCore;

/// <summary>管理绑定模组的战斗回调。Manages combat callbacks for the bound mod.</summary>
public static class ModContextCombat
{
    /// <summary>替换本模组整组战斗回调，全空时移除。Replaces this mod's callbacks or removes them when all are null.</summary>
    public static void RegisterCombatHooks(this ModContext mod, CombatHooks.DamageHandler? beforeDamage = null,
        CombatHooks.LocalDamageHandler? beforeLocalDamage = null, CombatHooks.RemoteDamageHandler? beforeRemoteDamage = null,
        CombatHooks.ZeroHpHandler? beforeZeroHp = null, CombatHooks.LoadAmmoHandler? beforeLoadAmmo = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        CombatHooks.Register(new CombatHooks(mod.Guid)
        {
            BeforeDamage = beforeDamage,
            BeforeLocalDamage = beforeLocalDamage,
            BeforeRemoteDamage = beforeRemoteDamage,
            BeforeZeroHp = beforeZeroHp,
            BeforeLoadAmmo = beforeLoadAmmo
        });
    }

    /// <summary>移除本模组的战斗回调。Removes this mod's combat callbacks.</summary>
    public static void RemoveCombatHooks(this ModContext mod) =>
        CombatHooks.Remove(mod?.Guid ?? throw new ArgumentNullException(nameof(mod)));
}
