using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace DSPCore;

internal static partial class OptionRuntime
{
    private static readonly Dictionary<(string Owner, string Section, string Key), ConfigEntry<string>> Entries = new();
    private static readonly Dictionary<(string Owner, string Section), ConfigFile> SectionConfigFiles = new();
    private static ConfigFile? defaultConfigFile;

    public static void Initialize(ConfigFile config)
    {
        defaultConfigFile = config;
        foreach (var descriptor in DspCore.Options.GetAll()) BindIfReady(descriptor);
    }

    internal static void RegisterSectionConfig(string owner, string section, ConfigFile config)
    {
        if (string.IsNullOrWhiteSpace(section) || config == null) return;
        SectionConfigFiles[(owner, section)] = config;
        foreach (var descriptor in DspCore.Options.GetAll())
            if (descriptor.Section == section && (owner.Length == 0 || descriptor.OwnerModGuid == owner)) BindIfReady(descriptor);
    }

    public static void BindIfReady(OptionDescriptor descriptor)
    {
        string owner = descriptor.OwnerModGuid, section = descriptor.Section;
        var key = (owner, section, descriptor.Key);
        var dedicated = SectionConfigFiles.TryGetValue((owner, section), out var file);
        if (!dedicated && !SectionConfigFiles.TryGetValue((string.Empty, section), out file)) file = defaultConfigFile;
        if (file == null || Entries.TryGetValue(key, out var existing) && ReferenceEquals(existing.ConfigFile, file)) return;

        // A dedicated mod file keeps its original section. Shared files separate mod sections on disk too.
        var fileSection = dedicated || owner.Length == 0 || owner == DSPCorePlugin.PluginGuid ? section : owner + "." + section;
        var entry = file.Bind(fileSection, descriptor.Key, descriptor.DefaultValue, descriptor.Description);
        Entries[key] = entry;
        entry.SettingChanged += (_, _) =>
        {
            if (Entries.TryGetValue(key, out var current) && ReferenceEquals(entry, current))
                DspCore.Options.NotifyChanged(owner, section, descriptor.Key, entry.Value);
        };
    }

    internal static bool TryGetString(string owner, string section, string key, out string value)
    {
        if (Entries.TryGetValue((owner, section, key), out var entry))
        {
            value = entry.Value;
            return true;
        }
        value = string.Empty;
        return false;
    }

    internal static bool SetString(string owner, string section, string key, string value)
    {
        if (!Entries.TryGetValue((owner, section, key), out var entry)) return false;
        entry.Value = value;
        return true;
    }
}
