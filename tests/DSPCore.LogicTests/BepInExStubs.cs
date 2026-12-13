using System.Collections.Generic;
using System.IO;

namespace BepInEx
{
    public sealed class PluginInfo
    {
        public string Location { get; set; } = string.Empty;
    }

    public static class Paths
    {
        public static string ConfigPath { get; set; } = Path.GetTempPath();
    }
}

namespace BepInEx.Bootstrap
{
    public static class Chainloader
    {
        public static Dictionary<string, BepInEx.PluginInfo> PluginInfos { get; } = new();
    }
}

namespace BepInEx.Configuration
{
    public sealed class ConfigFile
    {
    }
}
