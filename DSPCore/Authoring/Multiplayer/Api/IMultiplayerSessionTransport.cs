namespace DSPCore;

/// <summary>
/// 在基础发送桥之上提供会话状态和定向发送的联机 transport。
/// Multiplayer transport that adds session state and targeted sends on top of the send bridge.
/// </summary>
internal interface IMultiplayerSessionTransport : IMultiplayerTransport
{
    /// <summary>
    /// 当前会话状态。
    /// Current session state.
    /// </summary>
    MultiplayerSessionState Session { get; }

    /// <summary>
    /// 发送给指定玩家。
    /// Sends to a specific player.
    /// </summary>
    /// <param name="packetId">packet 稳定 ID。Stable packet id.</param>
    /// <param name="payload">负载。Payload.</param>
    /// <param name="playerId">目标玩家 ID。Target player id.</param>
    bool SendPacketToPlayer(string packetId, byte[] payload, ushort playerId);

    /// <summary>
    /// 广播给除指定玩家外的所有玩家。
    /// Broadcasts to all players except the excluded one.
    /// </summary>
    /// <param name="packetId">packet 稳定 ID。Stable packet id.</param>
    /// <param name="payload">负载。Payload.</param>
    /// <param name="excludedPlayerId">被排除的玩家 ID。Excluded player id.</param>
    bool SendPacketToOthers(string packetId, byte[] payload, ushort excludedPlayerId);

    /// <summary>
    /// 当前是否正在处理其他玩家的请求。
    /// Indicates whether a remote player request is currently being handled.
    /// </summary>
    bool IsHandlingRemoteRequest { get; }

    /// <summary>
    /// 正在处理的请求作者玩家 ID；无远端请求时为 0。
    /// Author player id of the request being handled; zero when no remote request is active.
    /// </summary>
    ushort RemoteRequestAuthor { get; }
}
