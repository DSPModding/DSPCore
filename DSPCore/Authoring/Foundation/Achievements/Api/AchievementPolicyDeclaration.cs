namespace DSPCore;

/// <summary>
/// 描述一个模组的成就上传策略声明。
/// Describes one mod's achievement upload-policy declaration.
/// </summary>
internal sealed record AchievementPolicyDeclaration
{
    internal AchievementPolicyDeclaration(string ModGuid, bool BlockCompetitiveUpload)
    {
        this.ModGuid = ModGuid;
        this.BlockCompetitiveUpload = BlockCompetitiveUpload;
    }

    /// <summary>模组 GUID。Mod GUID.</summary>
    public string ModGuid { get; }

    /// <summary>是否阻止竞争性上传。Whether competitive uploads are blocked.</summary>
    public bool BlockCompetitiveUpload { get; }
}
