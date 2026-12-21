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
    private NewGameOptionDescriptor fastStart = null!;
    private IDisposable? subscription;

    private void Awake()
    {
        var mod = DspCore.Bind(this, ModKind.Standard);

        fastStart = mod.NewGameOptions.Toggle(
            "fastStart",
            "快速开局",
            "开局解锁基础科技并补给第一批建材。",
            defaultValue: false);

        var options = mod.NewGameOptions;
        difficulty = options.Choice("difficulty", "Difficulty", "Starting preset", Difficulty.Standard, "Standard", "Hard");
        supplies = options.IntRange("supplies", "Supplies", "Starting stacks", 2, 1, 10);
        scale = options.FloatRange("scale", "Multiplier", "Starting multiplier", 1f, 0.5f, 3f);
        subscription = mod.OnNewGame(ApplyNewGameOptions);
    }

    private void OnDestroy() => subscription?.Dispose();

    private void ApplyNewGameOptions(GameData game)
    {
        Logger.LogInfo($"{difficulty.Value}, {supplies.Value} stacks, {scale.Value}x");
        if (!fastStart.Value) return;
        if (game.galaxy == null) return;

        // 在这里应用开局奖励。Apply the starting bonus here.
        Logger.LogInfo($"Fast start enabled for a galaxy with {game.galaxy.starCount} stars.");
    }
}
