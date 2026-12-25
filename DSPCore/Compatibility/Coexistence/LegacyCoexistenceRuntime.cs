using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace DSPCore;

internal static class LegacyCoexistenceRuntime
{
    private const string CommonApiPluginTypeName = "CommonAPI.CommonAPIPlugin";
    private const string CommonApiTabSystemTypeName = "CommonAPI.Systems.TabSystem";
    private const string CommonApiKeyBindSystemTypeName = "CommonAPI.Systems.CustomKeyBindSystem";

    internal static Assembly? FindPluginAssembly(string guid, string supportedVersion)
    {
        if (Chainloader.PluginInfos == null || !Chainloader.PluginInfos.TryGetValue(guid, out var info) ||
            info.Instance == null) return null;
        var version = info.Metadata.Version;
        if (info.Metadata.GUID != guid || version == null || version.Build < 0 || version.Revision > 0 ||
            !string.Equals(version.ToString(3), supportedVersion, StringComparison.Ordinal))
            throw new NotSupportedException($"Unsupported plugin metadata {info.Metadata.GUID} {info.Metadata.Version}");
        return info.Instance.GetType().Assembly;
    }

    public static bool IsPluginLoaded(string pluginGuid)
    {
        if (string.IsNullOrWhiteSpace(pluginGuid))
        {
            return false;
        }

        try
        {
            return Chainloader.PluginInfos != null && Chainloader.PluginInfos.ContainsKey(pluginGuid);
        }
        catch
        {
            return false;
        }
    }

    public static bool IsCommonApiPresent()
    {
        return IsPluginLoaded(LegacyPluginGuids.CommonApi) || FindCommonApiType(CommonApiPluginTypeName) != null;
    }

    public static bool IsLdbToolPresent()
    {
        return IsPluginLoaded(LegacyPluginGuids.LdbTool);
    }

    public static bool IsCommonApiSubmoduleLoaded(string submoduleName)
    {
        if (string.IsNullOrWhiteSpace(submoduleName))
        {
            return false;
        }

        var pluginType = FindCommonApiType(CommonApiPluginTypeName);
        if (pluginType == null)
        {
            return false;
        }

        try
        {
            var method = AccessTools.Method(pluginType, "IsSubmoduleLoaded", new[] { typeof(string) });
            return method != null && method.Invoke(null, new object[] { submoduleName }) is true;
        }
        catch
        {
            return false;
        }
    }

    public static int GetNextAvailableTabSlot(int minimumSlot)
    {
        var next = Math.Max(TabSlot.FirstCustomValue, minimumSlot);
        var reserved = GetCommonApiReservedTabSlots();
        while (reserved.Contains(next))
        {
            next++;
        }

        return next;
    }

