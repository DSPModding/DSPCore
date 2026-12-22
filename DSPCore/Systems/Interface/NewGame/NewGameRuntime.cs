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

    internal static string QualifyId(string ownerModGuid, string id)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException("Owner mod GUID cannot be empty.", nameof(ownerModGuid));
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("New-game option ID cannot be empty.", nameof(id));

        var owner = ownerModGuid.Trim();
        var trimmedId = id.Trim();
        var separatorIndex = trimmedId.IndexOf(IdSeparator, StringComparison.Ordinal);
        if (separatorIndex < 0) return owner + IdSeparator + trimmedId;

        var prefix = trimmedId.Substring(0, separatorIndex);
        if (!string.Equals(prefix, owner, StringComparison.Ordinal))
        {
            throw new ArgumentException("New-game option ID prefix must match the owning mod GUID.", nameof(id));
        }
        if (separatorIndex == trimmedId.Length - 1)
        {
            throw new ArgumentException("New-game option ID cannot end with ':' after the mod prefix.", nameof(id));
        }

        return trimmedId;
    }

    internal static NewGameControl RegisterControl(string owner, string id, string title, string tip, NewGameControl control)
    {
        var key = QualifyId(owner, id);
        if (title == null) throw new ArgumentNullException(nameof(title));
        lock (Sync)
        {
            if (TogglesById.TryGetValue(key, out var existing))
            {
                var old = existing.Control;
                if (old == null || old.Type != control.Type || old.Minimum != control.Minimum || old.Maximum != control.Maximum ||
                    old.Default != control.Default || existing.Descriptor.Title != title || existing.Descriptor.Tip != (tip ?? string.Empty) ||
                    !System.Linq.Enumerable.SequenceEqual(old.Labels ?? Array.Empty<string>(), control.Labels ?? Array.Empty<string>()))
                    throw new InvalidOperationException("Conflicting new-game option: " + key);
                return old;
            }
            var descriptor = new NewGameOptionDescriptor(owner.Trim(), key, title, tip ?? string.Empty, false);
            control.Id = key;
            var entry = new NewGameToggleEntry(descriptor, nextToggleOrder++, null, false) { Control = control };
            Toggles.Add(entry);
            TogglesById.Add(key, entry);
            return control;
        }
    }

    internal static NewGameOptionDescriptor RegisterToggle(
        string ownerModGuid,
        string id,
        string title,
        string tip,
        bool defaultValue,
        Func<bool>? defaultValueProvider = null)
    {
        var qualifiedId = QualifyId(ownerModGuid, id);
        if (title == null) throw new ArgumentNullException(nameof(title));

        // 默认值提供方在锁外只求值一次，异常统一回退到传入的默认值。
        var resolvedDefault = ResolveDefaultValue(qualifiedId, defaultValueProvider, defaultValue);
        var descriptor = new NewGameOptionDescriptor(ownerModGuid.Trim(), qualifiedId, title, tip ?? string.Empty, resolvedDefault);
        lock (Sync)
        {
            if (TogglesById.TryGetValue(qualifiedId, out var existing))
            {
                if (existing.Control != null) throw new InvalidOperationException("Conflicting new-game option: " + qualifiedId);
                // 重复注册保持原有顺序，玩家已改动的取值不被重置。
                existing.Descriptor = descriptor;
                existing.DefaultValueProvider = defaultValueProvider;
                existing.Revision++;
                if (!existing.UserChanged) existing.Value = resolvedDefault;
                return descriptor;
            }

            var entry = new NewGameToggleEntry(descriptor, nextToggleOrder++, defaultValueProvider, resolvedDefault);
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

        ChangeNotification? notification;
        lock (Sync)
        {
            if (!TogglesById.TryGetValue(qualifiedId, out var entry) || entry.Control != null) return false;
            entry.UserChanged = true;
            if (entry.Value == value) return true;
            entry.Value = value;
            entry.Revision++;
            notification = SnapshotChange(entry);
        }
        notification?.Dispatch();
        return true;
    }

    internal static void SetControl(NewGameControl control, float value)
    {
        ChangeNotification? notification;
        lock (Sync)
        {
            if (!TogglesById.TryGetValue(control.Id, out var entry) || !ReferenceEquals(entry.Control, control)
                || !control.TrySetValue(value)) return;
            entry.Revision++;
            notification = SnapshotChange(entry);
        }
        notification?.Dispatch();
    }

    internal static IDisposable Subscribe(string id, Action callback)
    {
        lock (Sync)
        {
            var entry = TogglesById[id];
            var subscription = new ChangeSubscription(entry, callback);
            (entry.Subscriptions ??= new()).Add(subscription);
            return subscription;
        }
    }

    private static ChangeNotification? SnapshotChange(NewGameToggleEntry entry)
    {
        return entry.Subscriptions is { Count: > 0 } subscriptions
            ? new ChangeNotification(entry, entry.Revision, subscriptions.ToArray())
            : null;
    }

    internal static IDisposable RegisterCallback(string ownerModGuid, Action<GameData> callback)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException("Owner mod GUID cannot be empty.", nameof(ownerModGuid));
        if (callback == null) throw new ArgumentNullException(nameof(callback));

        lock (Sync)
        {
            var entry = new NewGameCallbackEntry(ownerModGuid.Trim(), callback);
            Callbacks.Add(entry);
            return entry;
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
        ResetToggles(notifyOnChanged: false);
    }

    internal static void ResetAllToDefaults()
    {
        ResetToggles(notifyOnChanged: true);
    }

    private static void ResetToggles(bool notifyOnChanged)
    {
        ResetTarget[] snapshots;
        lock (Sync)
        {
            if (Toggles.Count == 0) return;
            snapshots = new ResetTarget[Toggles.Count];
            for (var i = 0; i < Toggles.Count; i++)
            {
                var entry = Toggles[i];
                snapshots[i] = new ResetTarget(entry, entry.Revision, entry.Descriptor.Id, entry.Descriptor.DefaultValue, entry.DefaultValueProvider);
            }
        }

        // 提供方在锁外求值，避免持锁调用外部委托并允许重入其他新游戏选项入口。
        for (var i = 0; i < snapshots.Length; i++)
        {
            var snapshot = snapshots[i];
            snapshot.Value = ResolveDefaultValue(snapshot.Id, snapshot.Provider, snapshot.Fallback);
        }

        List<ChangeNotification>? notifications = null;
        lock (Sync)
        {
            for (var i = 0; i < snapshots.Length; i++)
            {
                var snapshot = snapshots[i];
                var entry = snapshot.Entry;
                if (!TogglesById.TryGetValue(snapshot.Id, out var current) || !ReferenceEquals(current, entry) || entry.Revision != snapshot.Revision) continue;

                var changed = entry.Control is { } control
                    ? control.TrySetValue(control.Default)
                    : entry.Value != snapshot.Value;
                entry.Value = snapshot.Value;
                entry.UserChanged = false;
                entry.Revision++;
                if (changed && notifyOnChanged && SnapshotChange(entry) is { } notification)
                {
                    (notifications ??= new()).Add(notification);
                }
            }
        }

        if (notifications == null) return;
        foreach (var notification in notifications) notification.Dispatch();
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
                states[i] = new NewGameToggleState(entry.Descriptor.Id, entry.Descriptor.Title, entry.Descriptor.Tip, entry.Value, entry.Control);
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

                list.Add(new NewGameToggleState(entry.Descriptor.Id, entry.Descriptor.Title, entry.Descriptor.Tip, entry.Value, entry.Control));
            }
        }

        var result = new NewGameModGroup[modOrder.Count];
        for (var i = 0; i < modOrder.Count; i++)
        {
            var owner = modOrder[i];
            result[i] = new NewGameModGroup(owner, ModDisplayNameRegistry.Resolve(owner), grouped[owner].ToArray());
        }

        return result;
    }

    internal static void ResetForTests()
    {
        lock (Sync)
        {
            Toggles.Clear();
            TogglesById.Clear();
            Callbacks.Clear();
            nextToggleOrder = 0;
        }
        ModDisplayNameRegistry.ResetForTests();
    }

    private static bool ResolveDefaultValue(string qualifiedId, Func<bool>? defaultValueProvider, bool fallbackDefault)
    {
        if (defaultValueProvider == null) return fallbackDefault;
        try
        {
            return defaultValueProvider();
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning("New-game option default provider failed for " + qualifiedId + ": " + ex.Message);
            return fallbackDefault;
        }
    }

    private sealed class NewGameToggleEntry
    {
        internal NewGameToggleEntry(
            NewGameOptionDescriptor descriptor,
            int order,
            Func<bool>? defaultValueProvider,
            bool resolvedDefault)
        {
            Descriptor = descriptor;
            Order = order;
            DefaultValueProvider = defaultValueProvider;
            Value = resolvedDefault;
        }

        internal NewGameControl? Control { get; init; }

        internal NewGameOptionDescriptor Descriptor { get; set; }

        internal int Order { get; }

        internal int Revision { get; set; }

        internal Func<bool>? DefaultValueProvider { get; set; }

        internal List<ChangeSubscription>? Subscriptions { get; set; }

        internal bool Value { get; set; }

        internal bool UserChanged { get; set; }
    }

    private sealed class ChangeSubscription : IDisposable
    {
        private NewGameToggleEntry? entry;
        internal Action? Callback { get; private set; }

        internal ChangeSubscription(NewGameToggleEntry entry, Action callback)
        {
            this.entry = entry;
            Callback = callback;
        }

        public void Dispose()
        {
            lock (Sync)
            {
                entry?.Subscriptions?.Remove(this);
                entry = null;
                Callback = null;
            }
        }
    }

    private readonly record struct ChangeNotification(NewGameToggleEntry Entry, int Revision, ChangeSubscription[] Subscriptions)
    {
        internal void Dispatch()
        {
            var id = Entry.Descriptor.Id;
            foreach (var subscription in Subscriptions)
            {
                Action? callback;
                lock (Sync)
                {
                    // A previous listener may have replaced this selection or disposed the next subscription.
                    if (Entry.Revision != Revision || !TogglesById.TryGetValue(id, out var current) || !ReferenceEquals(current, Entry)) return;
                    callback = subscription.Callback;
                }
                try
                {
                    callback?.Invoke();
                }
                catch (Exception ex)
                {
                    DspCore.Logger?.LogWarning("New-game option change callback failed for " + id + ": " + ex.Message);
                }
            }
        }
    }

    private sealed class ResetTarget
    {
        internal ResetTarget(NewGameToggleEntry entry, int revision, string id, bool fallback, Func<bool>? provider)
        {
            Entry = entry;
            Revision = revision;
            Id = id;
            Fallback = fallback;
            Provider = provider;
        }

        internal NewGameToggleEntry Entry { get; }

        internal int Revision { get; }

        internal string Id { get; }

        internal bool Fallback { get; }

        internal Func<bool>? Provider { get; }

        internal bool Value { get; set; }
    }

    private sealed class NewGameCallbackEntry : IDisposable
    {
        internal NewGameCallbackEntry(string ownerModGuid, Action<GameData> callback)
        {
            OwnerModGuid = ownerModGuid;
            Callback = callback;
        }

        internal string OwnerModGuid { get; }

        internal Action<GameData> Callback { get; }

        public void Dispose()
        {
            lock (Sync) Callbacks.Remove(this);
        }
    }
}
