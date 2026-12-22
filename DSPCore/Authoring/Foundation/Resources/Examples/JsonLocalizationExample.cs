using System.Collections.Generic;
using DSPCore;

namespace ExampleMod;

public static class JsonLocalizationExample
{
    public static void Register(ModContext mod)
    {
        mod.Localization.Load("Languages").Load("labels.json")
            .SetText("example.start", "zh-CN", "启动")
            .SetTexts("en-US", new Dictionary<string, string>
            {
                ["example.start"] = "Start",
                ["example.stop"] = "Stop"
            });
    }
}
