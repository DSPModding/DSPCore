using System;
using System.Collections.Generic;
using System.IO;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void MultiplayerSyncOrderingAndFailures()
    {
        MultiplayerPragmaticRuntime.ResetForTests();
        MultiplayerPragmaticRuntime.Initialize();
        var transport = new OrderingTransport();
        var replacement = new OrderingTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            var host = new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 2 });
            Multiplayer.NotifySessionChanged(host);

            // Empty roster during the handshake window accepts a valid remote identity, while a populated roster
            // rejects non-members. Roster refreshes must not reset pending sync state.
            int hostState = 0;
            var channel = Multiplayer.RegisterAutoSync(
                "ordering-state",
                "mod.ordering",
                w => w.Write(hostState),
                r => hostState = r.ReadInt32(),
                minIntervalSeconds: 0.05f,
                registerJoinSync: false);
            int typedTotal = 0, pingActor = 0;
            var typed = Multiplayer.RegisterHostCommand<int>(
                "ordering-add",
                "mod.ordering",
                (w, delta) => w.Write(delta),
                r => r.ReadInt32(),
                (delta, actor) => typedTotal += delta + actor,
                channel);
            var ping = Multiplayer.RegisterHostCommand(
                "ordering-ping",
                "mod.ordering",
                actor => pingActor += actor,
                channel);

            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));

            True(typed.Invoke(7), "client relays typed command");
            True(ping.Invoke(), "client relays parameterless command");
            Equal(2, transport.HostRelays.Count, "two command relays");
            void RelayCommands(MultiplayerPacketContext context)
            {
                foreach (var relay in transport.HostRelays)
                    True(Multiplayer.DispatchHostRelay(relay.Id, relay.Payload, context), "host command relay found");
            }

            var remote = new MultiplayerPacketContext(2, false);
            Multiplayer.NotifySessionChanged(host with { Players = Array.Empty<ushort>() });
            RelayCommands(new MultiplayerPacketContext(0, false));
            RelayCommands(new MultiplayerPacketContext(1, false));
            RelayCommands(new MultiplayerPacketContext(2, true));
            RelayCommands(new MultiplayerPacketContext(2, false, true));
            Equal((0, 0, false), (typedTotal, pingActor, channel.IsDirty), "invalid identities have no command side effects");
            RelayCommands(remote);
            Equal((9, 2), (typedTotal, pingActor), "empty roster accepts valid remote command identity");
            True(channel.IsDirty, "empty roster command marks associated channel dirty");

            Multiplayer.NotifySessionChanged(host with { Players = new ushort[] { 1, 2 } });
            True(channel.IsDirty, "roster refresh preserves pending dirty state");
            RelayCommands(new MultiplayerPacketContext(3, false));
            Equal((9, 2), (typedTotal, pingActor), "populated roster rejects non-member commands");
            RelayCommands(remote);
            Equal((18, 4), (typedTotal, pingActor), "populated roster accepts member commands");
            True(channel.IsDirty, "member command keeps channel dirty");

            Multiplayer.NotifySessionChanged(host with { Players = null! });
            RelayCommands(remote);
            Equal((18, 4), (typedTotal, pingActor), "unavailable roster rejects commands");
            True(channel.IsDirty, "unavailable roster refresh preserves pending dirty state");

            Multiplayer.NotifySessionChanged(host);
            True(channel.IsDirty, "restoring roster preserves pending dirty state");
            int sendsBeforeFlush = transport.PacketSends.Count;
            True(channel.FlushNow(), "host flushes pending snapshot after roster refreshes");
            Equal(sendsBeforeFlush + 1, transport.PacketSends.Count, "one snapshot sent");
            False(channel.IsDirty, "flush clears pending state");

            // Invalid sync intervals are rejected without retiring an existing channel.
            var interval = Multiplayer.RegisterAutoSync("ordering-interval", "mod.ordering", w => w.Write(1), _ => { }, 0.05f, registerJoinSync: false);
            foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue })
            {
                Reject<ArgumentOutOfRangeException>(() => Multiplayer.RegisterAutoSync("ordering-interval", "mod.ordering", _ => { }, _ => { }, invalid));
                Reject<ArgumentOutOfRangeException>(() => Multiplayer.SyncValue("ordering-value", "mod.ordering", 0, invalid));
            }
            True(interval.FlushNow(), "invalid interval keeps existing channel usable");

            // Role switch, transport replacement and identity loss during export cut off the stale send.
            bool switchIdentity = true;
            AutoSyncChannel? identityChannel = null;
            identityChannel = Multiplayer.RegisterAutoSync(
                "ordering-identity",
                "mod.ordering",
                w =>
                {
                    w.Write(1);
                    if (switchIdentity)
                    {
                        switchIdentity = false;
                        Multiplayer.NotifySessionChanged(Multiplayer.Session with { LocalPlayerId = 0 });
                    }
                },
                _ => { },
                0.05f,
                registerJoinSync: false);
            int sendsBeforeIdentity = transport.PacketSends.Count;
            False(identityChannel.FlushNow(), "identity loss during export aborts send");
            Equal(sendsBeforeIdentity, transport.PacketSends.Count, "no packet after identity loss");
            Multiplayer.NotifySessionChanged(host);

            bool switchRole = true;
            var roleChannel = Multiplayer.RegisterAutoSync(
                "ordering-role",
                "mod.ordering",
                w =>
                {
                    w.Write(1);
                    if (switchRole)
                    {
                        switchRole = false;
                        Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));
                    }
                },
                _ => { },
                0.05f,
                registerJoinSync: false);
            int sendsBeforeRole = transport.PacketSends.Count;
            False(roleChannel.FlushNow(), "role switch during export aborts send");
            Equal(sendsBeforeRole, transport.PacketSends.Count, "no packet after role switch");
            Multiplayer.NotifySessionChanged(host);

            bool replaceTransport = true;
            var transportChannel = Multiplayer.RegisterAutoSync(
                "ordering-transport",
                "mod.ordering",
                w =>
                {
                    w.Write(1);
                    if (replaceTransport)
                    {
                        replaceTransport = false;
                        Multiplayer.RegisterTransport(replacement);
                    }
                },
                _ => { },
                0.05f,
                registerJoinSync: false);
            int sendsBeforeTransport = transport.PacketSends.Count;
            False(transportChannel.FlushNow(), "transport replacement during export aborts send");
            Equal(sendsBeforeTransport, transport.PacketSends.Count, "no packet on old transport");
            Equal(0, replacement.PacketSends.Count, "no packet on replacement transport");
            Multiplayer.RegisterTransport(transport);
            Multiplayer.NotifySessionChanged(host);

            bool refreshRoster = true;
            var rosterChannel = Multiplayer.RegisterAutoSync(
                "ordering-roster",
                "mod.ordering",
                w =>
                {
                    w.Write(1);
                    if (refreshRoster)
                    {
                        refreshRoster = false;
                        Multiplayer.NotifySessionChanged(Multiplayer.Session with { Players = new ushort[] { 1, 2, 3 } });
                    }
                },
                _ => { },
                0.05f,
                registerJoinSync: false);
            int sendsBeforeRoster = transport.PacketSends.Count;
            True(rosterChannel.FlushNow(), "roster refresh during export preserves send");
            Equal(sendsBeforeRoster + 1, transport.PacketSends.Count, "packet sent after roster refresh");
            Multiplayer.NotifySessionChanged(host);

            bool changeHostId = true;
            var idChangeChannel = Multiplayer.RegisterAutoSync(
                "ordering-id-change",
                "mod.ordering",
                w =>
                {
                    w.Write(1);
                    if (changeHostId)
                    {
                        changeHostId = false;
                        Multiplayer.NotifySessionChanged(Multiplayer.Session with { LocalPlayerId = 2 });
                    }
                },
                _ => { },
                0.05f,
                registerJoinSync: false);
            int sendsBeforeIdChange = transport.PacketSends.Count;
            False(idChangeChannel.FlushNow(), "host identity change during export aborts send");
            Equal(sendsBeforeIdChange, transport.PacketSends.Count, "no packet after host identity change");
            Multiplayer.NotifySessionChanged(host);

            // Host snapshots that arrive before the adapter publishes the client session are buffered and applied once.
            var synced = Multiplayer.SyncValue("ordering-signal", "mod.ordering", 0, minIntervalSeconds: 0.05f);
            var observed = new List<int>();
            synced.Changed += v => observed.Add(v);
            synced.Value = 7;
            synced.FlushNow();
            var hostSnapshot = transport.PacketSends[^1];
            synced.Value = 0;
            observed.Clear();

            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            Multiplayer.DispatchPacket(hostSnapshot.Id, hostSnapshot.Payload, new MultiplayerPacketContext(1, SenderIsHost: true));
            Multiplayer.DispatchPacket(hostSnapshot.Id, Multiplayer.Write(w => w.Write(99)), new MultiplayerPacketContext(3, false));
            Equal(0, synced.Value, "host snapshot buffered while client role is unpublished");
            Equal(0, observed.Count, "buffered host snapshot does not notify before session activates");
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));
            Equal(7, synced.Value, "buffered host snapshot applied after client session activates");
            SequenceEqual(new[] { 7 }, observed, "buffered host snapshot notifies once");

            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            Multiplayer.DispatchPacket(hostSnapshot.Id, Multiplayer.Write(w => w.Write(8)), new MultiplayerPacketContext(1, true));
            Multiplayer.DispatchPacket(hostSnapshot.Id, Multiplayer.Write(w => w.Write(9)), new MultiplayerPacketContext(1, true));
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));
            Equal(9, synced.Value, "latest buffered host snapshot wins");
            SequenceEqual(new[] { 7, 9 }, observed, "only latest buffered host snapshot notifies");

            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            Multiplayer.DispatchPacket(hostSnapshot.Id, Multiplayer.Write(w => w.Write(11)), new MultiplayerPacketContext(1, true));
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 2 }));
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));
            Equal(9, synced.Value, "buffered host snapshot cleared when local becomes host");

            // Deferred join snapshots must not overwrite a newer live snapshot or a newer buffered handshake snapshot.
            int joinValue = 0;
            var joinEvents = new List<int>();
            var joinChannel = Multiplayer.RegisterAutoSync(
                "ordering-join",
                "mod.ordering",
                w => w.Write(joinValue),
                r =>
                {
                    joinValue = r.ReadInt32();
                    joinEvents.Add(joinValue);
                },
                0.05f,
                registerJoinSync: true);

            MultiplayerRuntime.QueueJoinState(joinChannel.PacketId, Multiplayer.Write(w => w.Write(1)));
            Multiplayer.DispatchPacket(joinChannel.PacketId, Multiplayer.Write(w => w.Write(2)), new MultiplayerPacketContext(1, true));
            Equal(2, joinValue, "live host snapshot applies before world ready");
            MultiplayerRuntime.FlushPendingJoinStates();
            Equal(2, joinValue, "deferred join snapshot cannot overwrite newer live packet");
            SequenceEqual(new[] { 2 }, joinEvents, "superseded deferred join snapshot skipped");

            Multiplayer.DispatchPacket(joinChannel.PacketId, Multiplayer.Write(w => w.Write(3)), new MultiplayerPacketContext(1, true));
            MultiplayerRuntime.QueueJoinState(joinChannel.PacketId, Multiplayer.Write(w => w.Write(4)));
            MultiplayerRuntime.FlushPendingJoinStates();
            Equal(3, joinValue, "late deferred join snapshot ignored after newer live packet");
            SequenceEqual(new[] { 2, 3 }, joinEvents, "late deferred join snapshot not applied");

            MultiplayerRuntime.QueueJoinState(joinChannel.PacketId, Multiplayer.Write(w => w.Write(5)));
            MultiplayerRuntime.FlushPendingJoinStates();
            Equal(5, joinValue, "deferred join snapshot applies when no newer packet arrived");
            SequenceEqual(new[] { 2, 3, 5 }, joinEvents, "deferred join snapshot applied once");

            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            MultiplayerRuntime.QueueJoinState(joinChannel.PacketId, Multiplayer.Write(w => w.Write(6)));
            Multiplayer.DispatchPacket(joinChannel.PacketId, Multiplayer.Write(w => w.Write(7)), new MultiplayerPacketContext(1, true));
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));
            Equal(7, joinValue, "buffered live host snapshot applies after client session activates");
            MultiplayerRuntime.FlushPendingJoinStates();
            Equal(7, joinValue, "deferred join snapshot cannot overwrite buffered live snapshot");
            SequenceEqual(new[] { 2, 3, 5, 7 }, joinEvents, "buffered live snapshot superseded deferred join state");

            int reentrantValue = 0;
            var reentrantChannel = Multiplayer.RegisterAutoSync(
                "ordering-join-reentrant",
                "mod.ordering",
                w => w.Write(reentrantValue),
                r => reentrantValue = r.ReadInt32(),
                0.05f,
                registerJoinSync: true);
            Multiplayer.RegisterModSyncWhenWorldReady(
                "mod.ordering.trigger",
                "1",
                null,
                _ =>
                {
                    Multiplayer.DispatchPacket(reentrantChannel.PacketId, Multiplayer.Write(w => w.Write(31)), new MultiplayerPacketContext(1, true));
                });
            MultiplayerRuntime.QueueJoinState("mod.ordering.trigger", Array.Empty<byte>());
            MultiplayerRuntime.QueueJoinState(reentrantChannel.PacketId, Multiplayer.Write(w => w.Write(30)));
            MultiplayerRuntime.FlushPendingJoinStates();
            Equal(31, reentrantValue, "reentrant live snapshot wins over remaining deferred imports");

            // Host state-change broadcasts that arrive during the handshake window are buffered in order,
            // flushed on client activation, and cleared when the local role becomes host.
            int stateValue = 0;
            var stateEvents = new List<int>();
            Multiplayer.RegisterStateChange("mod.ordering/state", "mod.ordering", r =>
            {
                stateValue = r.ReadInt32();
                stateEvents.Add(stateValue);
                return true;
            });
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            Multiplayer.DispatchPacket("mod.ordering/state", Multiplayer.Write(w => w.Write(21)), new MultiplayerPacketContext(1, true));
            Equal(0, stateEvents.Count, "host state change buffered while client role is unpublished");
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));
            Equal(21, stateValue, "buffered state change applied after client session activates");
            SequenceEqual(new[] { 21 }, stateEvents, "buffered state change applied once");

            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            Multiplayer.DispatchPacket("mod.ordering/state", Multiplayer.Write(w => w.Write(23)), new MultiplayerPacketContext(1, true));
            Multiplayer.DispatchPacket("mod.ordering/state", Multiplayer.Write(w => w.Write(24)), new MultiplayerPacketContext(1, true));
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));
            SequenceEqual(new[] { 21, 23, 24 }, stateEvents, "buffered state changes apply in arrival order");

            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            Multiplayer.DispatchPacket("mod.ordering/state", Multiplayer.Write(w => w.Write(25)), new MultiplayerPacketContext(1, true));
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 2 }));
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));
            SequenceEqual(new[] { 21, 23, 24 }, stateEvents, "buffered state change cleared when local becomes host");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            MultiplayerPragmaticRuntime.ResetForTests();
        }
    }

    private sealed class OrderingTransport : IMultiplayerSessionTransport
    {
        public readonly List<(string Id, byte[] Payload)> PacketSends = new();
        public readonly List<(string Id, byte[] Payload)> HostRelays = new();
        public readonly List<(ushort PlayerId, string Id, byte[] Payload)> TargetedSends = new();
        public readonly List<(ushort Excluded, string Id, byte[] Payload)> OthersSends = new();

        public MultiplayerSessionState Session => Multiplayer.Session;
        public bool IsHandlingRemoteRequest { get; set; }
        public ushort RemoteRequestAuthor => 0;

        public bool SendPacket(string packetId, byte[] payload, MultiplayerSendTarget target, int targetId)
        {
            PacketSends.Add((packetId, payload));
            return true;
        }

        public bool SendHostRelay(string packetId, byte[] payload)
        {
            HostRelays.Add((packetId, payload));
            return true;
        }

        public bool RequestPlanetData(string requestId, int planetId) => true;

        public bool SendPacketToPlayer(string packetId, byte[] payload, ushort playerId)
        {
            TargetedSends.Add((playerId, packetId, payload));
            return true;
        }

        public bool SendPacketToOthers(string packetId, byte[] payload, ushort excludedPlayerId)
        {
            OthersSends.Add((excludedPlayerId, packetId, payload));
            return true;
        }
    }
}
