using System.Collections.Generic;
using System.IO;

namespace BepInEx
{
    public static class Paths
    {
        public static string ConfigPath { get; set; } = Path.GetTempPath();
    }
}

namespace BepInEx.Bootstrap
{
    public static class Chainloader
    {
        public static Dictionary<string, object> PluginInfos { get; } = new();
    }
}

namespace BepInEx.Configuration
{
    public sealed class ConfigFile
    {
    }
}
