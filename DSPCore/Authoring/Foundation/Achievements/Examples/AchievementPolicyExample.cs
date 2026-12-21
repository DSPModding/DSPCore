using DSPCore;

namespace ExampleMod;

internal static class AchievementPolicyExample
{
    internal static ModContext Bind(BepInEx.BaseUnityPlugin plugin) =>
        DspCore.Bind(plugin, ModKind.Standard, b => b.BlockCompetitiveUpload());

    // 仅在设置发生变化时调用。Call only when settings change.
    internal static void Apply(ModContext mod, bool freeBuild, bool blockScores)
    {
        mod.SetVanillaAchievementsEnabled(!freeBuild, "免费建造已开启 / Free construction is enabled");
        mod.SetCompetitiveUploadBlocked(blockScores);
    }
}
