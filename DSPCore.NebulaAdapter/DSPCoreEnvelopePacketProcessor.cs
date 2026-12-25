using NebulaAPI;
using NebulaAPI.Networking;
using NebulaAPI.Packets;

namespace DSPCore.NebulaAdapter;

/// <summary>
/// 处理 Nebula 收到的 DSPCore 信封 packet。
/// Processes DSPCore envelope packets received from Nebula.
/// </summary>
[RegisterPacketProcessor]
public sealed class DSPCoreEnvelopePacketProcessor : BasePacketProcessor<DSPCoreEnvelopePacket>
{
    /// <summary>
    /// 校验当前连接、角色和通道后分派信封。
    /// Dispatches an envelope after checking the active connection, role and channel.
    /// </summary>
    public override void ProcessPacket(DSPCoreEnvelopePacket packet, INebulaConnection conn)
    {
        var session = NebulaModAPI.MultiplayerSession;
        if (packet?.Payload == null || string.IsNullOrWhiteSpace(packet.Id) || !NebulaModAPI.IsMultiplayerActive ||
            session?.LocalPlayer == null || session.IsServer != IsHost || session.LocalPlayer.IsHost != IsHost ||
            MultiplayerRuntime.Transport is not NebulaMultiplayerTransport transport ||
            !NebulaPlayerRoster.TryGetSender(conn, IsHost, out ushort senderId)) return;

        if (!IsHost)
        {
            if (Multiplayer.IsHost) return;
            if (packet.Kind == DSPCoreEnvelopeKind.Packet && packet.PlanetId == 0 && Multiplayer.TryGetPacket(packet.Id, out _) ||
                packet.Kind == DSPCoreEnvelopeKind.PlanetDataResponse && packet.PlanetId > 0 && Multiplayer.TryGetPlanetDataRequest(packet.Id, out _))
                transport.ReceiveFromHost(packet, conn, senderId);
            return;
        }

        var context = new MultiplayerPacketContext(senderId, SenderIsHost: false);
        if (!Multiplayer.IsConnectedRemoteClient(context) || Multiplayer.LocalPlayerId != session.LocalPlayer.Data?.PlayerId) return;
        switch (packet.Kind)
        {
            case DSPCoreEnvelopeKind.Packet when packet.PlanetId == 0:
                if (Multiplayer.TryGetPacket(packet.Id, out var route) && route.AllowsClientPackets)
                    Multiplayer.DispatchPacket(packet.Id, packet.Payload, context);
                break;
            case DSPCoreEnvelopeKind.HostRelay when packet.PlanetId == 0:
                Multiplayer.DispatchHostRelay(packet.Id, packet.Payload, context);
                break;
            case DSPCoreEnvelopeKind.PlanetDataRequest when packet.Payload.Length == 0:
                if (!NebulaMultiplayerTransport.ValidPlanet(packet.PlanetId) ||
                    !Multiplayer.TryExportPlanetData(packet.Id, packet.PlanetId, out var payload) ||
                    !ReferenceEquals(session, NebulaModAPI.MultiplayerSession) || !ReferenceEquals(transport, MultiplayerRuntime.Transport) ||
                    !NebulaPlayerRoster.TryGetSender(conn, true, out var currentId) || currentId != senderId) return;
                conn.SendPacket(new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.PlanetDataResponse, packet.Id, payload, packet.PlanetId));
                break;
        }
    }

    internal static void DispatchFromHost(DSPCoreEnvelopePacket packet, ushort senderId)
    {
        if (packet.Kind == DSPCoreEnvelopeKind.Packet)
        {
            var context = new MultiplayerPacketContext(senderId, SenderIsHost: true);
            Multiplayer.DispatchPacket(packet.Id, packet.Payload, context);
        }
        else if (packet.Kind == DSPCoreEnvelopeKind.PlanetDataResponse && NebulaMultiplayerTransport.ValidPlanet(packet.PlanetId))
            Multiplayer.ImportPlanetData(packet.Id, packet.PlanetId, packet.Payload);
    }
}
