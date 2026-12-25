using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace DSPCore;

internal static class LegacyTabs
{
    private const string Guid = LegacyPluginGuids.CommonApi;
    private static readonly Dictionary<int, (string Id, object Tab)> adopted = new();
    private static ConditionalWeakTable<object, HashSet<int>> originals = new();
    private static FieldInfo? index, title, path;
    [ThreadStatic] private static object? creating;

    internal static void Attach(Type data)
    {
        index = data.GetField("tabIndex");
        title = data.GetField("tabName");
        path = data.GetField("tabIconPath");
        if (index?.FieldType != typeof(int) || title?.FieldType != typeof(string) || path?.FieldType != typeof(string))
            throw new MissingFieldException(data.FullName, "tabIndex/tabName/tabIconPath");
    }

    internal static void Import(object registry)
    {
        var type = registry.GetType();
        if (AccessTools.Field(type, "idMap")?.GetValue(registry) is not Dictionary<string, int> ids ||
            AccessTools.Field(type, "data")?.GetValue(registry) is not IList data)
            throw new MissingFieldException(type.FullName, "idMap/data");
        foreach (var pair in ids)
            if (pair.Value >= TabSlot.FirstCustomValue && pair.Value < data.Count && data[pair.Value] is { } tab)
                Registered(pair.Key, tab, pair.Value);
    }

    internal static bool IsAdopted(object tab) => index?.GetValue(tab) is int slot &&
        adopted.TryGetValue(slot, out var existing) && ReferenceEquals(existing.Tab, tab);

    internal static bool Lookup(string __0, ref int __result)
    {
        if (!DspCore.Tabs.TryGetSlot(Guid, __0, out var slot) ||
            !adopted.TryGetValue(slot.Value, out var existing) || existing.Id != __0) return true;
        __result = slot.Value;
        return false;
    }

    internal static bool UsesOriginalButton(object owner, int slot) =>
        originals.TryGetValue(owner, out var slots) && slots.Contains(slot);

    internal static void Registered(string __0, object __1, int __result)
    {
        try
        {
            // InstanceRegistry keeps the first object for a repeated ID.
            if (adopted.ContainsKey(__result)) return;
            if (index?.GetValue(__1) is not int slot || slot != __result || title?.GetValue(__1) is not string name ||
                path?.GetValue(__1) is not string asset) throw new InvalidOperationException("unexpected TabData");
            var icon = string.IsNullOrWhiteSpace(asset) ? string.Empty : Guid + ".icon.tab." + __0;
            if (icon.Length > 0 && DspCore.Icons.TryGet(icon, out var current) && current.OwnerModGuid != Guid)
                throw new InvalidOperationException("occupied tab icon");
            if (!DspCore.Tabs.TryAdopt(new CoreTabDescriptor(__0, Guid, name, icon), slot))
                throw new InvalidOperationException("invalid or occupied slot");
            if (icon.Length > 0) DspCore.Icons.Register(new IconDescriptor(icon, Guid, asset) { VirtualPath = asset });
            adopted.Add(slot, (__0, __1));
        }
        catch (Exception ex) { TakeoverRegistry.Default.Fallback(Guid, $"RegisterTab {__0}: {ex.Message}", "tabs"); }
    }

    internal static void BeforeCreate(object __0, out object? __state)
    {
        __state = creating;
        creating = __0;
    }

    // GetAllTabs returns a fresh array. Leave its length and the original registry intact for
    // CommonAPI's selected-recipe bounds check, OnTypeClicked and external callers.
    internal static void Filter(Array __result)
    {
        if (creating is not { } owner) return;
        creating = null;
        for (var i = 0; i < __result.Length; i++)
        {
            var tab = __result.GetValue(i);
            if (tab == null || !IsAdopted(tab)) continue;
            int slot = (int)index!.GetValue(tab)!;
            try
            {
                if (TabRuntime.EnsureProjected(owner, slot))
                {
                    __result.SetValue(null, i);
                    TakeoverRegistry.Default.Routed(Guid, "TabSystem -> TabRuntime " + slot, "tabs");
                    continue;
                }
                TakeoverRegistry.Default.Fallback(Guid, "Missing tab button " + slot, "tabs");
            }
            catch (Exception ex) { TakeoverRegistry.Default.Fallback(Guid, "TabSystem: " + ex.Message, "tabs"); }
            originals.GetOrCreateValue(owner).Add(slot);
        }
    }

    internal static void AfterCreate(object? __state) => creating = __state;

    internal static void Detach()
    {
        creating = null;
        index = title = path = null;
        adopted.Clear();
        originals = new();
    }
}
