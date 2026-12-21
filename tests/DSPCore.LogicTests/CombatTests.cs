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
            int damage = 7, slice = 2;
            SkillTarget target = default, caster = default;
            bool Invoke() => CombatPatches.DamageObject(ref system, ref damage, ref slice, ref target, ref caster);
            static bool Add(ref SkillSystem system, ref int damage, ref int slice, ref SkillTarget target, ref SkillTarget caster)
            {
                damage += slice;
                return true;
            }
            static bool Cancel(ref SkillSystem system, ref int damage, ref int slice, ref SkillTarget target, ref SkillTarget caster) => false;
            try
            {
                int installed = 0;
                CombatHooks.Install = () => installed++;
                CombatHooks.Register(new("empty"));
                Equal(0, installed, "empty registration must not install hot patches");
                CombatHooks.Register(new(" first ") { BeforeDamage = Cancel });
                Equal(1, installed, "first actual handler installs once");
                CombatHooks.Register(new("second") { BeforeDamage = Add });
                False(Invoke(), "veto skips later callbacks");
                Equal(7, damage, "cancelled before second callback");
                CombatHooks.Register(new("first") { BeforeDamage = Amplify });
                static bool Amplify(ref SkillSystem system, ref int damage, ref int slice, ref SkillTarget target, ref SkillTarget caster)
                {
                    damage *= 3;
                    slice++;
                    return true;
                }
                True(Invoke(), "replace by owner");
                Equal(24, damage, "replacement keeps first position and passes the changed slice to the second mod");
                Equal(3, slice, "vanilla receives the modified slice");
                CombatHooks.Register(new(" first "));
                Equal(1, CombatHooks.Snapshot.Length, "empty group removes only its normalized owner");
                long start = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 10000; i++) Invoke();
                Equal(0L, GC.GetAllocatedBytesForCurrentThread() - start, "combat dispatch allocation");
                Multiplayer.NotifySessionChanged(new(true, false, true, 2, [1, 2]));
                True(Invoke(), "client runs vanilla");
                Equal(30024, damage, "client skipped callbacks");
                Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
                True(Invoke(), "offline dispatch resumes");
                Equal(30027, damage, "only the surviving mod runs after disconnect");
                CombatHooks.Remove("second");
                True(Invoke(), "vanilla resumes after last removal");
                Equal(30027, damage, "removed handlers cannot affect damage");
            }
            finally
            {
                CombatHooks.Remove("first");
                CombatHooks.Remove("second");
                CombatHooks.Remove("empty");
                CombatHooks.Install = null;
                Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            }
        }
    }
}
