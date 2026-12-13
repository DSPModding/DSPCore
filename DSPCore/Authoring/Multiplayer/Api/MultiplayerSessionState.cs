using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 描述联机 transport 上报的会话状态。
/// Describes the session state reported by a multiplayer transport.
/// </summary>
/// <param name="IsActive">是否处于联机会话中。Whether a multiplayer session is active.</param>
/// <param name="IsHost">本端是否为主机。Whether the local side is the host.</param>
/// <param name="IsClient">本端是否为客户端。Whether the local side is a client.</param>
/// <param name="LocalPlayerId">本端玩家 ID。Local player id.</param>
/// <param name="Players">已连接玩家 ID 快照。Snapshot of connected player ids.</param>
public sealed record MultiplayerSessionState(
    bool IsActive,
    bool IsHost,
    bool IsClient,
    ushort LocalPlayerId,
    IReadOnlyList<ushort> Players)
{
    /// <summary>
    /// 单机状态。
    /// Single-player state.
    /// </summary>
    public static MultiplayerSessionState Inactive { get; } = new(false, false, false, 0, Array.Empty<ushort>());
}
