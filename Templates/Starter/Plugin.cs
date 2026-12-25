using BepInEx;
using DSPCore;

namespace Starter;

/// <summary>演示插件启动时绑定 DSPCore。Binds the sample plugin to DSPCore at startup.</summary>
[BepInPlugin("org.example.starter", "Starter", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class Plugin : BaseUnityPlugin
{
    private void Awake()
    {
        var mod = DspCore.Bind(this);
        Logger.LogInfo($"{mod.Guid} loaded with DSPCore {DspCore.Version}");
    }
}
