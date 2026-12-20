using System.Collections.Generic;
using System.IO;
using DSPCore;
using Newtonsoft.Json;

namespace ExampleMod;

/// <summary>用模组自己的 JSON 解析器读取翻译。Loads translations using the mod's own JSON parser.</summary>
public static class JsonLocalizationExample
{
    /// <summary>从资源根读取俄语文件和多语词条表。Reads a Russian file and a multilingual table from the resource root.</summary>
    public static void Register(ModContext mod)
    {
        var russian = Read<Dictionary<string, string>>(Path.Combine(mod.RootPath, "ru-RU.json"));
        mod.Text("ru-RU", russian);

        var table = Read<Dictionary<string, Dictionary<string, string>>>(Path.Combine(mod.RootPath, "labels.json"));
        foreach (var entry in table)
            foreach (var translation in entry.Value)
                mod.Text(entry.Key, translation.Key, translation.Value);
    }

    private static T Read<T>(string path) where T : class =>
        JsonConvert.DeserializeObject<T>(File.ReadAllText(path)) ?? throw new InvalidDataException(path);
}
