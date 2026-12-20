using System;
using System.Diagnostics;
using BepInEx.Logging;
using DSPCore.NebulaAdapter;
using NebulaAPI;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void InventoryRetryIdempotency()
    {
        MultiplayerInventoryRuntime.ResetForTests();
        MultiplayerInventoryRuntime.Initialize();
        var transport = new StateChangeTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 12 }));
            foreach (float invalid in new[] { float.NaN, float.NegativeInfinity, float.PositiveInfinity, 1e15f })
            {
                Reject<ArgumentOutOfRangeException>(() => MultiplayerInventoryRuntime.RequestGivePlayerItem(12, 1101, 1, 0, null, "ClientBob", invalid));
                Reject<ArgumentOutOfRangeException>(() => MultiplayerInventoryRuntime.RequestTakePlayerItem(12, 1101, 1, null, invalid));
            }
            Equal(0, transport.TargetedSends.Count, "invalid inventory timeouts send nothing");
            PlayerInventoryResult result = default;
            Multiplayer.RequestGivePlayerItem(12, 1101, 5, 2, r => result = r, "ClientBob");
            Equal(1, transport.TargetedSends.Count, "initial give request sent to connected player");
            var first = transport.TargetedSends[0];
            Equal((ushort)12, first.PlayerId, "give request target");
            Equal("dspcore.mp.inv.give.req", first.Id, "give request packet id");
            Equal(28, first.Payload.Length, "give request carries stable delivery token");
            long firstRequestId = BitConverter.ToInt64(first.Payload, 0);
            long deliveryToken = BitConverter.ToInt64(first.Payload, 20);
            True(firstRequestId > 0, "request id generated");
            True(deliveryToken < 0, "delivery token uses collision-free negative space");

            long future = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 20;
            MultiplayerInventoryRuntime.UpdateAt(future);
            Equal(PlayerInventoryResultStatus.QueuedForReconnect, result.Status, "lost ack timeout queues delivery");
            Equal(1, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("ClientBob"), "timed out give stays queued");
            MultiplayerInventoryRuntime.UpdateAt(future);
            Equal(2, transport.TargetedSends.Count, "timed retry dispatches queued give");
            var retry = transport.TargetedSends[^1];
            Equal(12, retry.PlayerId, "retry target");
            long retryRequestId = BitConverter.ToInt64(retry.Payload, 0);
            long retryToken = BitConverter.ToInt64(retry.Payload, 20);
            True(retryRequestId != firstRequestId, "disconnect/timeout retry uses a new request id");
            Equal(deliveryToken, retryToken, "retry keeps stable delivery token");

            var package = new StorageComponent { size = 4, isPlayerInventory = true, grids = new StorageComponent.GRID[4] };
            StorageComponent.itemStackCount = new int[2000];
            StorageComponent.itemStackCount[1101] = 100;
            GameMain.data = new GameData { mainPlayer = new Player { package = package, sandCount = 0 } };
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 12, new ushort[] { 12 }));

            Multiplayer.DispatchPacket("dspcore.mp.inv.give.req", first.Payload, new MultiplayerPacketContext(1, true));
            Equal(5, package.GetItemCount(1101), "first delivery applies once");
            Equal(1, transport.HostRelays.Count, "first delivery acknowledges once");
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 0, Array.Empty<ushort>()));
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 13, new ushort[] { 13 }));
            Multiplayer.DispatchPacket("dspcore.mp.inv.give.req", retry.Payload, new MultiplayerPacketContext(1, true));
            Equal(5, package.GetItemCount(1101), "lost ack retry does not duplicate items");
            Equal(2, transport.HostRelays.Count, "cached receipt replays acknowledgement");
            long replayedId = 0;
            int replayedActual = 0;
            Multiplayer.Read(transport.HostRelays[^1].Payload, r =>
            {
                replayedId = r.ReadInt64();
                r.ReadByte();
                replayedActual = r.ReadInt32();
            });
            Equal(retryRequestId, replayedId, "replayed acknowledgement matches new request id");
            Equal(5, replayedActual, "replayed acknowledgement keeps delivered count");

            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 12 }));
            int cancelled = 0;
            Multiplayer.RequestGivePlayerItem(12, 1101, 1, 0, _ => cancelled++, "previous");
            var save = new MultiplayerInventoryRuntime.PendingDeliverySaveHandler();
            save.IntoOtherSave();
            MultiplayerInventoryRuntime.UpdateAt(Stopwatch.GetTimestamp() + Stopwatch.Frequency * 60);
            Equal(0, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("previous"), "old request cannot requeue into new world");
            Equal(1, cancelled, "world replacement completes pending callbacks exactly once");

            var frame = Multiplayer.Write(w =>
            {
                w.Write(2); w.Write(1); w.Write("current"); w.Write(1101); w.Write(5); w.Write(2); w.Write(-123L);
            });
            Multiplayer.Read(frame, save.Import);
            var bad = Multiplayer.Write(w =>
            {
                w.Write(2); w.Write(2); w.Write(frame, 8, frame.Length - 8); w.Write(frame, 8, frame.Length - 8);
            });
            Reject<System.IO.InvalidDataException>(() => Multiplayer.Read(bad, save.Import));
            SequenceEqual(frame, Multiplayer.Write(save.Export), "duplicate tokens leave prior queue intact");
            Reject<System.IO.InvalidDataException>(() => Multiplayer.Read(frame[..^1], save.Import));
            SequenceEqual(frame, Multiplayer.Write(save.Export), "truncated delivery does not partially replace queue");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            MultiplayerInventoryRuntime.ResetForTests();
            GameMain.data = null;
        }
    }

    private static void InventoryNotReadyAndPartialRetries()
    {
        MultiplayerInventoryRuntime.ResetForTests();
        MultiplayerInventoryRuntime.Initialize();
        var transport = new StateChangeTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 12 }));
            PlayerInventoryResult partial = default;
            Multiplayer.RequestGivePlayerItem(12, 1101, 10, 4, r => partial = r, "ClientBob");
            var first = transport.TargetedSends[^1];
            long firstRequestId = BitConverter.ToInt64(first.Payload, 0);
            long firstToken = BitConverter.ToInt64(first.Payload, 20);
            byte[] partialAck = Multiplayer.Write(w =>
            {
                w.Write(firstRequestId);
                w.Write((byte)PlayerInventoryResultStatus.Partial);
                w.Write(4);
                w.Write(1);
                w.Write(6);
            });
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", partialAck, new MultiplayerPacketContext(12, false));
            Equal(PlayerInventoryResultStatus.Partial, partial.Status, "partial delivery reported");
            Equal(6, partial.RemainingCount, "partial remainder preserved in receipt");
            Equal(1, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("ClientBob"), "partial remainder queued");

            Multiplayer.DeliverPendingPlayerItems(12, "ClientBob");
            var remainder = transport.TargetedSends[^1];
            long remainderRequestId = BitConverter.ToInt64(remainder.Payload, 0);
            long remainderToken = BitConverter.ToInt64(remainder.Payload, 20);
            True(remainderRequestId != firstRequestId, "remainder retry uses a new request id");
            True(remainderToken != firstToken, "partial remainder starts a new delivery token");
            Equal(6, BitConverter.ToInt32(remainder.Payload, 12), "remainder request carries only undelivered quantity");
            Equal(3, BitConverter.ToInt32(remainder.Payload, 16), "remainder request keeps uncredited points");

            byte[] unavailableAck = Multiplayer.Write(w =>
            {
                w.Write(remainderRequestId);
                w.Write((byte)PlayerInventoryResultStatus.Unavailable);
                w.Write(0);
                w.Write(0);
                w.Write(6);
            });
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", unavailableAck, new MultiplayerPacketContext(12, false));
            Equal(1, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("ClientBob"), "not-ready client requeues remainder");
            long future = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 20;
            MultiplayerInventoryRuntime.UpdateAt(future);
            Equal(0, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("ClientBob"), "timed retry drains not-ready queue");
            var timedRetry = transport.TargetedSends[^1];
            long timedRequestId = BitConverter.ToInt64(timedRetry.Payload, 0);
            True(timedRequestId != remainderRequestId, "not-ready timed retry gets a fresh request id");
            Equal(remainderToken, BitConverter.ToInt64(timedRetry.Payload, 20), "not-ready retry keeps delivery token for dedupe");

            byte[] rejectedAck = Multiplayer.Write(w =>
            {
                w.Write(timedRequestId);
                w.Write((byte)PlayerInventoryResultStatus.Rejected);
                w.Write(0);
                w.Write(0);
                w.Write(6);
            });
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", rejectedAck, new MultiplayerPacketContext(12, false));
            Equal(1, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("ClientBob"), "full-package rejection retains whole remainder");
            MultiplayerInventoryRuntime.UpdateAt(future);
            var rejectedRetry = transport.TargetedSends[^1];
            True(BitConverter.ToInt64(rejectedRetry.Payload, 0) != timedRequestId, "rejected retry gets a fresh request id");
            Equal(6, BitConverter.ToInt32(rejectedRetry.Payload, 12), "rejected retry preserves remaining quantity");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            MultiplayerInventoryRuntime.ResetForTests();
        }
    }

    private static void NebulaClientAllBroadcastAndZeroMatches()
    {
        var logger = new ManualLogSource();
        var session = new Session { IsServer = false };
        session.LocalPlayer.Id = 3;
        NebulaModAPI.MultiplayerSession = session;
        var adapter = new NebulaMultiplayerTransport(logger);
        Multiplayer.RegisterTransport(adapter);
        try
        {
            Multiplayer.NotifySessionChanged(adapter.Session);
            int received = 0;
            MultiplayerPacketContext? observed = null;
            Multiplayer.RegisterPacket("test.client-all", "test.owner", (_, context) =>
            {
                received++;
                observed = context;
            });

            True(adapter.SendPacket("test.client-all", new byte[] { 1, 2, 3 }, MultiplayerSendTarget.All, 0),
                "client All broadcast relays through host");
            Equal(1, session.Network.Broadcasts, "client All emits one host relay");
            var relay = (DSPCoreEnvelopePacket)session.Network.LastPacket!;
            Equal(DSPCoreEnvelopeKind.HostRelay, relay.Kind, "client All uses host relay envelope");

            var hostSession = new Session { IsServer = true };
            hostSession.LocalPlayer.Id = 1;
            hostSession.LocalPlayer.IsHost = true;
            NebulaModAPI.MultiplayerSession = hostSession;
            var roster = new NebulaPlayerRoster.Roster();
            roster.Connected[3] = new NebulaAPI.Player { Data = new PlayerData { PlayerId = 3, Username = "sender" } };
            roster.Connected[7] = new NebulaAPI.Player { Data = new PlayerData { PlayerId = 7, Username = "peer" } };
            NebulaPlayerRoster.Players = roster;
            Multiplayer.NotifySessionChanged(adapter.Session);

            True(Multiplayer.DispatchHostRelay(relay.Id, relay.Payload, new MultiplayerPacketContext(3, false)),
                "host handles client All relay");
            Equal(1, received, "host dispatches original packet once");
            Equal((ushort)3, observed!.SenderPlayerId, "host sees original sender id");
            False(observed.SenderIsHost, "host relay does not promote client to host");
            Equal(1, hostSession.Network.MatchingCalls, "host forwards to matching other clients");
            Equal((ushort)7, hostSession.Network.Recipient, "forward excludes original sender");
            var forwarded = (DSPCoreEnvelopePacket)hostSession.Network.LastMatchingPacket!;
            Equal(DSPCoreEnvelopeKind.Packet, forwarded.Kind, "forwarded broadcast uses packet envelope");

            var receiverSession = new Session { IsServer = false };
            receiverSession.LocalPlayer.Id = 7;
            NebulaModAPI.MultiplayerSession = receiverSession;
            NebulaPlayerRoster.Players = null;
            Multiplayer.NotifySessionChanged(adapter.Session);
            received = 0;
            observed = null;
            True(Multiplayer.DispatchPacket(forwarded.Id, forwarded.Payload, new MultiplayerPacketContext(1, true)),
                "forwarded packet dispatches on peer client");
            Equal(1, received, "peer client receives broadcast once");
            Equal((ushort)3, observed!.SenderPlayerId, "forwarded packet preserves original sender id");
            False(observed.SenderIsHost, "forwarded packet preserves original sender permission");

            NebulaModAPI.MultiplayerSession = hostSession;
            hostSession.LocalPlayer.Id = 1;
            hostSession.LocalPlayer.IsHost = true;
            var singleRoster = new NebulaPlayerRoster.Roster();
            singleRoster.Connected[7] = new NebulaAPI.Player { Data = new PlayerData { PlayerId = 7, Username = "peer" } };
            NebulaPlayerRoster.Players = singleRoster;
            Multiplayer.NotifySessionChanged(adapter.Session);
            False(adapter.SendPacketToPlayer("test.client-all", Array.Empty<byte>(), 0), "zero target id returns false");
            False(adapter.SendPacketToPlayer("test.client-all", Array.Empty<byte>(), 9), "absent target player returns false");
            True(adapter.SendPacketToPlayer("test.client-all", Array.Empty<byte>(), 7), "matching target player sends");
            False(adapter.SendPacketToOthers("test.client-all", Array.Empty<byte>(), 7), "excluding only connected player returns false");
            True(adapter.SendPacketToOthers("test.client-all", Array.Empty<byte>(), 3), "remaining matching player sends");
        }
        finally
        {
            Multiplayer.UnregisterTransport(adapter);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            NebulaModAPI.MultiplayerSession = null!;
            NebulaPlayerRoster.Players = null;
        }
    }

    private static void MegaStructureJoinOrderingAndRejections()
    {
        var game = Stars(2);
        MegaStructures.Register(new MegaStructureDescriptor("test:sync", "test", "Sync"));
        var transport = new StateChangeTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 0, Array.Empty<ushort>()));
            byte[] State(byte kind, int star, string key) => Multiplayer.Write(w =>
            {
                w.Write(kind);
                w.Write(star);
                w.Write(key);
            });

            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", State(0, 0, "test:pre"), new MultiplayerPacketContext(1, true));
            Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(0), "pre-snapshot live state waits for join snapshot");

            var savedData = GameMain.data;
            GameMain.data = null;
            byte[] join = Multiplayer.Write(w =>
            {
                w.Write(1);
                w.Write(0);
                w.Write("test:snapshot");
            });
            Multiplayer.Read(join, MegaStructureSync.Join);
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", State(0, 0, "test:post"), new MultiplayerPacketContext(1, true));
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 8, new ushort[] { 8 }));
            GameMain.data = savedData;
            MegaStructureSync.ApplyPending();
            Equal("test:post", MegaStructures.GetAssignedKey(0), "snapshot restores before queued live states in order");
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", State(0, 0, "test:late"), new MultiplayerPacketContext(1, true));
            Equal("test:late", MegaStructures.GetAssignedKey(0), "post-snapshot live state applies immediately");

            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 7 }));
            byte[] invalidAssign = State(0, 99, "test:sync");
            Multiplayer.DispatchHostRelay("DSPCore.MegaStructures.request", invalidAssign, new MultiplayerPacketContext(7, false));
            Equal(1, transport.TargetedSends.Count, "host sends targeted rejection for invalid assignment");
            var assignReject = transport.TargetedSends[^1];
            Equal((ushort)7, assignReject.PlayerId, "assignment rejection targets requester");
            Equal("DSPCore.MegaStructures.state", assignReject.Id, "assignment rejection uses state packet");
            byte rejectionKind = 0, requestKind = 0;
            string reason = string.Empty;
            Multiplayer.Read(assignReject.Payload, r =>
            {
                rejectionKind = r.ReadByte();
                requestKind = r.ReadByte();
                r.ReadInt32();
                r.ReadInt32();
                r.ReadInt32();
                reason = r.ReadString();
            });
            Equal((byte)2, rejectionKind, "assignment rejection tagged");
            Equal((byte)0, requestKind, "assignment rejection kind");
            True(reason.Length > 0, "assignment rejection carries reason");

            byte[] invalidReceiver = Multiplayer.Write(w =>
            {
                w.Write((byte)1);
                w.Write(0);
                w.Write(1);
                w.Write(6006);
            });
            Multiplayer.DispatchHostRelay("DSPCore.MegaStructures.request", invalidReceiver, new MultiplayerPacketContext(7, false));
            Equal(2, transport.TargetedSends.Count, "host sends targeted rejection for invalid receiver request");
            var receiverReject = transport.TargetedSends[^1];
            Equal((ushort)7, receiverReject.PlayerId, "receiver rejection targets requester");
            Multiplayer.Read(receiverReject.Payload, r =>
            {
                Equal((byte)2, r.ReadByte(), "receiver rejection tagged");
                Equal((byte)1, r.ReadByte(), "receiver rejection kind");
            });

            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 7, new ushort[] { 7 }));
            byte[] emptyJoin = Multiplayer.Write(w => w.Write(0));
            Multiplayer.Read(emptyJoin, MegaStructureSync.Join);
            MegaStructureSync.ApplyPending();
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", receiverReject.Payload, new MultiplayerPacketContext(1, true));
            int editor = 0, receiver = 0, other = 0;
            False(MegaStructureSync.ReadRejection(ref editor, 0, 0, 0, out _), "receiver rejection does not leak to editor");
            False(MegaStructureSync.ReadRejection(ref other, 1, 0, 2, out _), "other generator unaffected");
            True(MegaStructureSync.ReadRejection(ref receiver, 1, 0, 1, out var message) && !string.IsNullOrWhiteSpace(message), "client records targeted rejection notice");
            False(MegaStructureSync.ReadRejection(ref receiver, 1, 0, 1, out _), "notice consumed only once");
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", receiverReject.Payload, new MultiplayerPacketContext(1, true));
            True(MegaStructureSync.ReadRejection(ref receiver, 1, 0, 1, out _), "identical later rejection still displayed");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            MegaStructureSync.Teardown();
            GameMain.data = null;
        }
    }
}
