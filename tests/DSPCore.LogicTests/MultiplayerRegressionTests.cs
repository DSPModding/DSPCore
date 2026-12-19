using System;
using System.Collections.Generic;
using DSPCore.NebulaAdapter;
using NebulaAPI;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void SessionSubscriptions()
    {
        var events = new List<string>();
        var host = new MultiplayerSessionState(true, true, false, 42, [7]);
        void Changed(MultiplayerSessionState state) => events.Add("session:" + state.LocalPlayerId);
        void Joined(ushort id)
        {
            events.Add("join:" + id);
            Multiplayer.OffPlayerJoined(Joined);
        }
        void Left(ushort id) => events.Add("leave:" + id);
        void Broken(ushort id) => throw new InvalidOperationException("bad subscriber");
        Multiplayer.OnSessionChanged(Changed);
        Multiplayer.OnPlayerJoined(Broken);
        Multiplayer.OnPlayerJoined(Joined);
        Multiplayer.OnPlayerLeft(Left);
        try
        {
            Multiplayer.NotifySessionChanged(host);
            True(Multiplayer.IsHost && !Multiplayer.IsClient && Multiplayer.IsMultiplayerActive, "host role");
            Equal((ushort)42, Multiplayer.LocalPlayerId, "published local id");
            Multiplayer.NotifyPlayerJoined(7);
            Equal(1, DspCore.Errors.Reports.Count, "failed subscriber isolated");
            True(Multiplayer.OffPlayerJoined(Broken), "remove failing subscriber");
            False(Multiplayer.OffPlayerJoined(Joined), "already removed inside callback");
            Multiplayer.NotifyPlayerJoined(8);
            Multiplayer.NotifyPlayerLeft(7);
            True(Multiplayer.OffPlayerLeft(Left), "unsubscribe leave");
            True(Multiplayer.OffSessionChanged(Changed), "unsubscribe session");
            Multiplayer.NotifyPlayerLeft(8);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            False(Multiplayer.IsMultiplayerActive, "reset role");
            SequenceEqual(new[] { "session:42", "join:7", "leave:7" }, events, "callbacks and unsubscribe");
        }
        finally
        {
            Multiplayer.OffSessionChanged(Changed);
            Multiplayer.OffPlayerJoined(Joined);
            Multiplayer.OffPlayerJoined(Broken);
            Multiplayer.OffPlayerLeft(Left);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
        }
    }

    private static void MultiplayerContextDispatch()
    {
        MultiplayerPacketContext? received = null;
        byte[]? bytes = null;
        void Accept(byte[] payload, MultiplayerPacketContext context) => (bytes, received) = (payload, context);
        Multiplayer.RegisterPacket("packet", "mod", Accept);
        Multiplayer.RegisterHostRelay(new MultiplayerRelayDescriptor("relay", "mod", _ => throw new Exception(), Accept));
        var sender = new MultiplayerPacketContext(27, false);
        True(Multiplayer.DispatchPacket("packet", [1], sender), "known packet");
        Equal(sender, received, "packet sender");
        Equal((byte)1, bytes![0], "packet data");
        True(Multiplayer.DispatchPacket("packet", [2]), "legacy packet overload");
        Equal(MultiplayerPacketContext.Local, received, "context-free local dispatch");
        True(Multiplayer.DispatchHostRelay("relay", [3], sender), "known relay");
        Equal(sender, received, "relay sender");
        Equal((byte)3, bytes![0], "relay data");
        False(Multiplayer.DispatchPacket("missing", [], sender), "unknown packet");
        False(Multiplayer.DispatchHostRelay("missing", [], sender), "unknown relay");
        Equal(0, DspCore.Errors.Reports.Count, "preferred context handler");
        Multiplayer.RegisterPacket("bad", "mod", (_, _) => throw new InvalidOperationException());
        True(Multiplayer.DispatchPacket("bad", [], sender), "found throwing handler");
        Equal(1, DspCore.Errors.Reports.Count, "context handler exception isolated");
    }

    private static void NebulaRouting()
    {
        var logger = new BepInEx.Logging.ManualLogSource();
        var adapter = new NebulaMultiplayerTransport(logger);
        var session = new Session { LocalPlayer = new NebulaAPI.Player { IsHost = false } };
        NebulaModAPI.MultiplayerSession = session;
        var network = session.Network;
        MultiplayerPacketContext? sender = null;
        Multiplayer.RegisterHostRelay(new MultiplayerRelayDescriptor("request", "mod", _ => throw new Exception(), (_, ctx) => sender = ctx));
        try
        {
            Equal((ushort)0, adapter.Session.LocalPlayerId, "null LocalPlayer.Data before LobbyResponse stays safe");
            Multiplayer.RegisterTransport(adapter);
            True(Multiplayer.IsClient, "client session published");
            int changes = 0;
            void Changed(MultiplayerSessionState state) => changes++;
            Multiplayer.OnSessionChanged(Changed);
            try
            {
                MultiplayerRuntime.Update();
                Equal(0, changes, "no repeated session event while awaiting handshake");
                session.LocalPlayer.Id = 45;
                MultiplayerRuntime.Update();
                MultiplayerRuntime.Update();
                Equal((ushort)45, Multiplayer.LocalPlayerId, "handshake supplies late client identity");
                Equal(1, changes, "client identity published once");
                Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
                MultiplayerRuntime.Update();
                Equal((ushort)0, Multiplayer.LocalPlayerId, "inactive session ignores stale player data");
                session.LocalPlayer.Data = null;
                Multiplayer.NotifySessionChanged(adapter.Session);
                session.LocalPlayer.Id = 46;
                MultiplayerRuntime.Update();
                Equal((ushort)46, Multiplayer.LocalPlayerId, "reconnect refreshes identity");
            }
            finally { Multiplayer.OffSessionChanged(Changed); }
            session.LocalPlayer.Id = 45;
            False(Multiplayer.SendPacketToPlayer(3, "p", []), "client cannot target");
            False(Multiplayer.SendPacketToOthers(3, "p", []), "client cannot exclude");
            Equal(0, network.MatchingCalls, "client never enters unsupported network method");
            Equal(2, logger.Warnings, "client rejections logged");
            True(Multiplayer.SendHostRelay("request", []), "client can still request host action");
            Equal(1, network.Broadcasts, "client sent to host");
            True(sender == null, "client did not handle its own relay");
            session.IsServer = true;
            session.LocalPlayer.IsHost = true;
            Multiplayer.NotifySessionChanged(adapter.Session);
            True(Multiplayer.SendHostRelay("request", []), "local host relay");
            Equal(new MultiplayerPacketContext(45, true, true), sender, "actual host identity and local echo");
            MultiplayerPacketContext? recipient = null;
            Multiplayer.RegisterPacket("host-only", "mod", (_, ctx) => recipient = ctx);
            True(Multiplayer.SendPacket("host-only", [], MultiplayerSendTarget.Host), "host receives its own packet");
            Equal(sender, recipient, "host packet uses local host identity");
            Equal(1, network.Broadcasts, "host-only sends stay local");
            False(Multiplayer.SendHostRelay("missing", []), "unknown local relay");
            NebulaPlayerRoster.Players = null;
            False(Multiplayer.SendPacketToPlayer(3, "p", []), "missing roster cannot confirm a target");
            var roster = NebulaPlayerRoster.Players = new NebulaPlayerRoster.Roster();
            roster.Connected[45] = session.LocalPlayer;
            roster.Connected[new NebulaPlayerRoster.ConnectionKey(3, false)] = new NebulaAPI.Player { Id = 3 };
            False(Multiplayer.SendPacketToPlayer(45, "p", []), "host cannot target itself through remote transport");
            False(Multiplayer.SendPacketToPlayer(3, "p", []), "dead connection is not a target");
            Equal(0, network.MatchingCalls, "invalid targets do not invoke the network");
            roster.Connected.Clear();
            roster.Connected[3] = new NebulaAPI.Player { Id = 3 };
            roster.Connected[7] = new NebulaAPI.Player { Id = 7 };
            True(Multiplayer.SendPacketToPlayer(3, "p", []), "host targeted send");
            Equal((ushort)3, network.Recipient, "matching player only");
            True(Multiplayer.SendPacketToOthers(3, "p", []), "host exclude send");
            Equal((ushort)7, network.Recipient, "exclude player");
            session.Factories.PacketAuthor = 7;
            session.Factories.IsIncomingRequest.Value = true;
            True(Multiplayer.IsHandlingRemoteRequest && Multiplayer.RemoteRequestAuthor == 7, "remote author");
            Multiplayer.UnregisterTransport(new NebulaMultiplayerTransport(logger));
            True(Multiplayer.HasTransport && Multiplayer.IsHost, "stale unregister keeps current transport");
        }
        finally
        {
            Multiplayer.UnregisterTransport(adapter);
            NebulaPlayerRoster.Players = null;
            NebulaModAPI.MultiplayerSession = null!;
        }
        False(Multiplayer.HasTransport || Multiplayer.IsMultiplayerActive || Multiplayer.IsHandlingRemoteRequest, "transport released");
        False(Multiplayer.SendPacketToPlayer(3, "p", []), "no stale targeted send");
    }
}
