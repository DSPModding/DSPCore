using System;
using BepInEx;
using DSPCore;

namespace ExampleMod;

[BepInPlugin("com.example.fractionate", "Fractionate", "1.0.0")]
public sealed class InteropProviderPlugin : BaseUnityPlugin
{
    private void Awake()
    {
        var mod = DspCore.Bind(this, ModKind.Standard);

        var topic = mod.InteropId("recipe-added");
        // Expose a zero-reference RPC command without requiring consumers to reference this DLL.
        mod.RegisterCommand<(int inputItemId, int outputItemId, float rate), bool>(
            mod.InteropId("register-recipe"),
            args => RegisterInternalRecipe(topic, args.inputItemId, args.outputItemId, args.rate),
            "Registers a custom fractionator recipe.");
    }

    private static bool RegisterInternalRecipe(string topic, int inputItemId, int outputItemId, float rate)
    {
        if (inputItemId <= 0 || outputItemId <= 0 || !(rate > 0f)) return false;
        Interop.Publish(topic, (inputItemId, outputItemId));
        return true;
    }
}

[BepInPlugin("com.example.consumer", "Consumer", "1.0.0")]
public sealed class InteropConsumerPlugin : BaseUnityPlugin
{
    private IDisposable? subscription;

    private void OnDestroy() => subscription?.Dispose();

    private void Awake()
    {
        var mod = DspCore.Bind(this, ModKind.Standard);

        subscription = mod.Subscribe<(int input, int output)>(
            "com.example.fractionate:recipe-added",
            payload => Logger.LogInfo($"Observed recipe {payload.input} -> {payload.output}"));

        mod.DataUpdates(data =>
        {
            if (data.TryResolveItemId("quantum-core", out var coreId))
            {
                Interop.TryInvoke<(int, int, float), bool>(
                    "com.example.fractionate:register-recipe",
                    (1101, coreId, 0.05f),
                    out _);
            }
        });
    }
}
