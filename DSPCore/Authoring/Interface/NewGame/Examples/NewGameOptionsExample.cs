using BepInEx;
using DSPCore;

namespace ExampleMod;

[BepInPlugin("example.newgameoptions", "New Game Options Example", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class NewGameOptionsExamplePlugin : BaseUnityPlugin
{
    private ModContext mod = null!;

    private void Awake()
    {
        mod = DspCore.Bind(this, ModKind.Standard);

        mod.NewGameOptions.Toggle(
            "fastStart",
            "快速开局",
            "开局解锁基础科技并补给第一批建材。",
            defaultValue: false);

        mod.OnNewGame(ApplyNewGameOptions);
    }

    private void ApplyNewGameOptions(GameData game)
    {
        if (!mod.NewGameOptions.IsEnabled("fastStart")) return;
        if (game.galaxy == null) return;

        // 回调执行时星系已经生成，可以直接调整初始状态。
        foreach (var planet in game.galaxy.stars)
        {
            if (planet == null) continue;
            // 在这里按需修改星球或玩家初始数据。
        }
    }
}
