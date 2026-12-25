using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace BepInEx
{
    public sealed class PluginMetadata
    {
        public string GUID { get; set; } = "test";
        public string Name { get; set; } = "Test";
        public System.Version Version { get; set; } = new(1, 0, 0, 0);
    }

    public sealed class BepInDependency
    {
        public enum DependencyFlags { HardDependency = 1, SoftDependency = 2 }
    }

    public sealed record PluginDependency(string DependencyGUID, BepInDependency.DependencyFlags Flags = BepInDependency.DependencyFlags.HardDependency);

    public sealed class PluginInfo
    {
        public BaseUnityPlugin? Instance { get; set; }
        public PluginDependency[] Dependencies { get; set; } = [];
        public PluginMetadata Metadata { get; set; } = new();
        public string Location { get; set; } = string.Empty;
    }

    public class BaseUnityPlugin
    {
        public PluginInfo Info { get; } = new();
        public BepInEx.Configuration.ConfigFile Config { get; } = new();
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
    public readonly struct ConfigDefinition : IEquatable<ConfigDefinition>
    {
        public ConfigDefinition(string section, string key)
        {
            Section = section ?? string.Empty;
            Key = key ?? string.Empty;
        }

        public string Section { get; }
        public string Key { get; }

        public bool Equals(ConfigDefinition other) => Section == other.Section && Key == other.Key;
        public override bool Equals(object? obj) => obj is ConfigDefinition other && Equals(other);
        public override int GetHashCode() => (Section, Key).GetHashCode();
    }

    public sealed class ConfigDescription
    {
        public ConfigDescription(string description) => Description = description ?? string.Empty;
        public string Description { get; }
    }

    public sealed class SettingChangedEventArgs : EventArgs
    {
        public SettingChangedEventArgs(ConfigEntryBase changedSetting) => ChangedSetting = changedSetting;
        public ConfigEntryBase ChangedSetting { get; }
    }

    public abstract class ConfigEntryBase
    {
        protected ConfigEntryBase(ConfigFile file, ConfigDefinition definition, Type settingType, object? defaultValue, ConfigDescription description)
        {
            ConfigFile = file;
            Definition = definition;
            SettingType = settingType;
            DefaultValue = defaultValue;
            Description = description;
        }

        public ConfigFile ConfigFile { get; }
        public ConfigDefinition Definition { get; }
        public Type SettingType { get; }
        public object? DefaultValue { get; }
        public ConfigDescription Description { get; }
        public abstract object? BoxedValue { get; set; }

        public string GetSerializedValue()
        {
            return BoxedValue switch
            {
                null => string.Empty,
                double d => d.ToString("R", CultureInfo.InvariantCulture),
                float f => f.ToString("R", CultureInfo.InvariantCulture),
                IFormattable fmt => fmt.ToString(null, CultureInfo.InvariantCulture),
                _ => BoxedValue.ToString() ?? string.Empty
            };
        }

        public void SetSerializedValue(string value)
        {
            if (SettingType == typeof(string)) { BoxedValue = value ?? string.Empty; return; }
            if (SettingType == typeof(bool)) { BoxedValue = bool.Parse(value); return; }
            if (SettingType == typeof(int)) { BoxedValue = int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture); return; }
            if (SettingType == typeof(float)) { BoxedValue = float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture); return; }
            if (SettingType == typeof(double)) { BoxedValue = double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture); return; }
            if (SettingType.IsEnum) { BoxedValue = Enum.Parse(SettingType, value, ignoreCase: true); return; }
            BoxedValue = Convert.ChangeType(value, SettingType, CultureInfo.InvariantCulture);
        }
    }

    public sealed class ConfigFile
    {
        private readonly Dictionary<ConfigDefinition, ConfigEntryBase> entries = new();

        public event EventHandler<SettingChangedEventArgs>? SettingChanged;

        public bool ContainsKey(ConfigDefinition key) => entries.ContainsKey(key);

        public ConfigEntryBase this[ConfigDefinition key] => entries[key];
        public ConfigEntryBase this[string section, string key] => entries[new ConfigDefinition(section, key)];

        public ConfigEntry<T> Bind<T>(string section, string key, T value, string description = "")
        {
            var def = new ConfigDefinition(section, key);
            if (entries.TryGetValue(def, out var existing))
            {
                return (ConfigEntry<T>)existing;
            }

            var created = new ConfigEntry<T>(this, def, value, new ConfigDescription(description));
            entries[def] = created;
            return created;
        }

        internal void RaiseSettingChanged(ConfigEntryBase entry) => SettingChanged?.Invoke(this, new SettingChangedEventArgs(entry));
    }

    public sealed class ConfigEntry<T> : ConfigEntryBase
    {
        private T current;

        internal ConfigEntry(ConfigFile file, ConfigDefinition definition, T initial, ConfigDescription description)
            : base(file, definition, typeof(T), initial, description)
        {
            current = initial;
        }

        public event EventHandler? SettingChanged;

        public T Value
        {
            get => current;
            set
            {
                if (System.Collections.Generic.EqualityComparer<T>.Default.Equals(current, value)) return;
                current = value;
                SettingChanged?.Invoke(this, EventArgs.Empty);
                ConfigFile.RaiseSettingChanged(this);
            }
        }

        public override object? BoxedValue
        {
            get => current;
            set => Value = (T)value!;
        }
    }
}
