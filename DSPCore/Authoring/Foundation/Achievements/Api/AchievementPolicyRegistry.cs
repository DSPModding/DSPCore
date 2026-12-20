using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 分别汇总原版成就和竞争性上传限制。
/// Aggregates vanilla achievement and competitive upload restrictions independently.
/// </summary>
public sealed class AchievementPolicyRegistry
{
    private readonly Dictionary<string, bool> declarations = new(StringComparer.Ordinal);
    private volatile bool blockCompetitiveUpload;
    private readonly SortedDictionary<string, string> vanillaBlocks = new(StringComparer.Ordinal);
    private volatile string vanillaBlockReason = string.Empty;

    /// <summary>列出禁用原版成就的模组及原因，启用时为空。Lists blocking mods and reasons, or an empty string when vanilla achievements are enabled.</summary>
    public string VanillaAchievementBlockReason => vanillaBlockReason;

    internal void SetVanillaAchievementsEnabled(ModContext mod, bool enabled, string? reason)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        lock (vanillaBlocks)
        {
            if (enabled)
            {
                if (!vanillaBlocks.Remove(mod.Guid)) return;
            }
            else
            {
                string message = string.IsNullOrWhiteSpace(reason) ? "模组禁用了原版成就 / Vanilla achievements disabled by mod" : reason!.Trim();
                if (vanillaBlocks.TryGetValue(mod.Guid, out var old) && old == message) return;
                vanillaBlocks[mod.Guid] = message;
            }

            vanillaBlockReason = string.Join("\n", vanillaBlocks.Select(pair => pair.Key + ": " + pair.Value));
        }
    }

    internal string GetDisabledReason(bool isVanilla, bool unlocked) =>
        isVanilla && !unlocked ? vanillaBlockReason : string.Empty;

    /// <summary>
    /// 声明一个模组是否要求阻止竞争性上传。
    /// Declares whether a mod requests competitive uploads to be blocked.
    /// </summary>
    /// <param name="declaration">成就策略声明。Achievement policy declaration.</param>
    public void Declare(AchievementPolicyDeclaration declaration)
    {
        if (string.IsNullOrWhiteSpace(declaration.ModGuid))
        {
            throw new ArgumentException("Mod GUID cannot be empty.", nameof(declaration));
        }

        declarations[declaration.ModGuid] = declaration.DisableAchievements;
        var blocked = false;
        foreach (var value in declarations.Values)
        {
            if (value)
            {
                blocked = true;
                break;
            }
        }

        blockCompetitiveUpload = blocked;
    }

    /// <summary>
    /// 声明一个模组是否要求阻止竞争性上传。
    /// Declares whether a mod requests competitive uploads to be blocked.
    /// </summary>
    /// <param name="modGuid">模组 GUID。Mod GUID.</param>
    /// <param name="disableAchievements">兼容参数：是否阻止竞争性上传。Compatibility parameter: whether competitive uploads should be blocked.</param>
    public void Declare(string modGuid, bool disableAchievements)
    {
        Declare(new AchievementPolicyDeclaration(modGuid, disableAchievements));
    }

    /// <summary>
    /// 声明一个模组是否要求阻止 Milky Way 和排行榜上传。
    /// Declares whether a mod requests Milky Way and leaderboard uploads to be blocked.
    /// </summary>
    /// <param name="modGuid">模组 GUID。Mod GUID.</param>
    /// <param name="blockUpload">是否阻止上传。Whether uploads should be blocked.</param>
    public void BlockCompetitiveUpload(string modGuid, bool blockUpload = true)
    {
        Declare(modGuid, blockUpload);
    }

    /// <summary>
    /// 获取最终是否应阻止 Milky Way 和排行榜上传。
    /// Gets whether Milky Way and leaderboard uploads should be blocked in the final aggregated policy.
    /// </summary>
    /// <returns>任意模组声明阻止上传时返回 true。Returns true when any mod declares upload blocking.</returns>
    public bool ShouldBlockCompetitiveUpload()
    {
        return blockCompetitiveUpload;
    }

    /// <summary>
    /// 获取兼容旧入口的阻断状态。
    /// Gets the compatibility blocking state for the old entry point.
    /// </summary>
    /// <returns>兼容返回：任意模组声明阻止上传时返回 true。Compatibility return: true when any mod declares upload blocking.</returns>
    public bool ShouldDisableAchievements()
    {
        return ShouldBlockCompetitiveUpload();
    }

    /// <summary>
    /// 获取是否应屏蔽原版异常检查，让本地成就保持可用。
    /// Gets whether vanilla abnormality checks should be blocked so local achievements stay available.
    /// </summary>
    /// <returns>总是返回 true，让本地成就保持可用。Always returns true so local achievements stay available.</returns>
    public bool ShouldBlockAbnormalityChecks()
    {
        return true;
    }

    /// <summary>
    /// 获取是否应阻止原版本地成就解锁和进度写入。
    /// Gets whether vanilla local unlocks and progress writes are blocked.
    /// </summary>
    public bool ShouldBlockAchievementAccess()
    {
        return vanillaBlockReason.Length != 0;
    }

    /// <summary>
    /// 获取是否应阻止 Milky Way 和排行榜上传。
    /// Gets whether Milky Way and leaderboard uploads should be blocked.
    /// </summary>
    /// <returns>需要阻止上传时返回 true。Returns true when uploads should be blocked.</returns>
    public bool ShouldBlockLeaderboardUpload()
    {
        return ShouldBlockCompetitiveUpload();
    }

    /// <summary>
    /// 获取是否应阻止原版平台成就写入。
    /// Gets whether vanilla platform achievement writes are blocked.
    /// </summary>
    public bool ShouldBlockPlatformMetadata()
    {
        return ShouldBlockAchievementAccess();
    }

    /// <summary>
    /// 获取所有成就策略声明。
    /// Gets all achievement policy declarations.
    /// </summary>
    /// <returns>声明快照。Snapshot of declarations.</returns>
    public IReadOnlyCollection<AchievementPolicyDeclaration> GetDeclarations()
    {
        return declarations
            .Select(item => new AchievementPolicyDeclaration(item.Key, item.Value))
            .ToArray();
    }
}
