using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace DSPCore;

internal static class LegacyKeys
{
    private const string Guid = LegacyPluginGuids.CommonApi;
    private static FieldInfo? keys, bind, registry;
    internal static bool IsAttached => keys != null;

    internal static void Attach(Type module, Type press)
    {
        var field = AccessTools.Field(module, "customKeys");
        var key = press.GetField("defaultBind");
        if (field == null || !field.IsStatic || field.IsInitOnly ||
            field.FieldType != typeof(Dictionary<,>).MakeGenericType(typeof(string), press) || key?.FieldType != typeof(BuiltinKey))
            throw new MissingFieldException(module.FullName, "customKeys/defaultBind");
        var map = AccessTools.Field(module, "keyRegistry");
        if (map == null || !map.IsStatic || AccessTools.Field(map.FieldType, "idMap")?.FieldType != typeof(Dictionary<string, int>))
            throw new MissingFieldException(module.FullName, "keyRegistry/idMap");
        keys = field;
        bind = key;
        registry = map;
        if (keys.GetValue(null) is IDictionary entries)
            foreach (DictionaryEntry entry in entries) TryProject((string)entry.Key, entry.Value!);
    }

    // Both generic registration overloads initialize the returned polling object after the
    // ID has been allocated and immediately before customKeys.Add. Ignore unrelated Init calls.
    internal static void Initialized(object __instance, BuiltinKey __0)
    {
        try
        {
            string id = "KEY" + __0.name;
            if (registry?.GetValue(null) is { } map &&
                AccessTools.Field(map.GetType(), "idMap")?.GetValue(map) is Dictionary<string, int> ids &&
                ids.TryGetValue(id, out int slot) && slot == __0.id && keys?.GetValue(null) is IDictionary entries &&
                !entries.Contains(id)) TryProject(id, __instance);
        }
        catch (Exception ex) { TakeoverRegistry.Default.Fallback(Guid, "PressKeyBind.Init: " + ex.Message, "keys"); }
    }

    private static bool TryProject(string id, object value)
    {
        try
        {
            if (bind?.GetValue(value) is not BuiltinKey key || id != "KEY" + key.name)
                throw new InvalidOperationException("inconsistent key identity");
            var action = value.GetType().FullName switch
            {
                "CommonAPI.Systems.HoldKeyBind" => CoreKeyAction.Hold,
                "CommonAPI.Systems.ReleaseKeyBind" => CoreKeyAction.Release,
                _ => CoreKeyAction.Press
            };
            var descriptor = new KeyBindDescriptor(key.name, Guid, id, key.key.ToTokenString(0), action,
                key.conflictGroup, key.canOverride);
            if (!KeyBindRuntime.TryAdopt(descriptor, key)) throw new InvalidOperationException("key unavailable or occupied");
            TakeoverRegistry.Default.Routed(Guid, "CustomKeyBindSystem -> BuiltinKey " + id, "keys");
            return true;
        }
        catch (Exception ex) { TakeoverRegistry.Default.Fallback(Guid, $"CustomKeyBindSystem {id}: {ex.Message}", "keys"); return false; }
    }

    // Only the CommonAPI append hook sees this filtered view. Old key objects, override import,
    // export, and subclass polling all continue to use the original dictionary.
    internal static void BeforeCreate(out (IDictionary Original, IDictionary Filtered)? __state)
    {
        __state = null;
        try
        {
            if (keys?.GetValue(null) is not IDictionary source || source.Count == 0) return;
            var filtered = (IDictionary)Activator.CreateInstance(source.GetType())!;
            foreach (DictionaryEntry entry in source)
                if (!TryProject((string)entry.Key, entry.Value!)) filtered.Add(entry.Key, entry.Value);
            if (filtered.Count == source.Count) return;
            __state = (source, filtered);
            keys.SetValue(null, filtered);
        }
        catch (Exception ex) { TakeoverRegistry.Default.Fallback(Guid, "AddKeyBind: " + ex.Message, "keys"); }
    }

    internal static void AfterCreate((IDictionary Original, IDictionary Filtered)? __state)
    {
        if (__state is not { } state || keys == null || !ReferenceEquals(keys.GetValue(null), state.Filtered)) return;
        keys.SetValue(null, state.Original);
        foreach (DictionaryEntry entry in state.Filtered)
            if (!state.Original.Contains(entry.Key)) state.Original.Add(entry.Key, entry.Value);
    }

    internal static void Detach() => keys = bind = registry = null;
}
