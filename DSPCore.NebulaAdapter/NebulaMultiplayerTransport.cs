using System.Collections.Generic;
using System.IO;
using BepInEx.Logging;
using NebulaAPI;

namespace DSPCore.NebulaAdapter;

internal sealed class NebulaMultiplayerTransport : IMultiplayerSessionTransport, IMultiplayerPlayerStateProvider, IMultiplayerPlayerInventoryProvider, IClientIdentityProvider, IDeliverySnapshotTransport, MultiplayerRuntime.IJoinTransport
{
    bool IDeliverySnapshotTransport.Ready => DeliverySnapshotBridge.Ready;
    void IDeliverySnapshotTransport.SendInventorySnapshot() => DeliverySnapshotBridge.Send();
    bool IDeliverySnapshotTransport.HasInventoryReceipt(ushort player, long token, int actual, int inc, int remaining) =>
        TryGetPlayerInventory(player, out var snapshot) && snapshot.IsConnected && !snapshot.IsLocal &&
        DeliveryReceipts.Matches(snapshot.Inventory, token, actual, inc, remaining);

    private const string ClientBroadcastRelayId = "dspcore.mp.nebula.client-all";
    private const string ClientBroadcastForwardId = "dspcore.mp.nebula.client-all.forward";
    private readonly ManualLogSource logger;
    private readonly LinkedList<(DSPCoreEnvelopePacket Packet, NebulaAPI.Networking.INebulaConnection? Connection)> earlyPackets = new();
    private object? earlySession;
    private int earlyEpoch;
    private bool SameJoin => earlyEpoch == MultiplayerRuntime.JoinEpoch && ReferenceEquals(earlySession, NebulaModAPI.MultiplayerSession);
    private static bool ClientReady => Multiplayer.IsClient && NebulaPlayerRoster.ClientWorldReady && Multiplayer.LocalPlayerId != 0 &&
        NebulaModAPI.MultiplayerSession is { IsServer: false, LocalPlayer.IsClient: true } session &&
        Multiplayer.LocalPlayerId == session.LocalPlayer.Data?.PlayerId;
    private int earlyBytes;
    private bool flushing;
    private bool overflowLogged;
    public bool SupportsJoinSync { get; internal set; }

