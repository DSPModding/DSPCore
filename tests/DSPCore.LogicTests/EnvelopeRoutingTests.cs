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
        try
        {
            // Role not yet published in DSPCore: the envelope processor must still derive
            // sender host authority from the active Nebula session snapshot.
            MultiplayerPacketContext? observed = null;
            byte[]? payloadSeen = null;
            Multiplayer.RegisterPacket("test.envelope.role", "mod.envelope", (payload, context) =>
            {
                payloadSeen = payload;
                observed = context;
            });

            var clientSession = new Session { IsServer = false };
            clientSession.LocalPlayer.Id = 7;
            NebulaModAPI.MultiplayerSession = clientSession;
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            False(Multiplayer.IsMultiplayerActive, "DSPCore role remains unpublished on client side");
            False(Multiplayer.IsClient, "unpublished DSPCore session does not report client role");

            processor.ProcessPacket(
                new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.Packet, "test.envelope.role", new byte[] { 1, 2 }),
                new EnvelopeConnection { PlayerId = 1 });
            True(observed != null, "host packet dispatches while DSPCore role is unpublished");
            Equal((ushort)1, observed!.SenderPlayerId, "sender id comes from the connection");
            True(observed!.SenderIsHost, "client-side receive marks the host sender as authoritative during handshake");
            False(observed!.IsLocalEcho, "remote envelope is not local echo");
            SequenceEqual(new byte[] { 1, 2 }, payloadSeen!, "packet payload reaches the handler");

            observed = null;
            var hostSession = new Session { IsServer = true };
            hostSession.LocalPlayer.Id = 1;
            hostSession.LocalPlayer.IsHost = true;
            NebulaModAPI.MultiplayerSession = hostSession;
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            False(Multiplayer.IsMultiplayerActive, "DSPCore role remains unpublished on host side");
            False(Multiplayer.IsHost, "unpublished DSPCore session does not report host role");

            processor.ProcessPacket(
                new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.Packet, "test.envelope.role", new byte[] { 3 }),
                new EnvelopeConnection { PlayerId = 3 });
            True(observed != null, "client packet dispatches on host while DSPCore role is unpublished");
            Equal((ushort)3, observed!.SenderPlayerId, "client sender id comes from the connection");
            False(observed!.SenderIsHost, "host-side receive does not mark a client sender as host");
            False(observed!.IsLocalEcho, "remote client envelope is not local echo");

            // Planet response: host answers a request and a client imports an early response
            // while the DSPCore session is still unpublished.
            int exportedPlanet = 0;
            int hostImports = 0;
            Multiplayer.RegisterPlanetData(
                "test.envelope.planet",
                "mod.envelope",
                planetId =>
                {
                    exportedPlanet = planetId;
                    return new byte[] { 9, 8, 7 };
                },
                (_, _) => { hostImports++; });
            var requester = new EnvelopeConnection { PlayerId = 3 };
            processor.ProcessPacket(
                new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.PlanetDataRequest, "test.envelope.planet", Array.Empty<byte>(), 42),
                requester);
            Equal(42, exportedPlanet, "host exports the requested planet");
            Equal(1, requester.SentPackets.Count, "host sends one planet data response");
            var response = requester.SentPackets[0];
            Equal(DSPCoreEnvelopeKind.PlanetDataResponse, response.Kind, "planet reply kind");
            Equal("test.envelope.planet", response.Id, "planet reply request id");
            Equal(42, response.PlanetId, "planet reply planet id");
            SequenceEqual(new byte[] { 9, 8, 7 }, response.Payload, "planet reply payload");
            Equal(0, hostImports, "host does not import its own planet response");

            int clientImports = 0;
            int clientPlanet = 0;
            byte[]? clientPayload = null;
            Multiplayer.RegisterPlanetData(
                "test.envelope.planet.client",
                "mod.envelope",
                _ => throw new InvalidOperationException("client must not export planet data"),
                (planetId, payload) =>
                {
                    clientImports++;
                    clientPlanet = planetId;
                    clientPayload = payload;
                });
            NebulaModAPI.MultiplayerSession = clientSession;
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            processor.ProcessPacket(
                new DSPCoreEnvelopePacket(
                    DSPCoreEnvelopeKind.PlanetDataResponse,
                    "test.envelope.planet.client",
                    new byte[] { 4, 5 },
                    77),
                new EnvelopeConnection { PlayerId = 1 });
            Equal(1, clientImports, "client imports early planet response during handshake");
            Equal(77, clientPlanet, "early planet response planet id");
            SequenceEqual(new byte[] { 4, 5 }, clientPayload!, "early planet response payload");
            False(Multiplayer.IsMultiplayerActive, "DSPCore session stayed unpublished for early planet response");

            // Host rejects a forged planet response from a client.
            NebulaModAPI.MultiplayerSession = hostSession;
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            int forgedImports = 0;
            Multiplayer.RegisterPlanetData(
                "test.envelope.planet.fake",
                "mod.envelope",
                _ => Array.Empty<byte>(),
                (_, _) => { forgedImports++; });
            var forger = new EnvelopeConnection { PlayerId = 3 };
            processor.ProcessPacket(
                new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.PlanetDataResponse, "test.envelope.planet.fake", new byte[] { 1 }, 5),
                forger);
            Equal(0, forgedImports, "host ignores a planet response forged by a client");
            Equal(0, forger.SentPackets.Count, "host does not answer a forged planet response");

            // Client ignores a fake host relay; the host still dispatches a real client relay.
            NebulaModAPI.MultiplayerSession = clientSession;
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            int relayCalls = 0;
            MultiplayerPacketContext? relayContext = null;
            Multiplayer.RegisterHostRelay("test.envelope.relay", "mod.envelope", (_, context) =>
            {
                relayCalls++;
                relayContext = context;
            });
            processor.ProcessPacket(
                new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.HostRelay, "test.envelope.relay", new byte[] { 6 }),
                new EnvelopeConnection { PlayerId = 1 });
            Equal(0, relayCalls, "client ignores a forged host relay envelope");
            True(relayContext == null, "client does not dispatch relay context for a forged host relay");

            NebulaModAPI.MultiplayerSession = hostSession;
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            processor.ProcessPacket(
                new DSPCoreEnvelopePacket(DSPCoreEnvelopeKind.HostRelay, "test.envelope.relay", new byte[] { 7 }),
                new EnvelopeConnection { PlayerId = 3 });
            Equal(1, relayCalls, "host dispatches a client host relay");
            Equal((ushort)3, relayContext!.SenderPlayerId, "relay preserves the client sender id");
            False(relayContext!.SenderIsHost, "host relay does not promote a client sender to host");

            Equal(0, DspCore.Errors.Reports.Count, "envelope routing reports no handler errors");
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
