using System;
using System.Collections.Generic;

namespace DSPCore;

internal static class NewGameRuntime
{
    private const string IdSeparator = ":";
    private static readonly object Sync = new();
    private static readonly List<NewGameToggleEntry> Toggles = new();
    private static readonly Dictionary<string, NewGameToggleEntry> TogglesById = new(StringComparer.Ordinal);
    private static readonly List<NewGameCallbackEntry> Callbacks = new();
    private static int nextToggleOrder;
    private static int nextCallbackOrder;

    internal static string QualifyId(string ownerModGuid, string id)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException("Owner mod GUID cannot be empty.", nameof(ownerModGuid));
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("New-game option ID cannot be empty.", nameof(id));

        var trimmedId = id.Trim();
        return trimmedId.Contains(IdSeparator) ? trimmedId : ownerModGuid.Trim() + IdSeparator + trimmedId;
    }

    internal static NewGameOptionDescriptor RegisterToggle(string ownerModGuid, string id, string title, string tip, bool defaultValue)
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
                if (!existing.UserChanged) existing.Value = defaultValue;
                return descriptor;
            }

            var entry = new NewGameToggleEntry(descriptor, nextToggleOrder++);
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

        lock (Sync)
        {
            if (!TogglesById.TryGetValue(qualifiedId, out var entry)) return false;
            entry.Value = value;
            entry.UserChanged = true;
            return true;
        }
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
                entry.Value = entry.Descriptor.DefaultValue;
                entry.UserChanged = false;
            }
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

    internal static void ResetForTests()
    {
        lock (Sync)
        {
            Toggles.Clear();
            TogglesById.Clear();
            Callbacks.Clear();
            nextToggleOrder = 0;
            nextCallbackOrder = 0;
        }
    }

    private sealed class NewGameToggleEntry
    {
        internal NewGameToggleEntry(NewGameOptionDescriptor descriptor, int order)
        {
            Descriptor = descriptor;
            Order = order;
            Value = descriptor.DefaultValue;
        }

        internal NewGameOptionDescriptor Descriptor { get; set; }

        internal int Order { get; }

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
