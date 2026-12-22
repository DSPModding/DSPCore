using System.Collections.Generic;
using DSPCore;

namespace ExampleMod;

public static class EmbeddedTranslationExample
{
    public static void Load(ModContext mod)
    {
        mod.Localization.SetDefaultLanguage("en-US")
            .Load("Example.Locale")
            .LoadTable(new Dictionary<string, Dictionary<string, string>>
            {
                ["example.count"] = new() { ["en-US"] = "{0} machines", ["zh-CN"] = "{0} 台机器" }
            });
    }

    public static string CountLabel(int count) => "example.count".Translate(count);
}
