using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者侧成就策略入口。
/// Author-facing achievement policy entry point.
/// </summary>
public static class Achievements
{
    /// <summary>同时控制原版本地和平台成就，启用仅撤销本模组的限制。Controls local and platform vanilla achievements together, with enabling withdrawing only this mod's restriction.</summary>
    /// <param name="mod">绑定的模组。The bound mod.</param>
    /// <param name="enabled">是否允许原版成就。Whether this mod allows vanilla achievements.</param>
    /// <param name="reason">禁用时向玩家显示的原因。Reason shown to players when disabled.</param>
    public static ModContext SetVanillaAchievementsEnabled(this ModContext mod, bool enabled, string? reason = null)
    {
        DspCore.Achievements.SetVanillaAchievementsEnabled(mod, enabled, reason);
        return mod;
    }

    /// <summary>仅阻止竞争性上传，传入 false 可撤销当前模组的请求。Blocks competitive uploads only, passing false withdraws this mod's request.</summary>
    public static ModContext SetCompetitiveUploadBlocked(this ModContext mod, bool block = true)
    {
        DspCore.Achievements.BlockCompetitiveUpload((mod ?? throw new ArgumentNullException(nameof(mod))).Guid, block);
        return mod;
    }

    /// <summary>
    /// 获取最终是否应阻止 Milky Way 和排行榜上传。
    /// Gets whether Milky Way and leaderboard uploads should be blocked in the final aggregated policy.
    /// </summary>
    /// <returns>任意模组声明阻止上传时返回 true。Returns true when any mod declares upload blocking.</returns>
    public static bool ShouldBlockCompetitiveUpload()
    {
        return DspCore.Achievements.ShouldBlockCompetitiveUpload();
    }

    /// <summary>
    /// 获取所有成就策略声明。
    /// Gets all achievement policy declarations.
    /// </summary>
    /// <returns>声明快照。Snapshot of declarations.</returns>
    internal static IReadOnlyCollection<AchievementPolicyDeclaration> GetDeclarations()
    {
        return DspCore.Achievements.GetDeclarations();
    }
}
