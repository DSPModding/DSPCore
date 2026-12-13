using System.Collections.Generic;
using BepInEx.Logging;
using NebulaAPI;

namespace DSPCore.NebulaAdapter;

internal sealed class NebulaMultiplayerTransport : IMultiplayerSessionTransport
{
    private readonly ManualLogSource logger;

    public NebulaMultiplayerTransport(ManualLogSource logger)
    {
        this.logger = logger;
    }

    public MultiplayerSessionState Session
    {
        get
        {
            if (!NebulaModAPI.IsMultiplayerActive)
            {
                return MultiplayerSessionState.Inactive;
            }

            var local = NebulaModAPI.MultiplayerSession?.LocalPlayer;
            return new MultiplayerSessionState(
                true,
                local?.IsHost == true,
                local?.IsClient == true,
                local?.Id ?? 0,
                CollectPlayerIds());
        }
    }

    public bool IsHandlingRemoteRequest
    {
        get
        {
            var factories = NebulaModAPI.MultiplayerSession?.Factories;
            var local = NebulaModAPI.MultiplayerSession?.LocalPlayer;
            return factories != null
                   && factories.IsIncomingRequest.Value
                   && local != null
                   && factories.PacketAuthor != local.Id;
        }
    }

    public ushort RemoteRequestAuthor =>
        IsHandlingRemoteRequest ? (ushort)NebulaModAPI.MultiplayerSession.Factories.PacketAuthor : (ushort)0;

    public bool SendPacket(string packetId, byte[] payload, MultiplayerSendTarget target, int targetId)
    {
        return Send(new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.Packet, packetId, payload), target, targetId);
    }

    public bool SendPacketToPlayer(string packetId, byte[] payload, ushort playerId)
    {
        var network = Network();
        if (network == null)
        {
            logger.LogWarning($"Cannot send DSPCore multiplayer packet {packetId}: Nebula multiplayer is not active.");
            return false;
        }

        var packet = new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.Packet, packetId, payload);
        network.SendToMatching(packet, player => player.Id == playerId);
        return true;
    }

    public bool SendPacketToOthers(string packetId, byte[] payload, ushort excludedPlayerId)
    {
        var network = Network();
        if (network == null)
        {
            logger.LogWarning($"Cannot send DSPCore multiplayer packet {packetId}: Nebula multiplayer is not active.");
            return false;
        }

        var packet = new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.Packet, packetId, payload);
        network.SendToMatching(packet, player => player.Id != excludedPlayerId);
        return true;
    }

    public bool SendHostRelay(string packetId, byte[] payload)
    {
        if (NebulaModAPI.MultiplayerSession?.IsServer == true)
        {
            Multiplayer.DispatchHostRelay(packetId, payload ?? System.Array.Empty<byte>());
            return true;
        }

        return Send(new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.HostRelay, packetId, payload), MultiplayerSendTarget.Host, 0);
    }

    public bool RequestPlanetData(string requestId, int planetId)
    {
        if (NebulaModAPI.MultiplayerSession?.IsServer == true)
        {
            if (!Multiplayer.TryExportPlanetData(requestId, planetId, out var payload))
            {
                return false;
            }

            Multiplayer.ImportPlanetData(requestId, planetId, payload);
            return true;
        }

        return Send(
            new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.PlanetDataRequest, requestId, System.Array.Empty<byte>(), planetId),
            MultiplayerSendTarget.Host,
            0);
    }

    private static NebulaAPI.GameState.INetworkProvider? Network() =>
        NebulaModAPI.IsMultiplayerActive ? NebulaModAPI.MultiplayerSession?.Network : null;

    private static IReadOnlyList<ushort> CollectPlayerIds()
    {
        var players = NebulaPlayerRoster.Players;
        if (players == null)
        {
            return System.Array.Empty<ushort>();
        }

        var ids = new List<ushort>();
        foreach (var pair in players.Connected)
        {
            var id = pair.Value?.Id ?? 0;
            if (id != 0)
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    private bool Send(DSPCoreEnvelopePacket packet, MultiplayerSendTarget target, int targetId)
    {
        var network = Network();
        if (network == null)
        {
            logger.LogWarning($"Cannot send DSPCore multiplayer packet {packet.Id}: Nebula multiplayer is not active.");
            return false;
        }

        switch (target)
        {
            case MultiplayerSendTarget.Host:
                network.SendPacket(packet);
                return true;
            case MultiplayerSendTarget.LocalPlanet:
                network.SendPacketToLocalPlanet(packet);
                return true;
            case MultiplayerSendTarget.LocalStar:
                network.SendPacketToLocalStar(packet);
                return true;
            case MultiplayerSendTarget.Planet:
                network.SendPacketToPlanet(packet, targetId);
                return true;
            case MultiplayerSendTarget.Star:
                network.SendPacketToStar(packet, targetId);
                return true;
            default:
                network.SendPacket(packet);
                return true;
        }
    }
}
