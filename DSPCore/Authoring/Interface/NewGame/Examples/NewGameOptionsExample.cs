using System;
using BepInEx;
using DSPCore;

namespace ExampleMod;

[BepInPlugin("example.newgameoptions", "New Game Options Example", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class NewGameOptionsExamplePlugin : BaseUnityPlugin
{
    private enum Difficulty { Standard, Hard }
    private NewGameSelection<Difficulty> difficulty = null!;
    private NewGameSelection<int> supplies = null!;
    private NewGameSelection<float> scale = null!;
    private NewGameSelection<bool> fastStart = null!;
    private IDisposable? rememberFastStart;
    private IDisposable? subscription;

    private void Awake()
    {
        var mod = DspCore.Bind(this).SetDisplayName("New Game Options Example");
        var lastChoice = Config.Bind("Start", "FastStart", false, "Remember the fast start choice.");

        fastStart = mod.NewGameOptions.Toggle(
            "fastStart",
            "快速开局",
            () => lastChoice.Value,
            tip: "开局解锁基础科技并补给第一批建材。");
        rememberFastStart = fastStart.OnChanged(value => lastChoice.Value = value);

        var options = mod.NewGameOptions;
        difficulty = options.Choice("difficulty", "Difficulty", Difficulty.Standard, tip: "Starting preset");
        supplies = options.IntRange("supplies", "Supplies", 2, (1, 10), tip: "Starting stacks");
        scale = options.FloatRange("scale", "Multiplier", 1f, (0.5f, 3f), tip: "Starting multiplier");
        subscription = mod.OnNewGame(ApplyNewGameOptions);
    }

    private void OnDestroy()
    {
        rememberFastStart?.Dispose();
        subscription?.Dispose();
    }

    private void ApplyNewGameOptions(GameData game)
    {
        Logger.LogInfo($"{difficulty.Value}, {supplies.Value} stacks, {scale.Value}x");
        if (!fastStart) return;
        if (game.galaxy == null) return;

        // 在这里应用开局奖励。Apply the starting bonus here.
        Logger.LogInfo($"Fast start enabled for a galaxy with {game.galaxy.starCount} stars.");
    }
}