    public static void ReserveTabSlotInCommonApi(string tabId, int slotValue)
    {
        if (!TryGetCommonApiTabsRegistry(out var registry))
        {
            return;
        }

        try
        {
            var registryType = registry.GetType();
            var idMap = AccessTools.Field(registryType, "idMap")?.GetValue(registry) as IDictionary;
            var lastIdField = AccessTools.Field(registryType, "lastId");
            if (idMap != null)
            {
                var key = "dspcore:" + tabId;
                if (!idMap.Contains(key))
                {
                    idMap[key] = slotValue;
                }
            }

            if (lastIdField?.GetValue(registry) is int lastId && slotValue >= lastId)
            {
                // Registry.Register pre-increments lastId and appends the corresponding data slot.
                if (AccessTools.Field(registryType, "data")?.GetValue(registry) is IList data)
                    while (data.Count <= slotValue) data.Add(null);
                lastIdField.SetValue(registry, slotValue);
            }
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"DSPCore could not reserve tab slot {slotValue} in CommonAPI.TabSystem: {ex.Message}");
        }
    }

    public static int GetExternalCustomTabCount()
    {
        var tabSystemType = FindCommonApiType(CommonApiTabSystemTypeName);
        if (tabSystemType == null)
        {
            return 0;
        }

        try
        {
            var getAllTabs = AccessTools.Method(tabSystemType, "GetAllTabs", Type.EmptyTypes);
            if (getAllTabs?.Invoke(null, null) is Array tabs)
            {
                var count = 0;
                for (var i = 0; i < tabs.Length; i++)
                {
                    if (tabs.GetValue(i) is { } tab && !LegacyTabs.IsAdopted(tab))
                    {
                        count++;
                    }
                }

                return count;
            }
        }
        catch
        {
        }

        return 0;
    }

    internal static void ReserveKeyIdsThrough(int id)
    {
        if (id < 256 || !LegacyKeys.IsAttached) return;
        try
        {
            var type = FindCommonApiType(CommonApiKeyBindSystemTypeName);
            if (type == null || AccessTools.Field(type, "keyRegistry")?.GetValue(null) is not { } registry) return;
            var field = AccessTools.Field(registry.GetType(), "lastId");
            if (field?.GetValue(registry) is int last && last < id) field.SetValue(registry, id);
        }
        catch (Exception ex) { DspCore.Logger?.LogWarning($"Failed to reserve key {id}: {ex.Message}"); }
    }

    public static int GetMaxExternalKeyBindId()
    {
        var keySystemType = FindCommonApiType(CommonApiKeyBindSystemTypeName);
        if (keySystemType == null)
        {
            return 0;
        }

        try
        {
            var maxId = 0;
            var keyRegistry = ReadRegistry(keySystemType, "keyRegistry");
            if (keyRegistry != null)
            {
                var lastId = AccessTools.Field(keyRegistry.GetType(), "lastId")?.GetValue(keyRegistry);
                if (lastId is int lastInt && lastInt > maxId)
                {
                    maxId = lastInt;
                }

                if (AccessTools.Field(keyRegistry.GetType(), "idMap")?.GetValue(keyRegistry) is IDictionary idMap)
                {
                    foreach (DictionaryEntry entry in idMap)
                    {
                        if (entry.Value is int id && id > maxId)
                        {
                            maxId = id;
                        }
                    }
                }
            }

            return maxId;
        }
        catch
        {
            return 0;
        }
    }

    public static IReadOnlyList<string> DescribeCoexistenceState()
    {
        var lines = new List<string>
        {
            $"CommonAPI present: {IsCommonApiPresent()}",
            $"CommonAPI.TabSystem loaded: {IsCommonApiSubmoduleLoaded("TabSystem")} (external tabs: {GetExternalCustomTabCount()})",
            $"CommonAPI.CustomKeyBindSystem loaded: {IsCommonApiSubmoduleLoaded("CustomKeyBindSystem")} (max external key id: {GetMaxExternalKeyBindId()})",
            $"CommonAPI.ProtoRegistry loaded: {IsCommonApiSubmoduleLoaded("ProtoRegistry")}",
            $"LDBTool present: {IsLdbToolPresent()}",
            $"DSPModSave present: {IsPluginLoaded(LegacyPluginGuids.DspModSave)}",
            $"BuildBarTool present: {IsPluginLoaded(LegacyPluginGuids.BuildBarTool)}"
        };
        return lines;
    }

    private static HashSet<int> GetCommonApiReservedTabSlots()
    {
        var reserved = new HashSet<int>();
        if (!TryGetCommonApiTabsRegistry(out var registry))
        {
            return reserved;
        }

        try
        {
            if (AccessTools.Field(registry.GetType(), "idMap")?.GetValue(registry) is IDictionary idMap)
            {
                foreach (DictionaryEntry entry in idMap)
                {
                    if (entry.Value is int id && id >= TabSlot.FirstCustomValue)
                    {
                        reserved.Add(id);
                    }
                }
            }
        }
        catch
        {
        }

        return reserved;
    }

    private static bool TryGetCommonApiTabsRegistry(out object registry)
    {
        registry = null!;
        var tabSystemType = FindCommonApiType(CommonApiTabSystemTypeName);
        if (tabSystemType == null)
        {
            return false;
        }

        try
        {
            var value = ReadRegistry(tabSystemType, "tabsRegistry");
            if (value == null)
            {
                return false;
            }

            registry = value;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static object? ReadRegistry(Type type, string fieldName)
    {
        var field = AccessTools.Field(type, fieldName);
        if (field == null) return null;
        if (field.IsStatic) return field.GetValue(null);
        var instance = AccessTools.Property(type, "Instance")?.GetValue(null, null);
        return instance == null ? null : field.GetValue(instance);
    }

    private static Type? FindCommonApiType(string fullTypeName)
    {
        if (Chainloader.PluginInfos != null && Chainloader.PluginInfos.TryGetValue(LegacyPluginGuids.CommonApi, out var plugin) &&
            plugin.Instance != null) return plugin.Instance.GetType().Assembly.GetType(fullTypeName, throwOnError: false);
        var selfAssembly = typeof(LegacyCoexistenceRuntime).Assembly;
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (ReferenceEquals(assembly, selfAssembly))
            {
                continue;
            }

            var type = assembly.GetType(fullTypeName, throwOnError: false);
            if (type != null)
            {
                return type;
            }
        }

        return null;
    }
}
