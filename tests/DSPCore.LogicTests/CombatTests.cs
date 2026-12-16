using System;

public struct SkillTarget { }
public struct SkillTargetLocal { }
public struct CombatStat { public void HandleZeroHp() { } }
public struct TurretComponent { public void LoadAmmo() { } }
public sealed class SkillSystem
{
    public void DamageObject() { }
    public void DamageGroundObjectByLocalCaster() { }
    public void DamageGroundObjectByRemoteCaster() { }
}

namespace DSPCore.LogicTests
{
    internal static partial class Program
    {
        private static void CombatCallbacks()
        {
            var system = new SkillSystem();
            int damage = 0, slice = 0;
            SkillTarget target = default, caster = default;
            bool Invoke() => CombatPatches.DamageObject(ref system, ref damage, ref slice, ref target, ref caster);
            static bool Add(ref SkillSystem system, ref int damage, ref int slice, ref SkillTarget target, ref SkillTarget caster)
            {
                damage++;
                return true;
            }
            static bool Cancel(ref SkillSystem system, ref int damage, ref int slice, ref SkillTarget target, ref SkillTarget caster) => false;
            try
            {
                CombatHooks.Register(new("first") { BeforeDamage = Cancel });
                CombatHooks.Register(new("second") { BeforeDamage = Add });
                False(Invoke(), "veto skips later callbacks");
                Equal(0, damage, "cancelled before second callback");
                CombatHooks.Register(new("first") { BeforeDamage = Add });
                True(Invoke(), "replace by owner");
                Equal(2, damage, "changes compose");
                CombatHooks.Remove("first");
                long start = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 10000; i++) Invoke();
                Equal(0L, GC.GetAllocatedBytesForCurrentThread() - start, "combat dispatch allocation");
                Multiplayer.NotifySessionChanged(new(true, false, true, 2, [1, 2]));
                True(Invoke(), "client runs vanilla");
                Equal(10002, damage, "client skipped callbacks");
            }
            finally
            {
                CombatHooks.Remove("first");
                CombatHooks.Remove("second");
                Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            }
        }
    }
}
