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
        var a = DspCore.Bind("roster.a", ModKind.Standard);
        var b = DspCore.Bind("roster.b", ModKind.Standard);
        using var sessionSub = a.OnSessionChanged(state => events.Add($"session:{state.LocalPlayerId}/{Multiplayer.LocalPlayerId}"));
        using var brokenSub = b.OnPlayerJoined(_ => throw new InvalidOperationException("bad subscriber"));
        IDisposable? joinedSub = null, peer = null, late = null;
        joinedSub = a.OnPlayerJoined(id =>
        {
            events.Add("join:" + id);
            joinedSub!.Dispose();
            peer!.Dispose();
            late = b.OnPlayerJoined(next => events.Add("late:" + next));
        });
        peer = b.OnPlayerJoined(id => events.Add("peer:" + id));
        using var leftSub = b.OnPlayerLeft(id => events.Add("leave:" + id));
        try
        {
            Multiplayer.NotifySessionChanged(host);
            True(Multiplayer.IsHost && !Multiplayer.IsClient && Multiplayer.IsMultiplayerActive, "host role");
            Equal((ushort)42, Multiplayer.LocalPlayerId, "published local id");
            Multiplayer.NotifyPlayerJoined(7);
            Equal(1, DspCore.Errors.Reports.Count, "failed subscriber isolated");
            brokenSub.Dispose();
            joinedSub.Dispose();
            Multiplayer.NotifyPlayerJoined(8);
            Multiplayer.NotifyPlayerLeft(7);
            leftSub.Dispose();
            sessionSub.Dispose();
            Multiplayer.NotifyPlayerLeft(8);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            False(Multiplayer.IsMultiplayerActive, "reset role");
            SequenceEqual(new[] { "session:42/42", "join:7", "peer:7", "late:8", "leave:7" }, events, "callbacks and unsubscribe");
        }
        finally
        {
            sessionSub.Dispose();
            joinedSub.Dispose();
            peer.Dispose();
            late?.Dispose();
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
        var recovered = new List<(ushort, byte)>();
        Multiplayer.RegisterPacket("bad", "mod", (payload, context) => recovered.Add((context.SenderPlayerId, payload[0])));
        True(Multiplayer.DispatchPacket("bad", [4], new MultiplayerPacketContext(19, false)), "replacement after a failed handler is active");
        SequenceEqual(new (ushort, byte)[] { (19, 4) }, recovered, "replacement sees only the new sender and payload");
        Equal(1, DspCore.Errors.Reports.Count, "replacement does not invoke the failed handler again");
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
            var subscription = Multiplayer.OnSessionChanged(Changed);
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
            finally { subscription.Dispose(); }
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
            False(Multiplayer.SendPacketToPlayer(0, "p", []), "zero is not a remote target");
            False(Multiplayer.SendPacketToOthers(3, "p", []), "excluding the only peer leaves no recipients");
            Equal(0, network.MatchingCalls, "empty recipient set never reaches the network");
            roster.Connected[7] = new NebulaAPI.Player { Id = 7 };
            True(Multiplayer.SendPacketToPlayer(3, "p", []), "host targeted send");
            Equal((ushort)3, network.Recipient, "matching player only");
            True(Multiplayer.SendPacketToOthers(3, "p", []), "host exclude send");
            Equal((ushort)7, network.Recipient, "exclude player");
            roster.Connected.Remove(3);
            False(Multiplayer.SendPacketToPlayer(3, "p", []), "disconnected player cannot be reached through cached roster state");
            True(Multiplayer.SendPacketToPlayer(7, "p", []), "surviving peer remains reachable");
            Equal((ushort)7, network.Recipient, "surviving peer receives the packet");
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
