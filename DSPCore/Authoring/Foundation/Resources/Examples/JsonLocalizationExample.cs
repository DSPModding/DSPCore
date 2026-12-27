using BepInEx;
using System.Collections.Generic;
using DSPCore;

namespace ExampleMod;

[BepInPlugin("example.local", "Local Translations", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class JsonLocalizationExample : BaseUnityPlugin
{
    private static ModContext mod = null!;

    private void Awake()
    {
        // 只绑定一次。本插件的其他方法直接使用这个 mod。
        mod = DspCore.Bind(this);
        RegisterTranslations();
    }

    private static void RegisterTranslations()
    {
        // Languages 目录每种语言一份文件，labels.json 在同一份文件里按键和语言分组。
        mod.Localization.Load("Languages").Load("labels.json")
            .Add("example.start", zh: "启动")
            .SetTexts("en-US", new Dictionary<string, string>
            {
                ["example.start"] = "Start",
                ["example.stop"] = "Stop"
            });
    }
}
