using System.Collections.Generic;
using System.IO;

namespace BepInEx
{
    public sealed class PluginInfo
    {
        public (string GUID, string Name, System.Version Version) Metadata = ("test", "Test", new System.Version());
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
        private readonly Dictionary<(string, string), ConfigEntry<string>> entries = new();
        public ConfigEntry<string> Bind(string section, string key, string value, string description)
        {
            if (!entries.TryGetValue((section, key), out var entry)) entries[(section, key)] = entry = new(this, value);
            return entry;
        }
    }

    public sealed class ConfigEntry<T>(ConfigFile file, T initial)
    {
        public ConfigFile ConfigFile => file;
        public event System.EventHandler? SettingChanged;
        private T current = initial;
        public T Value
        {
            get => current;
            set { current = value; SettingChanged?.Invoke(this, System.EventArgs.Empty); }
        }
    }
}
