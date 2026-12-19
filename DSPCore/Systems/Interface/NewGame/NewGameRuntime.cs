using System;
using System.Collections.Generic;

namespace DSPCore;

internal static class NewGameRuntime
{
    private const string IdSeparator = ":";
    private static readonly object Sync = new();
    private static readonly List<NewGameToggleEntry> Toggles = new();
    private static readonly Dictionary<string, NewGameToggleEntry> TogglesById = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> ModTitles = new(StringComparer.Ordinal);
    private static readonly List<NewGameCallbackEntry> Callbacks = new();
    private static int nextToggleOrder;
    private static int nextCallbackOrder;

    internal static void RegisterModTitle(string ownerModGuid, string title)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException("Owner mod GUID cannot be empty.", nameof(ownerModGuid));
        if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("Mod title cannot be empty.", nameof(title));

        lock (Sync)
        {
            ModTitles[ownerModGuid.Trim()] = title.Trim();
        }
    }

    internal static string ResolveModTitle(string ownerModGuid)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) return string.Empty;
        var guid = ownerModGuid.Trim();

        lock (Sync)
        {
            if (ModTitles.TryGetValue(guid, out var explicitTitle) && !string.IsNullOrWhiteSpace(explicitTitle))
            {
                return explicitTitle;
            }
        }

        return ModDisplayNameRegistry.Resolve(guid);
    }

    internal static string QualifyId(string ownerModGuid, string id)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException("Owner mod GUID cannot be empty.", nameof(ownerModGuid));
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("New-game option ID cannot be empty.", nameof(id));

        var trimmedId = id.Trim();
        return trimmedId.Contains(IdSeparator) ? trimmedId : ownerModGuid.Trim() + IdSeparator + trimmedId;
    }

    internal static NewGameOptionDescriptor RegisterToggle(
        string ownerModGuid,
        string id,
        string title,
        string tip,
        bool defaultValue,
        Func<bool>? defaultValueProvider = null,
        Action<bool>? onChanged = null)
    {
        var qualifiedId = QualifyId(ownerModGuid, id);
        if (title == null) throw new ArgumentNullException(nameof(title));

        var descriptor = new NewGameOptionDescriptor(ownerModGuid.Trim(), qualifiedId, title, tip ?? string.Empty, defaultValue);
        lock (Sync)
        {
            if (TogglesById.TryGetValue(qualifiedId, out var existing))
            {
                // 重复注册保持原有顺序，玩家已改动的取值不被重置。
                existing.Descriptor = descriptor;
                existing.DefaultValueProvider = defaultValueProvider;
                existing.OnChanged = onChanged;
                if (!existing.UserChanged) existing.Value = ResolveDefaultValue(existing);
                return descriptor;
            }

            var entry = new NewGameToggleEntry(descriptor, nextToggleOrder++, defaultValueProvider, onChanged);
            Toggles.Add(entry);
            TogglesById.Add(qualifiedId, entry);
            return descriptor;
        }
    }

    internal static bool IsEnabled(string qualifiedId)
    {
        if (string.IsNullOrEmpty(qualifiedId)) return false;

        lock (Sync)
        {
            return TogglesById.TryGetValue(qualifiedId, out var entry) && entry.Value;
        }
    }

    internal static bool SetEnabled(string qualifiedId, bool value)
    {
        if (string.IsNullOrEmpty(qualifiedId)) return false;

        Action<bool>? onChanged;
        lock (Sync)
        {
            if (!TogglesById.TryGetValue(qualifiedId, out var entry)) return false;
            entry.Value = value;
            entry.UserChanged = true;
            onChanged = entry.OnChanged;
        }

        if (onChanged != null)
        {
            try
            {
                onChanged(value);
            }
            catch (Exception ex)
            {
                DspCore.Logger?.LogWarning("New-game option change callback failed for " + qualifiedId + ": " + ex.Message);
            }
        }

        return true;
    }

    internal static void RegisterCallback(string ownerModGuid, Action<GameData> callback)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException("Owner mod GUID cannot be empty.", nameof(ownerModGuid));
        if (callback == null) throw new ArgumentNullException(nameof(callback));

        lock (Sync)
        {
            Callbacks.Add(new NewGameCallbackEntry(ownerModGuid.Trim(), callback, nextCallbackOrder++));
        }
    }

    internal static void OnNewGame(GameData game)
    {
        var demo = DSPGame.LoadDemoIndex > 0 || DSPGame.IsMenuDemo || DSPGame.IsCombatCutscene;
        RunNewGameCallbacks(game, demo, !string.IsNullOrEmpty(DSPGame.LoadFile),
            (owner, ex) => DspCore.Errors.ReportException(owner, ex, new ErrorDiagnosticContext(Note: "New-game callback failed.")));
    }

    internal static int RunNewGameCallbacks(GameData gameData, bool isDemo, bool isLoading, Action<string, Exception>? onError = null)
    {
        if (gameData == null) throw new ArgumentNullException(nameof(gameData));
        // 演示与读档不走新游戏流程，避免误触发新游戏回调。
        if (isDemo || isLoading) return 0;

        NewGameCallbackEntry[] snapshot;
        lock (Sync)
        {
            snapshot = Callbacks.ToArray();
        }

        var invoked = 0;
        for (var i = 0; i < snapshot.Length; i++)
        {
            var entry = snapshot[i];
            try
            {
                entry.Callback(gameData);
                invoked++;
            }
            catch (Exception ex)
            {
                onError?.Invoke(entry.OwnerModGuid, ex);
            }
        }

        return invoked;
    }

    internal static void ResetForNewGalaxySelect()
    {
        lock (Sync)
        {
            for (var i = 0; i < Toggles.Count; i++)
            {
                var entry = Toggles[i];
                entry.Value = ResolveDefaultValue(entry);
                entry.UserChanged = false;
            }
        }
    }

    internal static void ResetAllToDefaults()
    {
        List<(Action<bool> Callback, bool Value, string Id)>? notifications = null;
        lock (Sync)
        {
            for (var i = 0; i < Toggles.Count; i++)
            {
                var entry = Toggles[i];
                var target = entry.Descriptor.DefaultValue;
                if (entry.Value != target)
                {
                    entry.Value = target;
                    if (entry.OnChanged != null)
                    {
                        notifications ??= new();
                        notifications.Add((entry.OnChanged, target, entry.Descriptor.Id));
                    }
                }
                entry.UserChanged = false;
            }
        }

        if (notifications == null) return;
        for (var i = 0; i < notifications.Count; i++)
        {
            try
            {
                notifications[i].Callback(notifications[i].Value);
            }
            catch (Exception ex)
            {
                DspCore.Logger?.LogWarning("New-game option reset callback failed for " + notifications[i].Id + ": " + ex.Message);
            }
        }
    }

    internal static int CountEnabled()
    {
        lock (Sync)
        {
            var count = 0;
            for (var i = 0; i < Toggles.Count; i++)
            {
                if (Toggles[i].Value) count++;
            }
            return count;
        }
    }

    internal static NewGameToggleState[] GetToggleStates()
    {
        lock (Sync)
        {
            var states = new NewGameToggleState[Toggles.Count];
            for (var i = 0; i < Toggles.Count; i++)
            {
                var entry = Toggles[i];
                states[i] = new NewGameToggleState(entry.Descriptor.Id, entry.Descriptor.Title, entry.Descriptor.Tip, entry.Value);
            }

            return states;
        }
    }

    internal static NewGameModGroup[] GetModGroups()
    {
        List<string> modOrder;
        Dictionary<string, List<NewGameToggleState>> grouped;

        lock (Sync)
        {
            if (Toggles.Count == 0) return Array.Empty<NewGameModGroup>();

            modOrder = new List<string>();
            grouped = new Dictionary<string, List<NewGameToggleState>>(StringComparer.Ordinal);
            for (var i = 0; i < Toggles.Count; i++)
            {
                var entry = Toggles[i];
                var owner = entry.Descriptor.OwnerModGuid;
                if (!grouped.TryGetValue(owner, out var list))
                {
                    list = new List<NewGameToggleState>();
                    grouped[owner] = list;
                    modOrder.Add(owner);
                }

                list.Add(new NewGameToggleState(entry.Descriptor.Id, entry.Descriptor.Title, entry.Descriptor.Tip, entry.Value));
            }
        }

        var result = new NewGameModGroup[modOrder.Count];
        for (var i = 0; i < modOrder.Count; i++)
        {
            var owner = modOrder[i];
            result[i] = new NewGameModGroup(owner, ResolveModTitle(owner), grouped[owner].ToArray());
        }

        return result;
    }

    internal static void ResetForTests()
    {
        lock (Sync)
        {
            Toggles.Clear();
            TogglesById.Clear();
            ModTitles.Clear();
            Callbacks.Clear();
            nextToggleOrder = 0;
            nextCallbackOrder = 0;
        }
        ModDisplayNameRegistry.ResetForTests();
    }

    private static bool ResolveDefaultValue(NewGameToggleEntry entry)
    {
        if (entry.DefaultValueProvider != null)
        {
            try
            {
                return entry.DefaultValueProvider();
            }
            catch
            {
                // Fall back to descriptor default if provider throws.
            }
        }

        return entry.Descriptor.DefaultValue;
    }

    private sealed class NewGameToggleEntry
    {
        internal NewGameToggleEntry(
            NewGameOptionDescriptor descriptor,
            int order,
            Func<bool>? defaultValueProvider,
            Action<bool>? onChanged)
        {
            Descriptor = descriptor;
            Order = order;
            DefaultValueProvider = defaultValueProvider;
            OnChanged = onChanged;
            Value = ResolveDefaultValue(this);
        }

        internal NewGameOptionDescriptor Descriptor { get; set; }

        internal int Order { get; }

        internal Func<bool>? DefaultValueProvider { get; set; }

        internal Action<bool>? OnChanged { get; set; }

        internal bool Value { get; set; }

        internal bool UserChanged { get; set; }
    }

    private sealed class NewGameCallbackEntry
    {
        internal NewGameCallbackEntry(string ownerModGuid, Action<GameData> callback, int order)
        {
            OwnerModGuid = ownerModGuid;
            Callback = callback;
            Order = order;
        }

        internal string OwnerModGuid { get; }

        internal Action<GameData> Callback { get; }

        internal int Order { get; }
    }
}
