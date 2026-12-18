using System.Collections.Generic;
using BepInEx.Logging;
using NebulaAPI;

namespace DSPCore.NebulaAdapter;

internal sealed class NebulaMultiplayerTransport : IMultiplayerSessionTransport, IMultiplayerPlayerStateProvider, IMultiplayerPlayerInventoryProvider, IClientIdentityProvider
{
    private readonly ManualLogSource logger;

    public NebulaMultiplayerTransport(ManualLogSource logger)
    {
        this.logger = logger;
    }

    ushort IClientIdentityProvider.LocalPlayerId => NebulaModAPI.MultiplayerSession?.LocalPlayer?.Data?.PlayerId ?? 0;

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
                local?.Data?.PlayerId ?? 0,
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
                   && factories.PacketAuthor != (local.Data?.PlayerId ?? 0);
        }
    }

    public ushort RemoteRequestAuthor =>
        IsHandlingRemoteRequest ? (ushort)NebulaModAPI.MultiplayerSession.Factories.PacketAuthor : (ushort)0;

    public bool TryGetPlayerState(ushort playerId, out MultiplayerPlayerState state)
    {
        state = default;
        if (playerId == 0 || !NebulaModAPI.IsMultiplayerActive)
        {
            return false;
        }

        var localData = NebulaModAPI.MultiplayerSession?.LocalPlayer?.Data;
        if (localData != null && localData.PlayerId == playerId)
        {
            state = ToPlayerState(localData);
            return true;
        }

        var players = NebulaPlayerRoster.Players;
        if (players != null)
        {
            foreach (var pair in players.Connected)
            {
                var data = pair.Value?.Data;
                if (data != null && data.PlayerId == playerId)
                {
                    state = ToPlayerState(data);
                    return true;
                }
            }
        }

        return false;
    }

    public bool TryGetPlayerInventory(ushort playerId, out PlayerInventorySnapshot snapshot)
    {
        snapshot = default;
        if (playerId == 0 || !NebulaModAPI.IsMultiplayerActive)
        {
            return false;
        }

        var localData = NebulaModAPI.MultiplayerSession?.LocalPlayer?.Data;
        if (localData != null && localData.PlayerId == playerId)
        {
            var main = GameMain.mainPlayer;
            snapshot = new PlayerInventorySnapshot(
                localData.PlayerId,
                localData.Username ?? string.Empty,
                true,
                main?.package ?? localData.Mecha?.Inventory,
                main?.deliveryPackage ?? localData.Mecha?.DeliveryPackage,
                main?.sandCount ?? localData.Mecha?.SandCount ?? 0L);
            return true;
        }

        var players = NebulaPlayerRoster.Players;
        if (players != null)
        {
            foreach (var pair in players.Connected)
            {
                var data = pair.Value?.Data;
                if (data != null && data.PlayerId == playerId)
                {
                    var mecha = data.Mecha;
                    snapshot = new PlayerInventorySnapshot(
                        data.PlayerId,
                        data.Username ?? string.Empty,
                        pair.Key?.IsAlive == true,
                        mecha?.Inventory,
                        mecha?.DeliveryPackage,
                        mecha?.SandCount ?? 0L);
                    return true;
                }
            }
        }

        return false;
    }

    private static MultiplayerPlayerState ToPlayerState(NebulaAPI.GameState.IPlayerData data) =>
        new(
            data.PlayerId,
            data.LocalPlanetId,
            data.LocalStarId,
            data.UPosition.x,
            data.UPosition.y,
            data.UPosition.z,
            data.LocalPlanetPosition.x,
            data.LocalPlanetPosition.y,
            data.LocalPlanetPosition.z,
            data.Username ?? string.Empty);

    public bool SendPacket(string packetId, byte[] payload, MultiplayerSendTarget target, int targetId)
    {
        if (target == MultiplayerSendTarget.Host && NebulaModAPI.IsMultiplayerActive && NebulaModAPI.MultiplayerSession?.IsServer == true)
        {
            var context = new MultiplayerPacketContext(NebulaModAPI.MultiplayerSession.LocalPlayer?.Data?.PlayerId ?? 0, SenderIsHost: true, IsLocalEcho: true);
            return Multiplayer.DispatchPacket(packetId, payload ?? System.Array.Empty<byte>(), context);
        }

        return Send(new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.Packet, packetId, payload), target, targetId);
    }

    public bool SendPacketToPlayer(string packetId, byte[] payload, ushort playerId) =>
        SendMatching(packetId, payload, playerId, exclude: false);

    public bool SendPacketToOthers(string packetId, byte[] payload, ushort excludedPlayerId) =>
        SendMatching(packetId, payload, excludedPlayerId, exclude: true);

    private bool SendMatching(string packetId, byte[] payload, ushort playerId, bool exclude)
    {
        var session = NebulaModAPI.MultiplayerSession;
        var network = session?.Network;
        if (!NebulaModAPI.IsMultiplayerActive || session?.IsServer != true || network == null)
        {
            logger.LogWarning($"Cannot send targeted DSPCore packet {packetId}: an active Nebula host is required.");
            return false;
        }

        var packet = new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.Packet, packetId, payload);
        network.SendToMatching(packet, player =>
        {
            var id = player?.Data?.PlayerId ?? 0;
            return id != 0 && (exclude ? id != playerId : id == playerId);
        });
        return true;
    }

    public bool SendHostRelay(string packetId, byte[] payload)
    {
        var session = NebulaModAPI.MultiplayerSession;
        if (NebulaModAPI.IsMultiplayerActive && session?.IsServer == true)
        {
            var context = new MultiplayerPacketContext(session.LocalPlayer?.Data?.PlayerId ?? 0, SenderIsHost: true, IsLocalEcho: true);
            return Multiplayer.DispatchHostRelay(packetId, payload ?? System.Array.Empty<byte>(), context);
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
            var id = pair.Value?.Data?.PlayerId ?? 0;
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
