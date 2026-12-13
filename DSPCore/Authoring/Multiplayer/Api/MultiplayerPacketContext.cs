namespace DSPCore;

/// <summary>
/// 描述收到 packet 的发送方信息。
/// Describes the sender information of a received packet.
/// </summary>
/// <param name="SenderPlayerId">发送方玩家 ID。Sender player id.</param>
/// <param name="SenderIsHost">发送方是否为主机。Whether the sender is the host.</param>
/// <param name="IsLocalEcho">本次派发是否由本端自己发起。Whether this dispatch was issued by the local side.</param>
public sealed record MultiplayerPacketContext(ushort SenderPlayerId, bool SenderIsHost, bool IsLocalEcho = false)
{
    /// <summary>
    /// 本端本地派发上下文。
    /// Local dispatch context.
    /// </summary>
    public static MultiplayerPacketContext Local { get; } = new(0, false, true);
}
