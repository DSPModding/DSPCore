using System;
using System.Collections.Generic;
using System.Threading;

namespace DSPCore;

/// <summary>
/// 保存可选联机会话状态、远端请求上下文和事件订阅。
/// Stores optional multiplayer session state, remote request context, and event subscriptions.
/// </summary>
internal static class MultiplayerSessionRegistry
{
    private static readonly MultiplayerEventHandlers<MultiplayerSessionState> SessionChanged = new();
    private static readonly MultiplayerEventHandlers<ushort> PlayerJoined = new();
    private static readonly MultiplayerEventHandlers<ushort> PlayerLeft = new();
    private static readonly MultiplayerEventHandlers<int> PlanetRequested = new();
    private static readonly MultiplayerEventHandlers<int> PlanetFinished = new();

    private static volatile MultiplayerSessionState session = MultiplayerSessionState.Inactive;
    private static readonly MultiplayerSessionState JoiningClient = new(true, false, true, 0, Array.Empty<ushort>());
    [ThreadStatic] private static bool importingJoin;
    internal static MultiplayerSessionState Session => importingJoin && session is { IsActive: false } ? JoiningClient : session;

    internal static void ImportAsClient(Action import)
    {
        if (importingJoin) throw new InvalidOperationException("Nested join settings import.");
        importingJoin = true;
        try { import(); }
        finally { importingJoin = false; }
    }
    internal static IMultiplayerSessionTransport? SessionTransport => MultiplayerRuntime.SessionTransport;

    internal static bool IsHandlingRemoteRequest => SessionTransport?.IsHandlingRemoteRequest == true;

    internal static ushort RemoteRequestAuthor => SessionTransport?.RemoteRequestAuthor ?? 0;

    internal static IDisposable OnSessionChanged(Action<MultiplayerSessionState> handler) => SessionChanged.Add(handler);

    internal static IDisposable OnPlayerJoined(Action<ushort> handler) => PlayerJoined.Add(handler);

    internal static IDisposable OnPlayerLeft(Action<ushort> handler) => PlayerLeft.Add(handler);

    internal static IDisposable OnPlanetLoadRequest(Action<int> handler) => PlanetRequested.Add(handler);

    internal static IDisposable OnPlanetLoadFinished(Action<int> handler) => PlanetFinished.Add(handler);

    internal static void NotifySessionChanged(MultiplayerSessionState state)
    {
        state = state?.CapturePlayers() ?? MultiplayerSessionState.Inactive;
        session = state;
        if (!state.IsActive || !state.IsClient) MultiplayerRuntime.ClearPlanetLoads();
        if (!state.IsActive) MultiplayerRuntime.ClearJoinStates();
        SessionChanged.Invoke(state, "session");
    }

    internal static void NotifyPlayerJoined(ushort playerId) => PlayerJoined.Invoke(playerId, $"player {playerId} joined");

    // Track player reuse without a permanent event subscription for every request stream.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<ushort, int> Visits = new();
    internal static int PlayerVisit(ushort playerId) => Visits.TryGetValue(playerId, out int visit) ? visit : 0;

    internal static void NotifyPlayerLeft(ushort playerId)
    {
        Visits.AddOrUpdate(playerId, 1, (_, previous) => unchecked(previous + 1));
        PlayerLeft.Invoke(playerId, $"player {playerId} left");
    }

    internal static void NotifyPlanetLoadRequest(int planetId) => PlanetRequested.Invoke(planetId, "planet load request");

    internal static void NotifyPlanetLoadFinished(int planetId) => PlanetFinished.Invoke(planetId, "planet load finished");
}

internal sealed class MultiplayerEventHandlers<T>
{
    private readonly object gate = new();
    private readonly List<Entry> entries = new();
    private volatile Action<T>[] snapshot = Array.Empty<Action<T>>();
    private readonly bool splitMulticast;

    internal MultiplayerEventHandlers(bool splitMulticast = false) => this.splitMulticast = splitMulticast;

    internal Action<T>[] Snapshot => snapshot;

    internal IDisposable Add(Action<T> handler)
    {
        if (handler == null) throw new ArgumentNullException(nameof(handler));
        var entry = new Entry(this, handler);
        lock (gate)
        {
            entries.Add(entry);
            snapshot = BuildSnapshot();
        }
        return entry;
    }

    internal void Invoke(T value, string context)
    {
        var handlers = snapshot;
        for (var i = 0; i < handlers.Length; i++)
        {
            try { handlers[i](value); }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException("DSPCore.Multiplayer", ex);
                DspCore.Logger?.LogError($"DSPCore multiplayer {context} handler failed: {ex}");
            }
        }
    }

    private void Remove(Entry entry)
    {
        lock (gate)
        {
            if (entries.Remove(entry))
                snapshot = BuildSnapshot();
        }
    }

    private Action<T>[] BuildSnapshot()
    {
        if (!splitMulticast) return entries.ConvertAll(item => item.Handler).ToArray();

        // SyncedValue checks reentry and isolates errors between individual delegates.
        var handlers = new List<Action<T>>();
        foreach (var entry in entries)
            foreach (Action<T> handler in entry.Handler.GetInvocationList())
                handlers.Add(handler);
        return handlers.ToArray();
    }

    private sealed class Entry : IDisposable
    {
        private readonly MultiplayerEventHandlers<T> owner;
        private int disposed;
        internal Action<T> Handler { get; }

        internal Entry(MultiplayerEventHandlers<T> owner, Action<T> handler)
        {
            this.owner = owner;
            Handler = handler;
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            owner.Remove(this);
        }
    }
}
