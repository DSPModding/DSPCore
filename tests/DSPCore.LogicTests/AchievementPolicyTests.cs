namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void AchievementPolicyTests()
    {
        var a = DspCore.Bind("achievement.a", ModKind.Standard);
        var b = DspCore.Bind("achievement.b", ModKind.Standard);
        var policy = DspCore.Achievements;
        var vanilla = new VanillaAchievementIndex();
        vanilla.Add(500, "platform", "stat", "xgp");
        vanilla.Add(501, "", null, " ");
        True(vanilla.Contains(500) && !vanilla.Contains(1), "snapshot membership, not numeric range");
        True(vanilla.ContainsPlatform("platform") && vanilla.ContainsPlatform("stat"), "direct unlock and stat sync");
        True(vanilla.ContainsXgp("xgp") && !vanilla.ContainsXgp("platform") && !vanilla.ContainsPlatform("xgp"), "separate XGP namespace");
        True(!vanilla.ContainsPlatform("") && !vanilla.ContainsXgp(" "), "missing identifiers cannot claim custom writes");
        void Check(bool blocked, bool uploads)
        {
            Equal(blocked, policy.ShouldBlockAchievementAccess(), "local vanilla writes");
            Equal(blocked, policy.ShouldBlockPlatformMetadata(), "platform vanilla writes");
            Equal(uploads, policy.ShouldBlockLeaderboardUpload(), "independent leaderboard policy");
            True(policy.ShouldBlockAbnormalityChecks(), "abnormality policy unchanged");
        }

        Check(false, false);
        a.SetVanillaAchievementsEnabled(true);
        b.SetVanillaAchievementsEnabled(false, "old");
        a.SetVanillaAchievementsEnabled(true);
        Check(true, false);
        foreach (var (first, last) in new[] { (a, b), (b, a) })
        {
            first.SetCompetitiveUploadBlocked(true);
            last.SetCompetitiveUploadBlocked(true);
            first.SetCompetitiveUploadBlocked(false);
            first.SetCompetitiveUploadBlocked(false);
            Check(true, true);
            last.SetCompetitiveUploadBlocked(false);
            Check(true, false);
        }
        a.SetCompetitiveUploadBlocked(true);
        b.SetVanillaAchievementsEnabled(false, "sandbox");
        a.SetVanillaAchievementsEnabled(false, "balance");
        Check(true, true);
        var reason = policy.VanillaAchievementBlockReason;
        True(reason.Contains("achievement.a: balance") && reason.Contains("achievement.b: sandbox") && !reason.Contains("old"), "both current reasons and sources");
        Equal(reason, policy.GetDisabledReason(isVanilla: true, unlocked: false), "locked vanilla row");
        Equal("", policy.GetDisabledReason(isVanilla: false, unlocked: false), "custom row unaffected");
        Equal("", policy.GetDisabledReason(isVanilla: true, unlocked: true), "earned row preserved");
        b.SetVanillaAchievementsEnabled(true);
        b.SetVanillaAchievementsEnabled(true);
        Check(true, true);
        Equal("achievement.a: balance", policy.VanillaAchievementBlockReason, "only the owner's reason removed");
        a.SetVanillaAchievementsEnabled(true);
        Check(false, true);
        Equal("", policy.VanillaAchievementBlockReason, "last withdrawal restores UI");
        b.SetVanillaAchievementsEnabled(false, "  ");
        b.SetCompetitiveUploadBlocked(true);
        a.SetCompetitiveUploadBlocked(false);
        Check(true, true);
        b.SetCompetitiveUploadBlocked(false);
        Check(true, false);
        True(policy.VanillaAchievementBlockReason.StartsWith("achievement.b: ") && policy.VanillaAchievementBlockReason.Trim().Length > "achievement.b:".Length, "blank reason has fallback");
        b.SetVanillaAchievementsEnabled(true);
        Check(false, false);
        Equal("", policy.GetDisabledReason(isVanilla: true, unlocked: false), "the previously locked row is usable again");
    }
}
