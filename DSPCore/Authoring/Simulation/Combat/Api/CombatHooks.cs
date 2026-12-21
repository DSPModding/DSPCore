using System;

namespace DSPCore;

/// <summary>按模组注册单机和主机的战斗前置处理器，返回 false 时停止后续处理并跳过原版。Registers single-player and host combat prefixes by mod. Returning false stops dispatch and skips vanilla processing.</summary>
public sealed record CombatHooks
{
    internal CombatHooks(string ownerModGuid) => OwnerModGuid = ownerModGuid;

    internal string OwnerModGuid { get; private init; }

    /// <summary>处理通用伤害入口，返回 true 继续。Handles general damage and returns true to continue.</summary>
    public delegate bool DamageHandler(ref SkillSystem system, ref int damage, ref int slice, ref SkillTarget target, ref SkillTarget caster);

    /// <summary>可选的通用伤害入口回调。Optional callback for general damage.</summary>
    public DamageHandler? BeforeDamage { get; set; }

    /// <summary>处理地面本地来源伤害，返回 true 继续。Handles local ground damage and returns true to continue.</summary>
    public delegate bool LocalDamageHandler(ref SkillSystem system, PlanetFactory factory, ref int damage, ref int slice, ref SkillTargetLocal target, ref SkillTargetLocal caster);

    /// <summary>可选的地面本地来源伤害回调。Optional callback for local ground damage.</summary>
    public LocalDamageHandler? BeforeLocalDamage { get; set; }

    /// <summary>处理地面远端来源伤害，返回 true 继续。Handles remote ground damage and returns true to continue.</summary>
    public delegate bool RemoteDamageHandler(ref SkillSystem system, PlanetFactory factory, ref int damage, ref int slice, ref SkillTargetLocal target, ref SkillTarget caster);

    /// <summary>可选的地面远端来源伤害回调。Optional callback for remote ground damage.</summary>
    public RemoteDamageHandler? BeforeRemoteDamage { get; set; }

    /// <summary>处理生命值归零，返回 true 继续。Handles zero HP and returns true to continue.</summary>
    public delegate bool ZeroHpHandler(ref CombatStat stat, GameData gameData, SkillSystem skillSystem);

    /// <summary>可选的生命值归零回调。Optional callback for zero HP.</summary>
    public ZeroHpHandler? BeforeZeroHp { get; set; }

    /// <summary>处理游戏炮塔装填，返回 true 继续。Handles in-game turret reloads and returns true to continue.</summary>
    public delegate bool LoadAmmoHandler(ref TurretComponent turret, ref int[] consumeRegister);

    /// <summary>可选的游戏炮塔装填回调。Optional callback for in-game turret reloads.</summary>
    public LoadAmmoHandler? BeforeLoadAmmo { get; set; }

    internal static volatile CombatHooks[] Snapshot = Array.Empty<CombatHooks>();
    internal static Action? Install;
    private static readonly object Gate = new();

    internal static void OnFirstRegistration(Action install)
    {
        lock (Gate)
        {
            Install = install;
            if (Snapshot.Length == 0) return;
            Install = null;
        }
        InstallPatches(install);
    }

    private static void InstallPatches(Action install)
    {
        try { install(); }
        catch
        {
            lock (Gate) Install ??= install;
            throw;
        }
    }

    /// <summary>在主线程登记，重复登记同一 GUID 时原位替换整组回调。Registers on the main thread and replaces the entire group in place for the same GUID.</summary>
    internal static IDisposable Register(CombatHooks hooks)
    {
        if (hooks == null || string.IsNullOrWhiteSpace(hooks.OwnerModGuid)) throw new ArgumentException("A mod GUID is required.", nameof(hooks));
        if (hooks.BeforeDamage == null && hooks.BeforeLocalDamage == null && hooks.BeforeRemoteDamage == null &&
            hooks.BeforeZeroHp == null && hooks.BeforeLoadAmmo == null)
        {
            Remove(hooks.OwnerModGuid);
            return new SimulationSubscription(null);
        }

        var owner = hooks.OwnerModGuid.Trim();
        var registration = hooks with { OwnerModGuid = owner };
        Action? install;
        lock (Gate)
        {
            var current = Snapshot;
            int index = Array.FindIndex(current, h => h.OwnerModGuid == owner);
            var next = new CombatHooks[current.Length + (index < 0 ? 1 : 0)];
            Array.Copy(current, next, current.Length);
            next[index < 0 ? current.Length : index] = registration;
            Snapshot = next;
            install = Install;
            Install = null;
        }
        if (install != null) InstallPatches(install);
        return new SimulationSubscription(() =>
        {
            lock (Gate) Snapshot = Array.FindAll(Snapshot, h => !ReferenceEquals(h, registration));
        });
    }

    /// <summary>在主线程移除该模组的所有战斗回调。Removes all combat callbacks for a mod on the main thread.</summary>
    internal static void Remove(string ownerModGuid)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) return;
        var owner = ownerModGuid.Trim();
        lock (Gate) Snapshot = Array.FindAll(Snapshot, h => h.OwnerModGuid != owner);
    }
}
