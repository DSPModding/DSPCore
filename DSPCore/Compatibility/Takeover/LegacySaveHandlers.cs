using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;

namespace DSPCore;

internal static class LegacySaveHandlers
{
    private const string Guid = LegacyPluginGuids.DspModSave;
    private static readonly Dictionary<string, object> suspended = new(StringComparer.Ordinal);
    private static IDictionary? entries;
    private static FieldInfo handler = null!;
    private static FieldInfo order = null!;

    internal static void Attach(IDictionary registry, Type settings, Type contract)
    {
        if (ReferenceEquals(entries, registry)) return;
        var mod = settings.GetField("mod");
        var loadOrder = settings.GetField("loadOrder");
        if (!contract.IsInterface || mod == null || mod.FieldType != contract || loadOrder == null ||
            !loadOrder.FieldType.IsEnum || registry.GetType() != typeof(Dictionary<,>).MakeGenericType(typeof(string), settings))
            throw new MissingFieldException("DSPModSave allModData or ModSaveSettings");
        Detach();
        handler = mod;
        order = loadOrder;
        entries = registry;
        DspCore.Saves.RegistrationChanged += Refresh;
        foreach (var key in registry.Keys.Cast<string>().ToArray()) Refresh(key);
    }

    internal static void Registered(BaseUnityPlugin __0)
    {
        if (__0 != null && entries != null && handler.FieldType.IsInstanceOfType(__0)) Refresh(__0.Info.Metadata.GUID);
    }

    internal static void Removed(BaseUnityPlugin __0)
    {
        if (__0 != null && entries != null && handler.FieldType.IsInstanceOfType(__0)) suspended.Remove(__0.Info.Metadata.GUID);
    }

    private static void Refresh(string key)
    {
        if (entries == null) return;
        try
        {
            if (entries.Contains(key)) suspended.Remove(key);
            var settings = entries[key] ?? (suspended.TryGetValue(key, out var previous) ? previous : null);
            if (settings == null) return;
            var registration = DspCore.Saves.GetAll().FirstOrDefault(item => item.ModGuid == key);
            if (registration != null && SameCallbacks(registration, settings))
            {
                suspended[key] = settings;
                entries.Remove(key);
                TakeoverRegistry.Default.Routed(Guid, "IModCanSave -> matching SaveRegistration " + key, "saves");
                return;
            }
            Restore(key);
            TakeoverRegistry.Default.Fallback(Guid, key + ": no identical opted-in registration", "saves");
        }
        catch (Exception ex)
        {
            Restore(key);
            TakeoverRegistry.Default.Fallback(Guid, ex.Message, "saves");
        }
    }

    private static bool SameCallbacks(SaveRegistration registration, object settings)
    {
        var import = registration.LegacyDspModSaveImport;
        var target = registration.Handler;
        if (import == null || (!string.IsNullOrWhiteSpace(import.FileKey) && import.FileKey != registration.ModGuid) ||
            !ReferenceEquals(target, handler.GetValue(settings)) || registration.LoadOrder.ToString() != order.GetValue(settings)?.ToString() ||
            import.Import.GetInvocationList().Length != 1 || !ReferenceEquals(import.Import.Target, target)) return false;

        // A single object can implement either interface explicitly with different behavior.
        var legacy = target.GetType().GetInterfaceMap(handler.FieldType);
        var core = target.GetType().GetInterfaceMap(typeof(ICoreSaveHandler));
        if (legacy.InterfaceMethods.Length != core.InterfaceMethods.Length) return false;
        for (var i = 0; i < core.InterfaceMethods.Length; i++)
        {
            var name = core.InterfaceMethods[i].Name;
            var index = Array.FindIndex(legacy.InterfaceMethods, method => method.Name == name);
            if (index < 0 || core.TargetMethods[i] != legacy.TargetMethods[index]) return false;
            if (name == nameof(ICoreSaveHandler.Import) && import.Import.Method != core.TargetMethods[i]) return false;
        }
        return true;
    }

    private static void Restore(string key)
    {
        if (entries == null || !suspended.TryGetValue(key, out var settings)) return;
        if (!entries.Contains(key)) entries.Add(key, settings);
        suspended.Remove(key);
    }

    internal static void Detach()
    {
        if (entries == null) return;
        DspCore.Saves.RegistrationChanged -= Refresh;
        foreach (var key in suspended.Keys.ToArray()) Restore(key);
        entries = null;
    }
}
