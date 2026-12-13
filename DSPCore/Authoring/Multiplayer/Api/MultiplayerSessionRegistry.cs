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

    public static IMultiplayerSessionTransport? SessionTransport { get; set; }

    public static MultiplayerSessionState Session { get; set; } = MultiplayerSessionState.Inactive;

    public static bool IsHandlingRemoteRequest => SessionTransport?.IsHandlingRemoteRequest == true;

    public static ushort RemoteRequestAuthor => SessionTransport?.RemoteRequestAuthor ?? 0;

    public static void OnSessionChanged(Action<MultiplayerSessionState> handler)
    {
        if (handler != null)
        {
            lock (SessionChangedHandlers) SessionChangedHandlers.Add(handler);
        }
    }

    public static void OnPlayerJoined(Action<ushort> handler)
    {
        if (handler != null)
        {
            lock (PlayerJoinedHandlers) PlayerJoinedHandlers.Add(handler);
        }
    }

    public static void OnPlayerLeft(Action<ushort> handler)
    {
        if (handler != null)
        {
            lock (PlayerLeftHandlers) PlayerLeftHandlers.Add(handler);
        }
    }

    public static void NotifySessionChanged(MultiplayerSessionState state)
    {
        Session = state ?? MultiplayerSessionState.Inactive;
        Invoke(SessionChangedHandlers, Session, "session");
    }

    public static void NotifyPlayerJoined(ushort playerId)
    {
        Invoke(PlayerJoinedHandlers, playerId, $"player {playerId} joined");
    }

    public static void NotifyPlayerLeft(ushort playerId)
    {
        Invoke(PlayerLeftHandlers, playerId, $"player {playerId} left");
    }

    private static void Invoke<T>(List<Action<T>> handlers, T value, string context)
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
