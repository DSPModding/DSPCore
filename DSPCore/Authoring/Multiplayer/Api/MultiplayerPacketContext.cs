namespace DSPCore;

/// <summary>描述收到的数据包的发送方。Describes the sender of a received packet.</summary>
public sealed record MultiplayerPacketContext
{
    internal MultiplayerPacketContext(ushort SenderPlayerId, bool SenderIsHost, bool IsLocalEcho = false)
    {
        this.SenderPlayerId = SenderPlayerId;
        this.SenderIsHost = SenderIsHost;
        this.IsLocalEcho = IsLocalEcho;
    }

    /// <summary>发送方玩家编号，未知时为零。Gets the sender's player ID, or zero if unknown.</summary>
    public ushort SenderPlayerId { get; }

    /// <summary>发送方是否为主机。Indicates whether the sender is the host.</summary>
    public bool SenderIsHost { get; }

    /// <summary>是否由本端发起本次派发。Indicates whether this dispatch originated locally.</summary>
    public bool IsLocalEcho { get; }

    internal static MultiplayerPacketContext Local { get; } = new(0, false, true);
}
