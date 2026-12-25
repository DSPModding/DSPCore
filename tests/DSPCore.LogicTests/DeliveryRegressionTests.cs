using System;
using System.Diagnostics;
using System.Collections.Generic;
using BepInEx.Logging;
using DSPCore.NebulaAdapter;
using NebulaAPI;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void InventoryLocalAccessAndReconnectIdentity()
    {
        MultiplayerInventoryRuntime.ResetForTests();
        MultiplayerInventoryRuntime.Initialize();
        var mod = DspCore.Bind("inventory.local", ModKind.Standard);
        var bag = new StorageComponent { size = 2, isPlayerInventory = true, grids = new StorageComponent.GRID[2] };
        StorageComponent.itemStackCount = new int[2000];
        StorageComponent.itemStackCount[1101] = 100;
        GameMain.data = new GameData { mainPlayer = new Player { package = bag } };
        var transport = new StateChangeTransport { DeliveryUser = "Alice" };
        Multiplayer.RegisterTransport(transport);
        try
        {
            var host = new MultiplayerSessionState(true, true, false, 1, [1, 12]);
            Multiplayer.NotifySessionChanged(host);
            var grants = new List<PlayerInventoryResultStatus>();
            mod.RequestGivePlayerItem(12, 1101, 5, o => { o.ReconnectDeliveryKey = "Bob"; o.OnResult = r => grants.Add(r.Status); });
            Multiplayer.DeliverPendingPlayerItems(12, "Bob");
            Equal(0, transport.TargetedSends.Count, "reused ID cannot claim Bob's refund");
            transport.DeliveryUser = "Bob";
            Multiplayer.NotifySessionChanged(host with { PlayerIds = [1, 12, 13] });
            Multiplayer.NotifyPlayerJoined(13);
            MultiplayerInventoryRuntime.UpdateAt(Stopwatch.GetTimestamp() + Stopwatch.Frequency * 60);
            Equal(0, transport.TargetedSends.Count, "duplicate usernames block automatic and timed delivery");
            Multiplayer.NotifySessionChanged(host with { PlayerIds = [1, 13] });
            Multiplayer.NotifyPlayerJoined(13);
            Equal((ushort)13, transport.TargetedSends[0].PlayerId, "unique returning username receives the grant at its new ID");
            transport.DeliveryUser = "Renamed";
            long future = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 60;
            MultiplayerInventoryRuntime.UpdateAt(future);
            MultiplayerInventoryRuntime.UpdateAt(future);
            Equal(1, transport.TargetedSends.Count, "timeout retry cannot follow a renamed player by stale ID");
            Equal(1, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("Bob"), "unconfirmed refund stays with Bob");

            mod.RequestGivePlayerItem(0, 1101, 10);
            var denied = new List<PlayerInventoryResultStatus>();
            Multiplayer.RequestTakePlayerItem(13, 1101, 2, r => denied.Add(r.Status));
            Multiplayer.RequestTakePlayerItems(13, [new(1101, 3), new(1101, 4)], (paid, receipts) =>
            {
                False(paid, "remote batch cannot be paid");
                foreach (var receipt in receipts) denied.Add(receipt.Status);
            });
            Equal(1, transport.TargetedSends.Count, "remote takes never send an inventory request");
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 13, [1, 13]));
            var request = Multiplayer.Write(w => { w.Write(23L); w.Write(1101); w.Write(2); });
            True(Multiplayer.DispatchPacket("dspcore.mp.inv.take.req", request, new(1, true)), "legacy host request reaches the client");
            Equal(1, transport.HostRelays.Count, "legacy host receives exactly one refusal");
            var ack = transport.HostRelays[0];
            Equal("dspcore.mp.inv.take.ack", ack.Id, "reply uses legacy receipt route");
            Equal((23L, (byte)PlayerInventoryResultStatus.Rejected, 0, 0, 2), (BitConverter.ToInt64(ack.Payload, 0), ack.Payload[8],
                BitConverter.ToInt32(ack.Payload, 9), BitConverter.ToInt32(ack.Payload, 13), BitConverter.ToInt32(ack.Payload, 17)), "zero credited with full balance");

            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            False(Multiplayer.TryGetPlayerInventory(13, out _), "old player ID cannot read the offline inventory");
            mod.RequestGivePlayerItem(13, 1101, 7, o => { o.ReconnectDeliveryKey = "Bob"; o.OnResult = r => grants.Add(r.Status); });
            Multiplayer.RequestTakePlayerItem(13, 1101, 2, r => denied.Add(r.Status));
            Multiplayer.RequestTakePlayerItems(13, [new(1101, 3)], (_, receipts) => denied.Add(receipts[0].Status));
            SequenceEqual(new[] { PlayerInventoryResultStatus.QueuedForReconnect, PlayerInventoryResultStatus.Unavailable }, grants, "each grant completes once");
            Equal(5, denied.Count, "one refusal per item on both sides of session exit");
            True(denied.TrueForAll(status => status == PlayerInventoryResultStatus.Unavailable), "all remote takes refused");
            Equal(10, bag.GetItemCount(1101), "remote operations leave the real local inventory intact");
            True(Multiplayer.TryGetPlayerInventory(0, out var local) && local.IsLocal && ReferenceEquals(bag, local.Inventory), "offline zero exposes the live bag");
            Equal(3, mod.TakeLocalItem(1101, 3).ActualCount, "local take returns immediately");
            int batches = 0;
            mod.TakeLocalItems([new(1101, 2), new(1101, 6)], (paid, receipts) =>
            {
                batches++;
                Equal((false, 2, 5, 1), (paid, receipts[0].ActualCount, receipts[1].ActualCount, receipts[1].RemainingCount), "ordered partial payment");
            });
            Equal((1, 0), (batches, local.GetItemCount(1101)), "batch completes once and live view follows local debits");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            MultiplayerInventoryRuntime.ResetForTests();
            GameMain.data = null;
        }
    }

    private static void DeliveryWorldBoundary(int scenario)
    {
        MultiplayerInventoryRuntime.ResetForTests();
        MultiplayerInventoryRuntime.Initialize();
        var transport = new StateChangeTransport { DeliveryUser = "Bob" };
        Multiplayer.RegisterTransport(transport);
        var save = new MultiplayerInventoryRuntime.PendingDeliverySaveHandler();
        try
        {
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 12 }));
            long future = Stopwatch.GetTimestamp() + Stopwatch.Frequency * 60;
            if (scenario == 1)
            {
                Multiplayer.RequestGivePlayerItem(99, 1101, 5, 2, null, "Bob");
                foreach (ushort invalid in new ushort[] { 0, 1 }) Multiplayer.DeliverPendingPlayerItems(invalid, "Bob");
                Multiplayer.DeliverPendingPlayerItems(12, "Alice");
                Equal(0, transport.TargetedSends.Count, "wrong player or key cannot claim Bob's grant");
                Multiplayer.Read(Multiplayer.Write(save.Export), save.Import);
                MultiplayerInventoryRuntime.UpdateAt(future);
                Equal(1, transport.TargetedSends.Count, "online player receives restored grant automatically");
                Multiplayer.DeliverPendingPlayerItems(12, "Bob");
                Equal(1, transport.TargetedSends.Count, "automatic and explicit reconnect delivery share one in-flight grant");
                var restored = transport.TargetedSends[0];
                Equal(((ushort)12, 1101, 5, 2), (restored.PlayerId, BitConverter.ToInt32(restored.Payload, 8),
                    BitConverter.ToInt32(restored.Payload, 12), BitConverter.ToInt32(restored.Payload, 16)), "reconnect resolves current player and preserves items and spray");
                return;
            }
            if (scenario is 2 or 5 or 6)
            {
                var completions = new List<int>();
                void Switch(PlayerInventoryResult result)
                {
                    completions.Add(result.RequestedCount);
                    if (completions.Count == 1) save.IntoOtherSave();
                }
                Multiplayer.RequestGivePlayerItem(12, 1101, 1, 0, Switch, "Bob");
                Multiplayer.RequestGivePlayerItem(12, 1101, 2, 0, Switch, "Bob");
                if (scenario == 5) Multiplayer.NotifyPlayerLeft(12);
                else if (scenario == 6) Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
                else MultiplayerInventoryRuntime.UpdateAt(future);
                MultiplayerInventoryRuntime.UpdateAt(future + Stopwatch.Frequency * 60);
                completions.Sort();
                SequenceEqual(new[] { 1, 2 }, completions, "each old request completes once even when the first completion changes worlds");
                False(save.HasData, "old batch cannot enqueue after world replacement");
                return;
            }
            Multiplayer.RequestGivePlayerItem(12, 1101, 5, 2, null, "Bob");
            var payload = transport.TargetedSends[0].Payload;
            if (scenario == 0)
            {
                True(save.HasData, "keyed request must survive save before ACK");
                var bytes = Multiplayer.Write(save.Export);
                Multiplayer.Read(bytes, save.Import);
                Multiplayer.DeliverPendingPlayerItems(12, "Bob");
                Equal(2, transport.TargetedSends.Count, "one restored grant");
                SequenceEqual(payload[8..], transport.TargetedSends[1].Payload[8..], "preserve token and contents");
                return;
            }
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 12, new ushort[] { 12 }));
            StorageComponent.itemStackCount = new int[2000];
            StorageComponent.itemStackCount[1101] = 1000;
            StorageComponent Bag() => new() { size = 4, isPlayerInventory = true, grids = new StorageComponent.GRID[4] };
            GameMain.data = new GameData { mainPlayer = new Player { package = Bag() } };
            void Receive(byte[] data) => Multiplayer.DispatchPacket("dspcore.mp.inv.give.req", data, new MultiplayerPacketContext(1, true));
            Receive(payload);
            if (scenario == 3)
            {
                for (int i = 1; i <= 256; i++)
                {
                    var next = (byte[])payload.Clone();
                    BitConverter.GetBytes(-1L * i).CopyTo(next, 20);
                    Receive(next);
                }
                Receive(payload);
                Equal(257 * 5, GameMain.mainPlayer!.package!.GetItemCount(1101), "unconfirmed receipt must not be evicted");
            }
            else
            {
                GameMain.mainPlayer!.package = Bag();
                Receive(payload);
                Equal(5, GameMain.mainPlayer!.package.GetItemCount(1101), "pre-delivery inventory cannot replay rolled-back receipt");
            }
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            MultiplayerInventoryRuntime.ResetForTests();
            GameMain.data = null;
        }
    }

    private static void DeliverySendFailures()
    {
        MultiplayerInventoryRuntime.ResetForTests();
        MultiplayerInventoryRuntime.Initialize();
        var transport = new StateChangeTransport { DeliveryUser = "Bob" };
        Multiplayer.RegisterTransport(transport);
        try
        {
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 12 }));
            var save = new MultiplayerInventoryRuntime.PendingDeliverySaveHandler();
            var results = new List<PlayerInventoryResultStatus>();
            transport.ThrowOnTarget = true;
            Multiplayer.RequestGivePlayerItem(12, 1101, 2, 0, r => results.Add(r.Status), "Bob");
            Equal(1, results.Count, "send failure completes request once");
            True(save.HasData, "send failure leaves keyed grant recoverable");
            transport.ThrowOnTarget = false;
            Multiplayer.DeliverPendingPlayerItems(12, "Bob");
            Equal(1, transport.TargetedSends.Count, "failed request releases in-flight marker");
            Multiplayer.RequestGivePlayerItem(12, 1101, 1, 0, r => results.Add(r.Status), "Bob");
            var ack = Multiplayer.Write(w =>
            {
                w.Write(BitConverter.ToInt64(transport.TargetedSends[1].Payload, 0));
                w.Write((byte)PlayerInventoryResultStatus.Succeeded);
                w.Write(1); w.Write(0); w.Write(0);
            });
            transport.ThrowOnTarget = true;
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", ack, new MultiplayerPacketContext(12, false));
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", ack, new MultiplayerPacketContext(12, false));
            Equal(2, results.Count, "confirmation failure and duplicate ACK still yield one completion");
            Equal(PlayerInventoryResultStatus.Succeeded, results[^1], "client credit survives failed confirmation send");
            Equal(1, BitConverter.ToInt32(Multiplayer.Write(save.Export), 4), "only the first grant remains");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            MultiplayerInventoryRuntime.ResetForTests();
        }
    }

    private static void DeliverySnapshotRoundTrip()
    {
        MultiplayerInventoryRuntime.ResetForTests();
        MultiplayerInventoryRuntime.Initialize();
        var session = new Session { IsServer = true };
        session.LocalPlayer.Id = 1;
        session.LocalPlayer.IsHost = true;
        NebulaModAPI.MultiplayerSession = session;
        var mecha = new NebulaAPI.DataStructures.MechaDataStub();
        var roster = new NebulaPlayerRoster.Roster();
        roster.Connected[7] = new NebulaAPI.Player { Data = new PlayerData { PlayerId = 7, Username = "Bob", Mecha = mecha,
            LocalPlanetId = 201, LocalStarId = 2, UPosition = new NebulaAPI.DataStructures.Double3(4, 5, 6) } };
        NebulaPlayerRoster.Players = roster;
        var adapter = new NebulaMultiplayerTransport(new ManualLogSource());
        Multiplayer.RegisterTransport(adapter);
        try
        {
            Multiplayer.NotifySessionChanged(adapter.Session);
            var players = Multiplayer.Session.Players;
            Equal(2, players.Count, "host appears alongside the connected remote roster");
            True(players[0].IsHost && players[0].IsLocal && players[0].Id == 1, "local host identity");
            var bob = players[1];
            True(bob.IsConnected && !bob.IsHost && !bob.IsLocal, "remote connection flags");
            Equal(((ushort)7, "Bob", 201, 2, new VectorLF3(4, 5, 6)), (bob.Id, bob.Username, bob.PlanetId, bob.StarId, bob.Position), "adapter identity and position");
            True(Multiplayer.TryGetPlayerInventory(bob.Id, out var remote) && !remote.IsLocal, "remote storage is marked as a replica");
            var save = new MultiplayerInventoryRuntime.PendingDeliverySaveHandler();
            int calls = 0;
            Multiplayer.RequestGivePlayerItem(7, 1101, 10, 4, _ => calls++, "Bob");
            var request = ((DSPCoreEnvelopePacket)session.Network.LastMatchingPacket!).Payload;
            long token = BitConverter.ToInt64(request, 20);
            byte[] before = Multiplayer.Write(save.Export);
            var bag = new StorageComponent();
            Equal(0, Multiplayer.Write(w => DeliveryReceipts.Write(w, bag)).Length, "ordinary mecha bytes unchanged");
            DeliveryReceipts.Apply(bag, token, 1101, 10, () => new(PlayerInventoryResultStatus.Partial, 7, 1101, 10, 4, 1, 6));
            var bytes = Multiplayer.Write(w => DeliveryReceipts.Write(w, bag));
            DeliveryReceipts.ResetForTests();
            var restored = new StorageComponent();
            Reject<System.IO.InvalidDataException>(() => Multiplayer.Read(bytes[..^1], r => DeliveryReceipts.Read(r, restored)));
            Multiplayer.Read(bytes, r => DeliveryReceipts.Read(r, restored));
            var replay = DeliveryReceipts.Apply(restored, token, 1101, 10, () => throw new Exception("duplicate delivery after restart"));
            Equal(4, replay.ActualCount, "partial receipt survives restart");
            var ack = Multiplayer.Write(w =>
            {
                w.Write(BitConverter.ToInt64(request, 0)); w.Write((byte)replay.Status);
                w.Write(replay.ActualCount); w.Write(replay.ActualInc); w.Write(replay.RemainingCount);
            });
            void Ack() => Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", ack, new MultiplayerPacketContext(7, false));
            Ack();
            SequenceEqual(before, Multiplayer.Write(save.Export), "ack without corresponding inventory must not consume grant");
            Equal(0, calls, "no speculative credit");
            mecha.Inventory = restored;
            var wrongCredit = (byte[])ack.Clone();
            BitConverter.GetBytes(2).CopyTo(wrongCredit, 13);
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", wrongCredit, new MultiplayerPacketContext(7, false));
            SequenceEqual(before, Multiplayer.Write(save.Export), "receipt for the right token and count cannot authorize different spray credit");
            Equal(0, calls, "unverified credit leaves callback pending");
            Ack(); Ack();
            Equal(1, calls, "exactly one verified completion");
            var confirmation = (DSPCoreEnvelopePacket)session.Network.LastMatchingPacket!;
            Equal(token, BitConverter.ToInt64(confirmation.Payload, 0), "client receives confirmation for the credited delivery");
            byte[] after = Multiplayer.Write(save.Export);
            Multiplayer.Read(after, save.Import);
            Multiplayer.DeliverPendingPlayerItems(7, "Bob");
            var remainder = ((DSPCoreEnvelopePacket)session.Network.LastMatchingPacket!).Payload;
            Equal(6, BitConverter.ToInt32(remainder, 12), "only missing items after reload");
            Equal(3, BitConverter.ToInt32(remainder, 16), "spray conserved after reload");
            True(BitConverter.ToInt64(remainder, 20) != token, "remainder has independent identity");
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 7, [1, 7]));
            GameMain.data = new GameData { mainPlayer = new Player { package = restored } };
            Multiplayer.DispatchPacket(confirmation.Id, confirmation.Payload, new MultiplayerPacketContext(3, false));
            SequenceEqual(bytes, Multiplayer.Write(w => DeliveryReceipts.Write(w, restored)), "peer cannot settle a receipt");
            Multiplayer.DispatchPacket(confirmation.Id, confirmation.Payload, new MultiplayerPacketContext(1, true));
            Equal(0, Multiplayer.Write(w => DeliveryReceipts.Write(w, restored)).Length, "settled receipts no longer exported");
        }
        finally
        {
            GameMain.data = null;
            Multiplayer.UnregisterTransport(adapter);
            MultiplayerInventoryRuntime.ResetForTests();
            NebulaModAPI.MultiplayerSession = null!;
            NebulaPlayerRoster.Players = null;
        }
    }

    private static void InventoryRetryIdempotency()
    {
        MultiplayerInventoryRuntime.ResetForTests();
        MultiplayerInventoryRuntime.Initialize();
        var transport = new StateChangeTransport { DeliveryUser = "ClientBob" };
        Multiplayer.RegisterTransport(transport);
        try
        {
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 12 }));
            foreach (float invalid in new[] { float.NaN, float.NegativeInfinity, float.PositiveInfinity, 1e15f })
            {
                Reject<ArgumentOutOfRangeException>(() => MultiplayerInventoryRuntime.RequestGivePlayerItem(12, 1101, 1, 0, null, "ClientBob", invalid));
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
            var cancelled = new List<PlayerInventoryResultStatus>();
            transport.DeliveryUser = "previous";
            Multiplayer.RequestGivePlayerItem(12, 1101, 1, 0, r => cancelled.Add(r.Status), "previous");
            var oldRequest = transport.TargetedSends[^1];
            var save = new MultiplayerInventoryRuntime.PendingDeliverySaveHandler();
            save.IntoOtherSave();
            var delayed = Multiplayer.Write(writer =>
            {
                writer.Write(BitConverter.ToInt64(oldRequest.Payload, 0));
                writer.Write((byte)PlayerInventoryResultStatus.Succeeded);
                writer.Write(1); writer.Write(0); writer.Write(0);
            });
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", delayed, new MultiplayerPacketContext(12, false));
            MultiplayerInventoryRuntime.UpdateAt(Stopwatch.GetTimestamp() + Stopwatch.Frequency * 60);
            Equal(0, MultiplayerInventoryRuntime.GetPendingOfflineDeliveryCount("previous"), "old request cannot requeue into new world");
            SequenceEqual(new[] { PlayerInventoryResultStatus.Disconnected }, cancelled, "neither late credit nor timeout completes the old request a second time");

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
        var transport = new StateChangeTransport { DeliveryUser = "ClientBob" };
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
            var save = new MultiplayerInventoryRuntime.PendingDeliverySaveHandler();
            var outstanding = Multiplayer.Write(save.Export);
            foreach (var unauthorized in new[] { new MultiplayerPacketContext(7, false), new MultiplayerPacketContext(12, true), new MultiplayerPacketContext(12, false, true) })
                Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", partialAck, unauthorized);
            SequenceEqual(outstanding, Multiplayer.Write(save.Export), "wrong sender, host flag and echo cannot settle the in-flight grant");
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", partialAck, new MultiplayerPacketContext(12, false));
            Equal(PlayerInventoryResultStatus.QueuedForReconnect, partial.Status, "queue owns partial remainder");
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
            SequenceEqual(remainder.Payload[8..], rejectedRetry.Payload[8..], "both no-credit attempts preserve item, count, points and token");
            var accepted = Multiplayer.Write(w =>
            {
                w.Write(BitConverter.ToInt64(rejectedRetry.Payload, 0));
                w.Write((byte)PlayerInventoryResultStatus.Succeeded);
                w.Write(6); w.Write(3); w.Write(0);
            });
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", accepted, new MultiplayerPacketContext(12, false));
            Multiplayer.DispatchHostRelay("dspcore.mp.inv.give.ack", partialAck, new MultiplayerPacketContext(12, false));
            int sent = transport.TargetedSends.Count;
            MultiplayerInventoryRuntime.UpdateAt(future + Stopwatch.Frequency * 60);
            False(save.HasData, "settled grant cannot be resurrected by a late partial ACK");
            Equal(sent, transport.TargetedSends.Count, "no additional grant follows final credit");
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
            var processor = new DSPCoreEnvelopePacketProcessor();
            var sender = DspCore.Bind("test.owner", ModKind.Standard).RegisterPacket("test.client-all", (bytes, context) =>
            {
                SequenceEqual(new byte[] { 1, 2, 3 }, bytes, "broadcast payload survives both hops");
                received++;
                observed = context;
            });

            True(sender.Send(new byte[] { 1, 2, 3 }),
                "client All broadcast relays through host");
            Equal(0, received, "client send cannot echo before host forwarding");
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

            processor.ProcessPacket(relay, new EnvelopeConnection { PlayerId = 3 });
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
            processor.ProcessPacket(forwarded, new EnvelopeConnection { PlayerId = 1 });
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
        MegaStructures.Register(new MegaStructureDescriptor(DspCore.Bind("test", ModKind.Standard), "test:sync", "Sync"));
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
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", State(0, 0, "test:forged"), new MultiplayerPacketContext(6, false));
            Equal("test:post", MegaStructures.GetAssignedKey(0), "untrusted peer cannot reassign a star");
            Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(1), "unrelated star remains vanilla");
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
