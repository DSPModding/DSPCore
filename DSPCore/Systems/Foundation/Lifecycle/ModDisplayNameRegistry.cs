using System;
using System.Collections.Generic;

namespace DSPCore;

internal static class ModDisplayNameRegistry
{
    private static readonly object Sync = new();
    private static readonly Dictionary<string, string> DisplayNames = new(StringComparer.Ordinal);

    internal static void Register(string ownerModGuid, string displayName)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException("Owner mod GUID cannot be empty.", nameof(ownerModGuid));
        if (string.IsNullOrWhiteSpace(displayName)) throw new ArgumentException("Display name cannot be empty.", nameof(displayName));

        lock (Sync)
        {
            DisplayNames[ownerModGuid.Trim()] = displayName.Trim();
        }
    }

    internal static bool TryGet(string ownerModGuid, out string displayName)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid))
        {
            displayName = string.Empty;
            return false;
        }

        lock (Sync)
        {
            return DisplayNames.TryGetValue(ownerModGuid.Trim(), out displayName!);
        }
    }

    internal static string Resolve(string ownerModGuid)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) return string.Empty;
        var guid = ownerModGuid.Trim();

        if (TryGet(guid, out var displayName) && !string.IsNullOrWhiteSpace(displayName))
        {
            return displayName;
        }

        try
        {
            foreach (var page in DspCore.Options.GetPages())
            {
                if (string.Equals(page.OwnerModGuid, guid, StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(page.Title))
                {
                    return page.Title;
                }
            }
        }
        catch
        {
            // Ignore lookup failures in isolated logic test environments.
        }

        try
        {
            var pluginInfos = BepInEx.Bootstrap.Chainloader.PluginInfos;
            if (pluginInfos != null && pluginInfos.TryGetValue(guid, out var info) && info?.Metadata != null &&
                !string.IsNullOrWhiteSpace(info.Metadata.Name))
            {
                return info.Metadata.Name;
            }
        }
        catch
        {
            // Chainloader is unavailable in standalone LogicTests.
        }

        return guid;
    }

    internal static void ResetForTests()
    {
        lock (Sync)
        {
            DisplayNames.Clear();
        }
    }
}
