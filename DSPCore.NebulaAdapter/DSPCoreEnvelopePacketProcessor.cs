using BepInEx.Logging;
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
    private static readonly ManualLogSource Log = Logger.CreateLogSource("DSPCore.NebulaAdapter.Packet");

    /// <summary>
    /// 将收到的信封 packet 派发回 DSPCore，并带上发送方信息。
    /// Dispatches the received envelope packet back into DSPCore with sender information.
    /// </summary>
    public override void ProcessPacket(DSPCoreEnvelopePacket packet, INebulaConnection conn)
    {
        var senderId = NebulaPlayerRoster.GetPlayerId(conn);
        // 客户端只会收到主机发来的包；主机收到的一律视为客户端请求。
        var isHost = IsHost;
        var context = new MultiplayerPacketContext(senderId, !isHost);

        switch (packet.Kind)
        {
            case DSPCoreEnvelopeKind.Packet:
                Multiplayer.DispatchPacket(packet.Id, packet.Payload, context);
                break;
            case DSPCoreEnvelopeKind.HostRelay:
                // 主机接收客户端请求；主机自身提交的请求已由 transport 本地派发。
                if (isHost)
                {
                    Multiplayer.DispatchHostRelay(packet.Id, packet.Payload, context);
                }

                break;
            case DSPCoreEnvelopeKind.PlanetDataRequest:
                if (isHost)
                {
                    HandlePlanetDataRequest(packet, conn);
                }

                break;
            case DSPCoreEnvelopeKind.PlanetDataResponse:
                if (!isHost) Multiplayer.ImportPlanetData(packet.Id, packet.PlanetId, packet.Payload);
                break;
            default:
                Log.LogWarning($"Unknown DSPCore multiplayer envelope kind: {packet.Kind}");
                break;
        }
    }

    private static void HandlePlanetDataRequest(DSPCoreEnvelopePacket packet, INebulaConnection conn)
    {
        if (!Multiplayer.TryExportPlanetData(packet.Id, packet.PlanetId, out var payload))
        {
            return;
        }

        conn.SendPacket(new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.PlanetDataResponse, packet.Id, payload, packet.PlanetId));
    }
}
