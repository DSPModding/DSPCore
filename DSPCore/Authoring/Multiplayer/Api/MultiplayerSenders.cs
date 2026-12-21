using System;
using System.IO;

namespace DSPCore;

/// <summary>将数据包目标和所需编号绑定在一起。Pairs a packet destination with its required ID.</summary>
public readonly struct PacketTarget
{
    private PacketTarget(MultiplayerSendTarget kind, int id = 0) => (Kind, Id) = (kind, id);

    internal MultiplayerSendTarget Kind { get; }
    internal int Id { get; }

    /// <summary>默认向全体广播。Broadcasts to all peers by default.</summary>
    public static PacketTarget All => default;

    /// <summary>只发送给主机。Sends only to the host.</summary>
    public static PacketTarget Host => new(MultiplayerSendTarget.Host);

    /// <summary>发送给本地星球。Sends to the local planet.</summary>
    public static PacketTarget LocalPlanet => new(MultiplayerSendTarget.LocalPlanet);

    /// <summary>发送给本地恒星。Sends to the local star.</summary>
    public static PacketTarget LocalStar => new(MultiplayerSendTarget.LocalStar);

    /// <summary>发送给指定星球。Sends to the specified planet.</summary>
    public static PacketTarget Planet(int planetId) => new(MultiplayerSendTarget.Planet, planetId);

    /// <summary>发送给指定恒星。Sends to the specified star.</summary>
    public static PacketTarget Star(int starId) => new(MultiplayerSendTarget.Star, starId);
}

/// <summary>向指定范围或玩家发送同一协议的数据包。Sends a single packet protocol to an area or player.</summary>
public sealed class PacketSender
{
    private readonly string packetId;

    internal PacketSender(string packetId) => this.packetId = packetId;

    /// <summary>广播已编码的负载。Broadcasts an encoded payload.</summary>
    public bool Send(byte[] payload) => Send(PacketTarget.All, payload);

    /// <summary>写入并广播负载。Writes and broadcasts a payload.</summary>
    public bool Send(Action<BinaryWriter> write) => Send(PacketTarget.All, write);

    /// <summary>向指定目标发送已编码的负载。Sends an encoded payload to the specified destination.</summary>
    public bool Send(PacketTarget target, byte[] payload) => Multiplayer.SendPacket(packetId, payload, target.Kind, target.Id);

    /// <summary>写入并发送到指定目标。Writes and sends to the specified destination.</summary>
    public bool Send(PacketTarget target, Action<BinaryWriter> write) => Send(target, Multiplayer.Write(write));

    /// <summary>主机发送给指定玩家。Sends from the host to one player.</summary>
    public bool SendToPlayer(ushort playerId, byte[] payload) => Multiplayer.SendPacketToPlayer(playerId, packetId, payload);

    /// <summary>主机写入并发送给指定玩家。Writes and sends from the host to one player.</summary>
    public bool SendToPlayer(ushort playerId, Action<BinaryWriter> write) => SendToPlayer(playerId, Multiplayer.Write(write));

    /// <summary>主机向指定玩家以外的其他玩家广播。Broadcasts from the host to everyone except the specified player.</summary>
    public bool SendToOthers(ushort excludedPlayerId, byte[] payload) => Multiplayer.SendPacketToOthers(excludedPlayerId, packetId, payload);

    /// <summary>主机写入并向指定玩家以外的其他玩家广播。Writes and broadcasts from the host to everyone except the specified player.</summary>
    public bool SendToOthers(ushort excludedPlayerId, Action<BinaryWriter> write) => SendToOthers(excludedPlayerId, Multiplayer.Write(write));
}

/// <summary>按已绑定的主机转发或状态变更协议发送消息。Sends messages through a bound host relay or state-change protocol.</summary>
public sealed class MultiplayerMessageSender
{
    private readonly string packetId;
    private readonly Func<string, byte[], bool> send;
    private readonly Func<string, Action<BinaryWriter>, bool> writeAndSend;

    internal MultiplayerMessageSender(string packetId, Func<string, byte[], bool> send, Func<string, Action<BinaryWriter>, bool> writeAndSend)
    {
        this.packetId = packetId;
        this.send = send;
        this.writeAndSend = writeAndSend;
    }

    /// <summary>发送已编码的负载。Sends an encoded payload.</summary>
    public bool Send(byte[] payload) => send(packetId, payload);

    /// <summary>按协议规则写入并发送负载。Writes and sends a payload under the protocol's dispatch rules.</summary>
    public bool Send(Action<BinaryWriter> write) => writeAndSend(packetId, write);
}

/// <summary>使用已绑定的请求编号向主机请求星球数据。Requests planet data from the host using a bound request ID.</summary>
public sealed class PlanetDataRequest
{
    private readonly string requestId;

    internal PlanetDataRequest(string requestId) => this.requestId = requestId;

    /// <summary>请求指定星球的数据。Requests data for the specified planet.</summary>
    public bool Request(int planetId) => Multiplayer.RequestPlanetData(requestId, planetId);
}
