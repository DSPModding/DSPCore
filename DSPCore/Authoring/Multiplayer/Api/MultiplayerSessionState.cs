using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>描述当前联机会话快照。Describes the current multiplayer session snapshot.</summary>
public sealed record MultiplayerSessionState
{
    internal MultiplayerSessionState(bool IsActive, bool IsHost, bool IsClient, ushort LocalPlayerId, IReadOnlyList<ushort> Players)
    {
        this.IsActive = IsActive;
        this.IsHost = IsHost;
        this.IsClient = IsClient;
        this.LocalPlayerId = LocalPlayerId;
        this.Players = Players;
    }

    /// <summary>是否处于联机会话中。Indicates whether a multiplayer session is active.</summary>
    public bool IsActive { get; }

    /// <summary>本端是否为主机。Indicates whether the local side is the host.</summary>
    public bool IsHost { get; }

    /// <summary>本端是否为客户端。Indicates whether the local side is a client.</summary>
    public bool IsClient { get; }

    /// <summary>本端玩家编号，尚未分配时为零。Gets the local player ID, or zero until assigned.</summary>
    public ushort LocalPlayerId { get; internal init; }

    /// <summary>已连接玩家编号快照。Gets the snapshot of connected player IDs.</summary>
    public IReadOnlyList<ushort> Players { get; internal init; }

    /// <summary>单机状态。Gets the single-player state.</summary>
    public static MultiplayerSessionState Inactive { get; } = new(false, false, false, 0, Array.Empty<ushort>());
}
