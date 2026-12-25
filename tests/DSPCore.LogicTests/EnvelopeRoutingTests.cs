using System;
using System.Collections.Generic;
using DSPCore.NebulaAdapter;
using NebulaAPI;
using NebulaAPI.Networking;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void EnvelopeRouting()
    {
        var processor = new DSPCoreEnvelopePacketProcessor();
        var client = new Session();
        client.LocalPlayer.Id = 7;
        var host = new Session { IsServer = true };
        host.LocalPlayer.Id = 1;
        host.LocalPlayer.IsHost = true;
        var upstream = new EnvelopeConnection { PlayerId = 1 };
        var requester = new EnvelopeConnection { PlayerId = 3 };
        var previousSession = NebulaModAPI.MultiplayerSession;
        var previousRoster = NebulaPlayerRoster.Players;
        var previousData = GameMain.data;
        var previousPlanet = GameMain.localPlanet;
        var adapter = new NebulaMultiplayerTransport(new BepInEx.Logging.ManualLogSource());
        var mod = DspCore.Bind("mod.envelope", ModKind.Standard);
        var deliveries = new List<(string, ushort, bool, bool, int)>();
        void Record(string kind, byte[] bytes, MultiplayerPacketContext ctx) =>
            deliveries.Add((kind, ctx.SenderPlayerId, ctx.SenderIsHost, ctx.IsLocalEcho, bytes[0]));
        mod.RegisterPacket("mode", (bytes, ctx) => Record("packet", bytes, ctx));
        mod.RegisterHostRelay("mode", (bytes, ctx) => Record("relay", bytes, ctx));
        Multiplayer.RegisterPacket("host-state", "mod.envelope", (bytes, ctx) => Record("host-only", bytes, ctx));
        var exports = new List<int>();
        var imports = new List<(int, int)>();
        mod.RegisterPlanetData("levels", id =>
        {
            exports.Add(id);
            return Multiplayer.Write(writer => writer.Write(1000 + id));
        }, (id, bytes) => Multiplayer.Read(bytes, r => imports.Add((id, r.ReadInt32()))));
        try
        {
            GameMain.data = new GameData { galaxy = new GalaxyData { stars = [new StarData { id = 1 }] } };
            GameMain.localPlanet = new PlanetData { id = 101 };
            NebulaModAPI.MultiplayerSession = null!;
            Multiplayer.RegisterTransport(adapter);
            NebulaModAPI.MultiplayerSession = client;
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.Packet, "mode", [7]), requester);
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.Packet, "mode", [8]), upstream);
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.HostRelay, "mode", [9]), upstream);
            var query = new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.PlanetDataRequest, "levels", [], 101);
            processor.ProcessPacket(query, upstream);
            Equal((0, 0), (exports.Count, upstream.SentPackets.Count), "client cannot serve planet data");
            MultiplayerRuntime.Update();
            Equal(0, deliveries.Count, "upstream data waits for the published client role");
            False(Multiplayer.IsMultiplayerActive, "processing an envelope does not publish a session");
            Multiplayer.NotifySessionChanged(adapter.Session);
            MultiplayerRuntime.Update();
            MultiplayerRuntime.Update();
            Equal(1, deliveries.Count, "only the upstream packet drains, ignoring the relay and a foreign connection");

            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            NebulaModAPI.MultiplayerSession = host;
            NebulaPlayerRoster.Players = new NebulaPlayerRoster.Roster();
            NebulaPlayerRoster.Players.Connected[3] = new NebulaAPI.Player { Id = 3 };
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.HostRelay, "mode", [9]), requester);
            processor.ProcessPacket(query, requester);
            Equal((1, 0), (deliveries.Count, exports.Count), "unpublished host cannot serve clients");
            Multiplayer.NotifySessionChanged(adapter.Session);
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.Packet, "host-state", [9]), requester);
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.Packet, "mode", [9], 101), requester);
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.Packet, "mode", [10]), requester);
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.HostRelay, "mode", [11]), requester);
            SequenceEqual(new (string, ushort, bool, bool, int)[]
            {
                ("packet", 0, true, false, 8), ("packet", 3, false, false, 10), ("relay", 3, false, false, 11)
            }, deliveries, "upstream ID is unknown and only registered client channels accept remote users");
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.PlanetDataRequest, "unknown", [], 101), requester);
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.PlanetDataRequest, "levels", [], 42), requester);
            processor.ProcessPacket(query, requester);
            SequenceEqual(new[] { 101 }, exports, "only a known request for a valid planet exports data");
            Equal(1, requester.SentPackets.Count, "only the requester receives a reply");
            var response = requester.SentPackets[0];
            Equal((DSPCoreEnvelopeKind.PlanetDataResponse, "levels", 101), (response.Kind, response.Id, response.PlanetId), "reply correlation");
            processor.ProcessPacket(response, requester);
            Equal((0, 1), (imports.Count, requester.SentPackets.Count), "a client replaying a valid response cannot mutate host state or trigger a reply");
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            NebulaModAPI.MultiplayerSession = client;
            NebulaPlayerRoster.Players = null;
            processor.ProcessPacket(response, upstream);
            Equal(0, imports.Count, "an early response cannot mutate the loading world");
            Multiplayer.NotifySessionChanged(adapter.Session);
            MultiplayerRuntime.Update();
            MultiplayerRuntime.Update();
            SequenceEqual(new[] { (101, 1101) }, imports, "early client applies the actual host response once");
            Equal(0, DspCore.Errors.Reports.Count, "no swallowed handler failures");
        }
        finally
        {
            Multiplayer.UnregisterTransport(adapter);
            NebulaModAPI.MultiplayerSession = previousSession;
            NebulaPlayerRoster.Players = previousRoster;
            GameMain.data = previousData;
            GameMain.localPlanet = previousPlanet;
        }
    }

    private sealed class EnvelopeConnection : INebulaConnection
    {
        public ushort PlayerId { get; set; }

        public List<DSPCoreEnvelopePacket> SentPackets { get; } = new();

        public void SendPacket(object packet) => SentPackets.Add((DSPCoreEnvelopePacket)packet);
    }
}