    public NebulaMultiplayerTransport(ManualLogSource logger, bool supportsJoinSync = true)
    {
        this.logger = logger;
        SupportsJoinSync = supportsJoinSync;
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

            var session = NebulaModAPI.MultiplayerSession;
            var local = session?.LocalPlayer;
            if (session == null || local == null || local.IsHost != session.IsServer || local.IsHost == local.IsClient)
                return MultiplayerSessionState.Inactive;
            return new MultiplayerSessionState(
                true,
                local.IsHost,
                local.IsClient,
                local.Data?.PlayerId ?? 0,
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
                if (pair.Key?.IsAlive == true && data != null && data.PlayerId == playerId)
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
        if (!NebulaModAPI.IsMultiplayerActive || session?.Network == null || session.LocalPlayer?.IsHost != session.IsServer ||
            string.IsNullOrWhiteSpace(packetId) || !ValidTarget(target, targetId)) return false;
        if (target == MultiplayerSendTarget.LocalPlanet && !ValidPlanet(GameMain.localPlanet?.id ?? 0) ||
            target == MultiplayerSendTarget.LocalStar && !ValidTarget(MultiplayerSendTarget.Star, GameMain.data?.localStar?.id ?? 0)) return false;
        if (target == MultiplayerSendTarget.Host && session.IsServer)
        {
            var context = new MultiplayerPacketContext(session.LocalPlayer?.Data?.PlayerId ?? 0, SenderIsHost: true, IsLocalEcho: true);
            return Multiplayer.DispatchPacket(packetId, payload ?? System.Array.Empty<byte>(), context);
        }

        if (!session.IsServer && target != MultiplayerSendTarget.Host)
        {
            if (!Multiplayer.TryGetPacket(packetId, out var route) || !route.AllowsClientPackets) return false;
            byte[] relayPayload = EncodeClientBroadcast(route.PacketId, payload, target, targetId);
            return Send(new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.HostRelay, ClientBroadcastRelayId, relayPayload), MultiplayerSendTarget.Host, 0);
        }

        return Send(new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.Packet, packetId, payload), target, targetId);
    }

    public bool SendPacketToPlayer(string packetId, byte[] payload, ushort playerId) =>
        SendMatching(packetId, payload, playerId, exclude: false);

    public bool SendPacketToOthers(string packetId, byte[] payload, ushort excludedPlayerId) =>
        SendMatching(packetId, payload, excludedPlayerId, exclude: true);

    private bool SendMatching(string packetId, byte[] payload, ushort playerId, bool exclude,
        MultiplayerSendTarget scope = MultiplayerSendTarget.All, int scopeId = 0)
    {
        var session = NebulaModAPI.MultiplayerSession;
        var network = session?.Network;
        if (!NebulaModAPI.IsMultiplayerActive || session?.IsServer != true || session.LocalPlayer?.IsHost != true || network == null)
        {
            logger.LogWarning($"Cannot send targeted DSPCore packet {packetId}: an active Nebula host is required.");
            return false;
        }
        ushort localId = session.LocalPlayer?.Data?.PlayerId ?? 0;
        if (playerId == 0 || localId == 0 || string.IsNullOrWhiteSpace(packetId)) return false;
        var roster = NebulaPlayerRoster.Players;
        if (roster == null) return false;
        var recipients = new Dictionary<ushort, NebulaAPI.GameState.IPlayerData>();
        foreach (var pair in roster.Connected)
        {
            var data = pair.Value?.Data;
            if (pair.Key?.IsAlive != true || data == null || data.PlayerId == 0 || data.PlayerId == localId ||
                (exclude ? data.PlayerId == playerId : data.PlayerId != playerId) ||
                !InScope(scope, scopeId, data.LocalPlanetId, data.LocalStarId)) continue;
            if (recipients.ContainsKey(data.PlayerId)) return false;
            recipients.Add(data.PlayerId, data);
        }
        if (recipients.Count == 0) return false;
        var packet = new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.Packet, packetId, payload);
        bool matched = false;
        network.SendToMatching(packet, player =>
        {
            if (player?.Data is not { } data || !recipients.TryGetValue(data.PlayerId, out var expected) ||
                !ReferenceEquals(expected, data) || !InScope(scope, scopeId, data.LocalPlanetId, data.LocalStarId)) return false;
            matched = true;
            return true;
        });
        return matched;
    }

    public bool SendHostRelay(string packetId, byte[] payload)
    {
        var session = NebulaModAPI.MultiplayerSession;
        if (!NebulaModAPI.IsMultiplayerActive || session?.LocalPlayer == null || session.LocalPlayer.IsHost != session.IsServer ||
            string.IsNullOrWhiteSpace(packetId)) return false;
        if (session.IsServer)
        {
            var context = new MultiplayerPacketContext(session.LocalPlayer?.Data?.PlayerId ?? 0, SenderIsHost: true, IsLocalEcho: true);
            return Multiplayer.DispatchHostRelay(packetId, payload ?? System.Array.Empty<byte>(), context);
        }

        return Send(new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.HostRelay, packetId, payload), MultiplayerSendTarget.Host, 0);
    }

    public bool RequestPlanetData(string requestId, int planetId)
    {
        var session = NebulaModAPI.MultiplayerSession;
        if (!NebulaModAPI.IsMultiplayerActive || session?.LocalPlayer == null || session.IsServer != session.LocalPlayer.IsHost ||
            !ValidPlanet(planetId) || !Multiplayer.TryGetPlanetDataRequest(requestId, out var request)) return false;
        if (session.IsServer)
        {
            if (!Multiplayer.TryExportPlanetData(requestId, planetId, out var payload))
            {
                return false;
            }

            return ReferenceEquals(session, NebulaModAPI.MultiplayerSession) && Multiplayer.ImportPlanetData(requestId, planetId, payload);
        }

        var packet = new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.PlanetDataRequest, request.RequestId, System.Array.Empty<byte>(), planetId);
        // The birth factory loads while the server still lists us as Syncing. Nebula sends SyncComplete during player setup.
        if (!ClientReady)
        {
            if (!Multiplayer.IsClient || session.Network == null || !ReferenceEquals(this, MultiplayerRuntime.Transport)) return false;
            if (earlySession != null && !SameJoin) ClearEarlyPackets();
            return QueueEarlyPacket(packet, null);
        }
        return Send(packet, MultiplayerSendTarget.Host, 0);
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
            case MultiplayerSendTarget.All:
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
                return false;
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

    private static byte[] EncodeClientBroadcast(string packetId, byte[]? payload, MultiplayerSendTarget scope, int scopeId)
    {
        payload ??= System.Array.Empty<byte>();
        return Multiplayer.Write(w =>
        {
            w.Write((byte)scope);
            w.Write(scopeId);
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

    private static bool TryReadBroadcast(byte[]? payload, bool hasSource, out ushort sourceId, out string packetId, out byte[] data,
        out MultiplayerSendTarget scope, out int scopeId)
    {
        sourceId = 0;
        scope = MultiplayerSendTarget.All;
        scopeId = 0;
        packetId = string.Empty;
        data = System.Array.Empty<byte>();
        if (payload == null || payload.Length < (hasSource ? 8 : 11)) return false;
        try
        {
            using var reader = new BinaryReader(new MemoryStream(payload, false), new System.Text.UTF8Encoding(false, true));
            if (hasSource) sourceId = reader.ReadUInt16();
            else
            {
                scope = (MultiplayerSendTarget)reader.ReadByte();
                scopeId = reader.ReadInt32();
                if (scope == MultiplayerSendTarget.Host || !ValidTarget(scope, scopeId)) return false;
            }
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
        if (!Multiplayer.IsConnectedRemoteClient(context) || MultiplayerRuntime.Transport is not NebulaMultiplayerTransport transport ||
            !TryReadBroadcast(payload, false, out _, out var packetId, out var data, out var scope, out int scopeId) ||
            !Multiplayer.TryGetPacket(packetId, out var route) || !route.AllowsClientPackets) return;
        ushort sender = context.SenderPlayerId;
        if (scope is MultiplayerSendTarget.LocalPlanet or MultiplayerSendTarget.LocalStar)
        {
            if (!transport.TryGetPlayerState(sender, out var state)) return;
            scope = scope == MultiplayerSendTarget.LocalPlanet ? MultiplayerSendTarget.Planet : MultiplayerSendTarget.Star;
            scopeId = scope == MultiplayerSendTarget.Planet ? state.PlanetId : state.StarId;
            if (!ValidTarget(scope, scopeId)) return;
        }
        var session = Multiplayer.Session;
        byte[] forwarded = EncodeForwardedBroadcast(sender, route.PacketId, data);
        if (InScope(scope, scopeId, GameMain.localPlanet?.id ?? 0, GameMain.data?.localStar?.id ?? 0))
            Multiplayer.DispatchPacket(route.PacketId, data, context);
        if (!ReferenceEquals(session, Multiplayer.Session) || !ReferenceEquals(transport, MultiplayerRuntime.Transport) ||
            !Multiplayer.TryGetPacket(route.PacketId, out var current) || !ReferenceEquals(current, route)) return;
        transport.SendMatching(ClientBroadcastForwardId, forwarded, sender, true, scope, scopeId);
    }

    private static void HandleForwardedClientBroadcast(byte[] payload, MultiplayerPacketContext context)
    {
        if (!Multiplayer.IsClient || context == null || context.IsLocalEcho || !context.SenderIsHost) return;
        if (!TryReadBroadcast(payload, true, out var sourceId, out var packetId, out var data, out _, out _) ||
            sourceId == 0 || sourceId == Multiplayer.LocalPlayerId || sourceId == context.SenderPlayerId ||
            !Multiplayer.TryGetPacket(packetId, out var route) || !route.AllowsClientPackets) return;
        Multiplayer.DispatchPacket(route.PacketId, data, new MultiplayerPacketContext(sourceId, SenderIsHost: false));
    }

    internal static bool ValidPlanet(int id)
    {
        var galaxy = GameMain.data?.galaxy;
        return id > 100 && id % 100 != 0 && galaxy != null && id / 100 <= galaxy.starCount && galaxy.PlanetById(id)?.id == id;
    }

    private static bool ValidTarget(MultiplayerSendTarget target, int id) => target switch
    {
        MultiplayerSendTarget.Host or MultiplayerSendTarget.All => id == 0,
        MultiplayerSendTarget.Planet => ValidPlanet(id),
        MultiplayerSendTarget.Star => id > 0 && GameMain.data?.galaxy?.stars is { } stars && id <= stars.Length && stars[id - 1]?.id == id,
        MultiplayerSendTarget.LocalPlanet or MultiplayerSendTarget.LocalStar => id == 0,
        _ => false
    };

    private static bool InScope(MultiplayerSendTarget scope, int id, int planet, int star) => scope switch
    {
        MultiplayerSendTarget.All => true,
        MultiplayerSendTarget.Planet => id == planet,
        MultiplayerSendTarget.Star => id == star,
        _ => false
    };

    internal void ReceiveFromHost(DSPCoreEnvelopePacket packet, NebulaAPI.Networking.INebulaConnection connection, ushort senderId)
    {
        if (earlySession != null && !SameJoin) ClearEarlyPackets();
        if (earlyPackets.Count == 0 && !flushing && ClientReady)
        {
            DSPCoreEnvelopePacketProcessor.DispatchFromHost(packet, senderId);
            return;
        }
        QueueEarlyPacket(packet, connection);
    }

    private bool QueueEarlyPacket(DSPCoreEnvelopePacket packet, NebulaAPI.Networking.INebulaConnection? connection)
    {
        // Only complete snapshots supersede prior entries. Keep deltas in receive order.
        var previous = earlyPackets.Last;
        if (packet.Kind == DSPCoreEnvelopeKind.Packet && Multiplayer.TryGetPacket(packet.Id, out var route) && route.IsSnapshot)
        {
            while (previous != null && (previous.Value.Packet.Kind != packet.Kind || previous.Value.Packet.Id != packet.Id))
                previous = previous.Previous;
        }
        else previous = null;
        int retainedBytes = earlyBytes - (previous?.Value.Packet.Payload.Length ?? 0);
        if ((previous == null && earlyPackets.Count >= Multiplayer.MaxPendingStateChanges) ||
            packet.Payload.Length > Multiplayer.MaxPendingStateChangeBytes - retainedBytes)
        {
            if (!overflowLogged) logger.LogWarning("DSPCore client packet buffer is full. Dropping an early packet.");
            overflowLogged = true;
            return false;
        }
        if (previous != null) earlyPackets.Remove(previous);
        earlySession = NebulaModAPI.MultiplayerSession;
        earlyEpoch = MultiplayerRuntime.JoinEpoch;
        earlyBytes = retainedBytes + packet.Payload.Length;
        earlyPackets.AddLast((new DSPCoreEnvelopePacket(packet.Kind, packet.Id, packet.Payload, packet.PlanetId), connection));
        return true;
    }

    internal void ClearEarlyPackets()
    {
        earlyPackets.Clear();
        earlySession = null;
        earlyBytes = 0;
        overflowLogged = false;
    }

    public void FlushReadyPackets()
    {
        if (flushing || earlyPackets.Count == 0) return;
        if (!SameJoin || Multiplayer.IsHost) { ClearEarlyPackets(); return; }
        if (!ClientReady) return;
        flushing = true;
        try
        {
            int count = earlyPackets.Count;
            while (count-- > 0 && earlyPackets.Count != 0 && ReferenceEquals(this, MultiplayerRuntime.Transport) &&
                SameJoin && ClientReady)
            {
                var entry = earlyPackets.First!.Value;
                earlyPackets.RemoveFirst();
                earlyBytes -= entry.Packet.Payload.Length;
                if (entry.Connection == null && entry.Packet.Kind == DSPCoreEnvelopeKind.PlanetDataRequest)
                {
                    try { RequestPlanetData(entry.Packet.Id, entry.Packet.PlanetId); }
                    catch (System.Exception ex) { logger.LogWarning($"Deferred planet request {entry.Packet.Id} failed: {ex.Message}"); }
                }
                else if (entry.Connection != null && NebulaPlayerRoster.TryGetSender(entry.Connection, false, out ushort id))
                    DSPCoreEnvelopePacketProcessor.DispatchFromHost(entry.Packet, id);
            }
            if (earlyPackets.Count == 0) ClearEarlyPackets();
        }
        finally { flushing = false; }
    }
}
