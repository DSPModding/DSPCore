using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 保存可选联机会话状态、远端请求上下文和事件订阅。
/// Stores optional multiplayer session state, remote request context, and event subscriptions.
/// </summary>
internal static class MultiplayerSessionRegistry
{
    private static readonly List<Action<MultiplayerSessionState>> SessionChangedHandlers = new();
    private static readonly List<Action<ushort>> PlayerJoinedHandlers = new();
    private static readonly List<Action<ushort>> PlayerLeftHandlers = new();

    internal static readonly List<Action<int>> PlanetRequested = new();
    internal static readonly List<Action<int>> PlanetFinished = new();

    private static volatile MultiplayerSessionState session = MultiplayerSessionState.Inactive;
    private static readonly MultiplayerSessionState JoiningClient = new(true, false, true, 0, Array.Empty<ushort>());
    [ThreadStatic] private static bool importingJoin;
    public static MultiplayerSessionState Session => importingJoin && session is { IsActive: false } ? JoiningClient : session;

    internal static void ImportAsClient(Action import)
    {
        if (importingJoin) throw new InvalidOperationException("Nested join settings import.");
        importingJoin = true;
        try { import(); }
        finally { importingJoin = false; }
    }
    public static IMultiplayerSessionTransport? SessionTransport => MultiplayerRuntime.SessionTransport;

    public static bool IsHandlingRemoteRequest => SessionTransport?.IsHandlingRemoteRequest == true;

    public static ushort RemoteRequestAuthor => SessionTransport?.RemoteRequestAuthor ?? 0;

    public static void OnSessionChanged(Action<MultiplayerSessionState> handler)
    {
        if (handler != null)
        {
            lock (SessionChangedHandlers) SessionChangedHandlers.Add(handler);
        }
    }

    public static bool OffSessionChanged(Action<MultiplayerSessionState> handler)
    {
        lock (SessionChangedHandlers) return SessionChangedHandlers.Remove(handler);
    }

    public static void OnPlayerJoined(Action<ushort> handler)
    {
        if (handler != null)
        {
            lock (PlayerJoinedHandlers) PlayerJoinedHandlers.Add(handler);
        }
    }

    public static bool OffPlayerJoined(Action<ushort> handler)
    {
        lock (PlayerJoinedHandlers) return PlayerJoinedHandlers.Remove(handler);
    }

    public static void OnPlayerLeft(Action<ushort> handler)
    {
        if (handler != null)
        {
            lock (PlayerLeftHandlers) PlayerLeftHandlers.Add(handler);
        }
    }

    public static bool OffPlayerLeft(Action<ushort> handler)
    {
        lock (PlayerLeftHandlers) return PlayerLeftHandlers.Remove(handler);
    }

    public static void NotifySessionChanged(MultiplayerSessionState state)
    {
        state ??= MultiplayerSessionState.Inactive;
        session = state;
        if (!state.IsActive || !state.IsClient) MultiplayerRuntime.ClearPlanetLoads();
        if (!state.IsActive) MultiplayerRuntime.ClearJoinStates();
        Invoke(SessionChangedHandlers, state, "session");
    }

    public static void NotifyPlayerJoined(ushort playerId)
    {
        Invoke(PlayerJoinedHandlers, playerId, $"player {playerId} joined");
    }

    public static void NotifyPlayerLeft(ushort playerId)
    {
        Invoke(PlayerLeftHandlers, playerId, $"player {playerId} left");
    }

    internal static void Invoke<T>(List<Action<T>> handlers, T value, string context)
    {
        Action<T>[] snapshot;
        lock (handlers)
        {
            if (handlers.Count == 0)
            {
                return;
            }

            snapshot = handlers.ToArray();
        }

        foreach (var handler in snapshot)
        {
            try
            {
                handler(value);
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException("DSPCore.Multiplayer", ex);
                DspCore.Logger?.LogError($"DSPCore multiplayer {context} handler failed: {ex}");
            }
        }
    }
}
