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
        var mod = DspCore.Bind("mod.envelope", ModKind.Standard);
        var deliveries = new List<(string, ushort, bool, bool, int)>();
        void Record(string kind, byte[] bytes, MultiplayerPacketContext ctx) =>
            deliveries.Add((kind, ctx.SenderPlayerId, ctx.SenderIsHost, ctx.IsLocalEcho, bytes[0]));
        mod.RegisterPacket("mode", (bytes, ctx) => Record("packet", bytes, ctx));
        mod.RegisterHostRelay("mode", (bytes, ctx) => Record("relay", bytes, ctx));
        var exports = new List<int>();
        var imports = new List<(int, int)>();
        mod.RegisterPlanetData("levels", id =>
        {
            exports.Add(id);
            return Multiplayer.Write(writer => writer.Write(1000 + id));
        }, (id, bytes) => Multiplayer.Read(bytes, r => imports.Add((id, r.ReadInt32()))));
        try
        {
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            NebulaModAPI.MultiplayerSession = client;
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.Packet, "mode", [8]), upstream);
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.HostRelay, "mode", [9]), upstream);
            var query = new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.PlanetDataRequest, "levels", [], 42);
            processor.ProcessPacket(query, upstream);
            Equal((0, 0), (exports.Count, upstream.SentPackets.Count), "client cannot serve planet data");
            Equal(1, deliveries.Count, "client ignores a relay even for a known packet ID");

            NebulaModAPI.MultiplayerSession = host;
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.Packet, "mode", [10]), requester);
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.HostRelay, "mode", [11]), requester);
            SequenceEqual(new (string, ushort, bool, bool, int)[]
            {
                ("packet", 1, true, false, 8), ("packet", 3, false, false, 10), ("relay", 3, false, false, 11)
            }, deliveries, "during handshake envelope kind selects the handler and the connection supplies the sender");
            processor.ProcessPacket(new(DSPCoreEnvelopeKind.PlanetDataRequest, "unknown", [], 43), requester);
            processor.ProcessPacket(query, requester);
            SequenceEqual(new[] { 42 }, exports, "only a known request exports data");
            Equal(1, requester.SentPackets.Count, "only the requester receives a reply");
            var response = requester.SentPackets[0];
            Equal((DSPCoreEnvelopeKind.PlanetDataResponse, "levels", 42), (response.Kind, response.Id, response.PlanetId), "reply correlation");
            processor.ProcessPacket(response, requester);
            Equal((0, 1), (imports.Count, requester.SentPackets.Count), "a client replaying a valid response cannot mutate host state or trigger a reply");
            NebulaModAPI.MultiplayerSession = client;
            processor.ProcessPacket(response, upstream);
            SequenceEqual(new[] { (42, 1042) }, imports, "early client applies the actual host response once");
            False(Multiplayer.IsMultiplayerActive || Multiplayer.IsHost || Multiplayer.IsClient, "envelope dispatch never publishes a session");
            Equal(0, DspCore.Errors.Reports.Count, "no swallowed handler failures");
        }
        finally
        {
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            NebulaModAPI.MultiplayerSession = null!;
            NebulaPlayerRoster.Players = null;
        }
    }

    private sealed class EnvelopeConnection : INebulaConnection
    {
        public ushort PlayerId { get; set; }

        public List<DSPCoreEnvelopePacket> SentPackets { get; } = new();

        public void SendPacket(object packet) => SentPackets.Add((DSPCoreEnvelopePacket)packet);
    }
}
