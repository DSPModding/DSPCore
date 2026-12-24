using System.Collections.Generic;
using System.IO;
using BepInEx.Logging;
using NebulaAPI;

namespace DSPCore.NebulaAdapter;

internal sealed class NebulaMultiplayerTransport : IMultiplayerSessionTransport, IMultiplayerPlayerStateProvider, IMultiplayerPlayerInventoryProvider, IClientIdentityProvider, IDeliverySnapshotTransport
{
    bool IDeliverySnapshotTransport.Ready => DeliverySnapshotBridge.Ready;
    void IDeliverySnapshotTransport.SendInventorySnapshot() => DeliverySnapshotBridge.Send();
    bool IDeliverySnapshotTransport.HasInventoryReceipt(ushort player, long token, int actual, int inc, int remaining) =>
        TryGetPlayerInventory(player, out var snapshot) && DeliveryReceipts.Matches(snapshot.Inventory, token, actual, inc, remaining);

    private const string ClientBroadcastRelayId = "dspcore.mp.nebula.client-all";
    private const string ClientBroadcastForwardId = "dspcore.mp.nebula.client-all.forward";
    private readonly ManualLogSource logger;

    public NebulaMultiplayerTransport(ManualLogSource logger)
    {
        this.logger = logger;
        EnsureClientBroadcastHandlers();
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
            if (main == null) return false;
            snapshot = new PlayerInventorySnapshot(
                localData.PlayerId,
                localData.Username ?? string.Empty,
                true,
                main.package,
                main.deliveryPackage,
                main.sandCount,
                IsLocal: true);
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
        var session = NebulaModAPI.MultiplayerSession;
        if (target == MultiplayerSendTarget.Host && NebulaModAPI.IsMultiplayerActive && session?.IsServer == true)
        {
            var context = new MultiplayerPacketContext(session.LocalPlayer?.Data?.PlayerId ?? 0, SenderIsHost: true, IsLocalEcho: true);
            return Multiplayer.DispatchPacket(packetId, payload ?? System.Array.Empty<byte>(), context);
        }

        if (target == MultiplayerSendTarget.All && NebulaModAPI.IsMultiplayerActive && session?.IsServer != true)
        {
            if (string.IsNullOrWhiteSpace(packetId) || packetId == ClientBroadcastRelayId || packetId == ClientBroadcastForwardId)
            {
                logger.LogWarning($"Cannot relay client DSPCore broadcast {packetId}: invalid packet id.");
                return false;
            }
            EnsureClientBroadcastHandlers();
            byte[] relayPayload = EncodeClientBroadcast(packetId, payload);
            return Send(new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.HostRelay, ClientBroadcastRelayId, relayPayload), MultiplayerSendTarget.Host, 0);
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
        ushort localId = session.LocalPlayer?.Data?.PlayerId ?? 0;
        bool Matches(ushort id) => id != 0 && id != localId && (exclude ? id != playerId : id == playerId);
        var roster = NebulaPlayerRoster.Players;
        if (roster == null) return false;
        foreach (var pair in roster.Connected)
        {
            if (pair.Key?.IsAlive != true || !Matches(pair.Value?.Data?.PlayerId ?? 0)) continue;
            var packet = new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.Packet, packetId, payload);
            network.SendToMatching(packet, player => Matches(player?.Data?.PlayerId ?? 0));
            return true;
        }
        return false;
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
            if (id != 0 && pair.Key?.IsAlive == true)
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

    private static void EnsureClientBroadcastHandlers()
    {
        if (!Multiplayer.TryGetPacket(ClientBroadcastForwardId, out _))
        {
            Multiplayer.RegisterPacket(ClientBroadcastForwardId, global::DSPCore.DSPCorePlugin.PluginGuid, HandleForwardedClientBroadcast);
        }
        if (!Multiplayer.TryGetHostRelay(ClientBroadcastRelayId, out _))
        {
            Multiplayer.RegisterHostRelay(ClientBroadcastRelayId, global::DSPCore.DSPCorePlugin.PluginGuid, HandleClientBroadcastOnHost);
        }
    }

    private static byte[] EncodeClientBroadcast(string packetId, byte[]? payload)
    {
        payload ??= System.Array.Empty<byte>();
        return Multiplayer.Write(w =>
        {
            w.Write(packetId);
            w.Write(payload.Length);
            w.Write(payload);
        });
    }

    private static byte[] EncodeForwardedBroadcast(ushort sourceId, string packetId, byte[] payload)
    {
        return Multiplayer.Write(w =>
        {
            w.Write(sourceId);
            w.Write(packetId);
            w.Write(payload.Length);
            w.Write(payload);
        });
    }

    private static bool TryReadBroadcast(byte[]? payload, bool hasSource, out ushort sourceId, out string packetId, out byte[] data)
    {
        sourceId = 0;
        packetId = string.Empty;
        data = System.Array.Empty<byte>();
        if (payload == null || payload.Length < (hasSource ? 8 : 6)) return false;
        try
        {
            using var reader = new BinaryReader(new MemoryStream(payload, false));
            if (hasSource) sourceId = reader.ReadUInt16();
            packetId = reader.ReadString();
            int length = reader.ReadInt32();
            if (string.IsNullOrWhiteSpace(packetId) || length < 0 || length != payload.Length - reader.BaseStream.Position) return false;
            data = reader.ReadBytes(length);
            return data.Length == length && reader.BaseStream.Position == payload.Length;
        }
        catch (System.Exception ex) when (ex is IOException or System.FormatException or System.ArgumentException)
        {
            return false;
        }
    }

    private static void HandleClientBroadcastOnHost(byte[] payload, MultiplayerPacketContext context)
    {
        if (context == null || context.IsLocalEcho || context.SenderIsHost || context.SenderPlayerId == 0) return;
        if (!TryReadBroadcast(payload, false, out _, out var packetId, out var data)) return;
        if (packetId == ClientBroadcastRelayId || packetId == ClientBroadcastForwardId) return;
        if (packetId.IndexOf(':') < 0)
        {
            if (!Multiplayer.TryGetPacket(packetId, out var route)) return;
            packetId = route.PacketId;
        }
        Multiplayer.DispatchPacket(packetId, data, new MultiplayerPacketContext(context.SenderPlayerId, SenderIsHost: false));
        byte[] forwarded = EncodeForwardedBroadcast(context.SenderPlayerId, packetId, data);
        Multiplayer.SendPacketToOthers(context.SenderPlayerId, ClientBroadcastForwardId, forwarded);
    }

    private static void HandleForwardedClientBroadcast(byte[] payload, MultiplayerPacketContext context)
    {
        if (!Multiplayer.IsClient || context == null || context.IsLocalEcho || !context.SenderIsHost) return;
        if (!TryReadBroadcast(payload, true, out var sourceId, out var packetId, out var data) || sourceId == 0) return;
        if (packetId == ClientBroadcastRelayId || packetId == ClientBroadcastForwardId) return;
        Multiplayer.DispatchPacket(packetId, data, new MultiplayerPacketContext(sourceId, SenderIsHost: false));
    }
}
