using DSPCore;

namespace ExampleMod;

internal static class AchievementPolicyExample
{
    // 在 Awake 绑定后和设置变更时调用。Call after binding in Awake and when settings change.
    internal static void Apply(ModContext mod, bool freeBuild, bool blockScores)
    {
        mod.SetVanillaAchievementsEnabled(!freeBuild, "免费建造已开启 / Free construction is enabled");
        mod.BlockCompetitiveUpload(blockScores);
    }
}
