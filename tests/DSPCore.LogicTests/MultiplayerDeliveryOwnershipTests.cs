using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using BepInEx.Logging;
using DSPCore.NebulaAdapter;
using NebulaAPI;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void MultiplayerDeliveryOwnership()
    {
        MultiplayerInventoryRuntime.ResetForTests();
        MultiplayerInventoryRuntime.Initialize();
        var transport = new StateChangeTransport { DeliveryUser = "Ada" };
        Multiplayer.RegisterTransport(transport);
        var save = new MultiplayerInventoryRuntime.PendingDeliverySaveHandler();
        var results = new List<PlayerInventoryResult>();
        var mod = DspCore.Bind("ownership.grant", ModKind.Standard);
        void Give(string? name) => mod.RequestGivePlayerItem(12, 1101, 10, options =>
        {
            options.Inc = 4;
            options.ReconnectDeliveryKey = name;
            options.OnResult = results.Add;
        });
        void Ack(byte[] request, PlayerInventoryResultStatus status, int actual, int inc)
        {
            var bytes = Multiplayer.Write(w =>
            {
                w.Write(BitConverter.ToInt64(request, 0));
                w.Write((byte)status); w.Write(actual); w.Write(inc); w.Write(10 - actual);
            });
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", bytes, new(12, false));
        }
        try
        {
            Multiplayer.NotifySessionChanged(new(true, true, false, 1, [1, 12]));
            Give("Ada");
            var first = transport.TargetedSends[^1].Payload;
            Ack(first, PlayerInventoryResultStatus.Rejected, 0, 0);
            Equal(PlayerInventoryResultStatus.QueuedForReconnect, results[0].Status, "a rejected but retained grant cannot trigger a caller refund");
            Give("Ada");
            var second = transport.TargetedSends[^1].Payload;
            transport.DeliveryUser = "Other";
            Ack(second, PlayerInventoryResultStatus.Partial, 4, 1);
            Equal(1, results.Count, "a reassigned ID cannot settle the prior user's grant");
            transport.DeliveryUser = "Ada";
            Ack(second, PlayerInventoryResultStatus.Partial, 4, 1);
            Ack(second, PlayerInventoryResultStatus.Partial, 4, 1);
            Give(null);
            Ack(transport.TargetedSends[^1].Payload, PlayerInventoryResultStatus.Partial, 4, 1);
            Give("Ada");
            MultiplayerInventoryRuntime.UpdateAt(Stopwatch.GetTimestamp() + 60 * Stopwatch.Frequency);
            Equal(4, results.Count, "one callback for each request including timeout");
            int credited = 0, creditedInc = 0, returned = 0, returnedInc = 0;
            foreach (var result in results)
            {
                credited += result.ActualCount;
                creditedInc += result.ActualInc;
                if (result.Status == PlayerInventoryResultStatus.QueuedForReconnect) continue;
                returned += result.RemainingCount;
                returnedInc += 4 - result.ActualInc;
            }
            var bytes = Multiplayer.Write(save.Export);
            Multiplayer.Read(bytes, save.Import);
            int queued = 0, queuedInc = 0;
            Multiplayer.Read(Multiplayer.Write(save.Export), r =>
            {
                r.ReadInt32();
                int entries = r.ReadInt32();
                for (int i = 0; i < entries; i++)
                {
                    Equal("Ada", r.ReadString(), "queue retains the original recipient");
                    Equal(1101, r.ReadInt32(), "queue retains the original item");
                    queued += r.ReadInt32(); queuedInc += r.ReadInt32(); r.ReadInt64();
                }
            });
            Equal((40, 16), (credited + returned + queued, creditedInc + returnedInc + queuedInc), "every unit and spray point has exactly one owner across reload");
            Equal((6, 3), (returned, returnedInc), "only the unkeyed partial can be returned by the caller");
            mod.RequestGivePlayerItem(0, 1101, 1, o => { o.ReconnectDeliveryKey = "Other"; o.OnResult = results.Add; });
            Equal(PlayerInventoryResultStatus.QueuedForReconnect, results[^1].Status, "a missing remote ID cannot redirect a named grant to the host");
            Equal(1, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("Other"), "named recipient retains the pending grant");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            MultiplayerInventoryRuntime.ResetForTests();
        }
    }

    private static void NebulaCloseReasonBudget()
    {
        var snapshot = new ProtoIdSnapshot([]);
        foreach (string version in new[] { "123456789012345678901", "星系星系星系星系星系星系星", "0.3.0-inv1" })
        {
            string token = NebulaProtoIdHandshake.Version(version, snapshot);
            string reason = $"{DSPCoreNebulaAdapterPlugin.PluginGuid};{token};{token}";
            True(Encoding.UTF8.GetByteCount(reason) <= 123, "both UTF-8 version fields fit a WebSocket close frame");
        }
    }

    private static void NebulaBridgeFallbackAndEarlyPackets()
    {
        var logger = new ManualLogSource();
        var previousSession = NebulaModAPI.MultiplayerSession;
        var previousRoster = NebulaPlayerRoster.Players;
        var flag = typeof(DSPCoreNebulaAdapterPlugin).GetField("packetsRegistered", NebulaBridgePluginFields);
        var previousFlag = flag?.GetValue(null);
        ResetNebulaModApiStub();
        flag?.SetValue(null, false);
        NebulaModAPI.MultiplayerSession = null!;
        var snapshots = new List<int>();
        var mod = DspCore.Bind("bridge.fallback", ModKind.Standard);
        var channel = mod.RegisterAutoSync("level", w => w.Write(17), r => snapshots.Add(r.ReadInt32()));
        try
        {
            DeliverySnapshotBridge.InstallHandler = () => throw new InvalidOperationException("inventory bridge failed");
            Reject<InvalidOperationException>(() => DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger));
            DeliverySnapshotBridge.InstallHandler = null;
            True(DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger), "snapshot bridge can be retried");
            Equal(1, NebulaModAPI.RegisterPacketsCalls, "a successful packet registration survives the later failure");
            var existing = NebulaModAPI.RegisteredMods[DSPCoreNebulaAdapterPlugin.PluginGuid];
            True(DSPCoreNebulaAdapterPlugin.TryDeactivateBridge(), "release first bridge");
            NebulaModAPI.RegisteredMods.Add(DSPCoreNebulaAdapterPlugin.PluginGuid, existing);
            True(DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger), "transport works without ownership of the handshake");
            var host = new Session { IsServer = true, LocalPlayer = new NebulaAPI.Player { Id = 1, IsHost = true } };
            NebulaModAPI.MultiplayerSession = host;
            var roster = NebulaPlayerRoster.Players = new NebulaPlayerRoster.Roster();
            NebulaModAPI.OnMultiplayerGameStarted!.Invoke();
            var remote = new PlayerData { PlayerId = 7, Username = "Ada" };
            roster.Connected[7] = new NebulaAPI.Player { Data = remote };
            NebulaModAPI.OnPlayerJoinedGame!.Invoke(remote);
            NebulaModAPI.OnPlayerJoinedGame!.Invoke(remote);
            Equal(1, host.Network.MatchingCalls, "one initial snapshot when handshake registration is unavailable");
            var first = (DSPCoreEnvelopePacket)host.Network.LastMatchingPacket!;
            Equal(channel.PacketId, first.Id, "fallback uses the channel's registered route");
            roster.Connected.Remove(7);
            NebulaModAPI.OnPlayerLeftGame!.Invoke(remote);
            NebulaModAPI.OnPlayerJoinedGame!.Invoke(remote);
            Equal(1, host.Network.MatchingCalls, "late join cannot send to a departed player");

            True(DSPCoreNebulaAdapterPlugin.TryDeactivateBridge(), "detach after the room captured its adapters");
            NebulaModAPI.RegisteredMods.Remove(DSPCoreNebulaAdapterPlugin.PluginGuid);
            roster.Connected[7] = new NebulaAPI.Player { Data = remote };
            True(DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger), "handshake registration succeeds during the active room");
            NebulaModAPI.OnPlayerJoinedGame!.Invoke(remote);
            Equal(2, host.Network.MatchingCalls, "late registration cannot supply this room's handshake, so activation sends one fallback");
            NebulaModAPI.OnMultiplayerGameEnded!.Invoke();
            var nextHost = new Session { IsServer = true, LocalPlayer = host.LocalPlayer };
            NebulaModAPI.MultiplayerSession = nextHost;
            roster.Connected.Clear();
            NebulaModAPI.OnMultiplayerGameStarted!.Invoke();
            roster.Connected[7] = new NebulaAPI.Player { Data = remote };
            NebulaModAPI.OnPlayerJoinedGame!.Invoke(remote);
            Equal(0, nextHost.Network.MatchingCalls, "a new room captures the handshake and needs no duplicate packet");
            True(DSPCoreNebulaAdapterPlugin.TryDeactivateBridge(), "detach in a room with a captured handshake");
            True(DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger), "reactivate in the same room");
            Equal(0, nextHost.Network.MatchingCalls, "reactivation preserves the current room's handshake coverage");
            NebulaModAPI.OnMultiplayerGameEnded!.Invoke();
            NebulaModAPI.MultiplayerSession = new Session { LocalPlayer = new NebulaAPI.Player { Id = 7 } };
            NebulaPlayerRoster.Players = null;
            NebulaPlayerRoster.ClientWorldReady = false;
            NebulaModAPI.OnMultiplayerGameStarted!.Invoke();
            var processor = new DSPCoreEnvelopePacketProcessor();
            var upstream = new EnvelopeConnection { PlayerId = 1 };
            processor.ProcessPacket(first, upstream);
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.Packet, first.Id, BitConverter.GetBytes(23)), upstream);
            MultiplayerRuntime.Update();
            Equal(0, snapshots.Count, "an active session alone cannot authorize world writes before creation");
            NebulaPlayerRoster.ClientWorldReady = true;
            MultiplayerRuntime.Update();
            MultiplayerRuntime.Update();
            SequenceEqual(new[] { 23 }, snapshots, "latest snapshot applies once after world creation");
        }
        finally
        {
            DeliverySnapshotBridge.InstallHandler = null;
            NebulaPlayerRoster.ClientWorldReady = true;
            DSPCoreNebulaAdapterPlugin.TryDeactivateBridge();
            ResetNebulaModApiStub();
            flag?.SetValue(null, previousFlag);
            NebulaModAPI.MultiplayerSession = previousSession;
            NebulaPlayerRoster.Players = previousRoster;
        }
    }

    private static void NebulaScopedClientDelivery()
    {
        var previous = GameMain.data;
        var previousPlanet = GameMain.localPlanet;
        GameMain.data = new GameData { galaxy = new GalaxyData { stars = [new StarData { id = 1 }, new StarData { id = 2 }] } };
        GameMain.localPlanet = new PlanetData { id = 201 };
        var adapter = new NebulaMultiplayerTransport(new ManualLogSource());
        var processor = new DSPCoreEnvelopePacketProcessor();
        var client = new Session { LocalPlayer = new NebulaAPI.Player { Id = 3 } };
        var host = new Session { IsServer = true, LocalPlayer = new NebulaAPI.Player { Id = 1, IsHost = true } };
        var roster = new NebulaPlayerRoster.Roster();
        roster.Connected[3] = new NebulaAPI.Player { Data = new PlayerData { PlayerId = 3, LocalPlanetId = 101, LocalStarId = 1 } };
        roster.Connected[7] = new NebulaAPI.Player { Data = new PlayerData { PlayerId = 7, LocalPlanetId = 201, LocalStarId = 2 } };
        var deliveries = new List<(ushort, bool)>();
        var sender = DspCore.Bind("scope.sender", ModKind.Standard).RegisterPacket("ping", (_, ctx) => deliveries.Add((ctx.SenderPlayerId, ctx.SenderIsHost)));
        try
        {
            NebulaModAPI.MultiplayerSession = client;
            Multiplayer.RegisterTransport(adapter);
            False(sender.Send(PacketTarget.Planet(-1), new byte[] { 1 }), "invalid planet is never broadcast");
            False(sender.Send(PacketTarget.Star(3), new byte[] { 1 }), "missing star is never broadcast");
            True(sender.Send(PacketTarget.Star(2), new byte[] { 1 }), "client can target a remote star through the host");
            var relay = (DSPCoreEnvelopePacket)client.Network.LastPacket!;
            Equal(DSPCoreEnvelopeKind.HostRelay, relay.Kind, "scope uses an explicit host relay");
            True(sender.Send(PacketTarget.Planet(201), new byte[] { 2 }), "client can also specify a planet");
            var planetRelay = (DSPCoreEnvelopePacket)client.Network.LastPacket!;
            NebulaModAPI.MultiplayerSession = host;
            NebulaPlayerRoster.Players = roster;
            Multiplayer.NotifySessionChanged(adapter.Session);
            processor.ProcessPacket(relay, new EnvelopeConnection { PlayerId = 9 });
            Equal(0, host.Network.MatchingCalls, "unknown connection cannot forward");
            processor.ProcessPacket(relay, new EnvelopeConnection { PlayerId = 3 });
            Equal(0, deliveries.Count, "host outside the star receives no local callback");
            Equal((ushort)7, host.Network.Recipient, "the matching peer receives one copy");
            var forwarded = (DSPCoreEnvelopePacket)host.Network.LastMatchingPacket!;
            processor.ProcessPacket(planetRelay, new EnvelopeConnection { PlayerId = 3 });
            SequenceEqual(new (ushort, bool)[] { (3, false) }, deliveries, "host on the selected planet receives one client-originated packet");
            Equal(2, host.Network.MatchingCalls, "each scope forwards once");
            deliveries.Clear();
            NebulaModAPI.MultiplayerSession = new Session { LocalPlayer = new NebulaAPI.Player { Id = 7 } };
            NebulaPlayerRoster.Players = null;
            Multiplayer.NotifySessionChanged(adapter.Session);
            processor.ProcessPacket(forwarded, new EnvelopeConnection { PlayerId = 1 });
            SequenceEqual(new (ushort, bool)[] { (3, false) }, deliveries, "peer receives the original client's permissions");
        }
        finally
        {
            Multiplayer.UnregisterTransport(adapter);
            NebulaModAPI.MultiplayerSession = null!;
            NebulaPlayerRoster.Players = null;
            GameMain.data = previous;
            GameMain.localPlanet = previousPlanet;
        }
    }
}
