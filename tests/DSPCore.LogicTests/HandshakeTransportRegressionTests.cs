using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DSPCore.NebulaAdapter;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void HandshakeTransportRegressionTests()
    {
        var transport = new HandshakeProbeTransport();
        try
        {
            MultiplayerRuntime.RefreshNebulaAvailability();
            Reject<ArgumentNullException>(() => Multiplayer.RegisterTransport(null!));
            False(Multiplayer.HasTransport || Multiplayer.IsNebulaAvailable, "rejected null transport leaves transport state empty");

            Multiplayer.UnregisterTransport(null!);
            False(Multiplayer.HasTransport, "null transport unregistration is a no-op");

            Multiplayer.RegisterTransport(transport);
            True(Multiplayer.HasTransport && Multiplayer.IsNebulaAvailable, "custom transport activates availability");
            Reject<ArgumentNullException>(() => Multiplayer.RegisterTransport(null!));
            True(ReferenceEquals(MultiplayerRuntime.Transport, transport), "null registration preserves the current transport");
            Multiplayer.UnregisterTransport(null!);
            True(ReferenceEquals(MultiplayerRuntime.Transport, transport), "null unregistration preserves the current transport");

            Multiplayer.UnregisterTransport(transport);
            True(!Multiplayer.HasTransport && !Multiplayer.IsNebulaAvailable, "unregistering a custom transport refreshes availability");

            Multiplayer.RegisterTransport(transport);
            DspCore.Errors.Clear();
            var applied = new List<int>();
            Multiplayer.RegisterStateChange("test.s34.throwing", "mod.s34", r =>
            {
                int value = r.ReadInt32();
                if (value == 2) throw new InvalidOperationException("buffered callback failed");
                applied.Add(value);
                return true;
            });
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            var other = DspCore.Bind("factory.other", ModKind.Standard);
            other.RegisterStateChange("factory.other.level", r => { applied.Add(10 * r.ReadInt32()); return true; });
            DispatchBufferedState("test.s34.throwing", 1);
            DispatchBufferedState("test.s34.throwing", 2);
            DispatchBufferedState("factory.other.level", 4);
            DispatchBufferedState("test.s34.throwing", 3);
            Equal(0, applied.Count, "neither mod imports before client activation");
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));
            SequenceEqual(new[] { 1, 40, 3 }, applied, "throwing buffered change is isolated from later entries");
            Equal(1, DspCore.Errors.Reports.Count, "buffered callback failure is reported once");

            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            var capped = new List<int>();
            Multiplayer.RegisterStateChange("test.s34.capacity", "mod.s34", r =>
            {
                capped.Add(r.ReadInt32());
                return true;
            });
            const int limit = 1024;
            for (int i = 0; i < limit + 3; i++) DispatchBufferedState("test.s34.capacity", i);
            var client = new MultiplayerSessionState(true, false, true, 2, [1, 2]);
            Multiplayer.NotifySessionChanged(client);
            Multiplayer.NotifySessionChanged(client with { PlayerIds = [1, 2, 4] });
            SequenceEqual(Enumerable.Range(0, limit), capped, "first 1024 deltas retained in order and consumed once");

            const int budget = 4 * 1024 * 1024;
            var lengths = new List<long>();
            other.RegisterStateChange("factory.other.blob", r => { lengths.Add(r.BaseStream.Length); return true; });
            void Buffer(int size) => Multiplayer.DispatchPacket("factory.other.blob", new byte[size], new MultiplayerPacketContext(1, true));
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            Buffer(budget + 1);
            Buffer(budget - 4);
            DispatchBufferedState("test.s34.capacity", 1027);
            Buffer(1);
            Multiplayer.NotifySessionChanged(client);
            SequenceEqual(new long[] { budget - 4 }, lengths, "shared byte budget rejects oversized and cumulative overflow without losing earlier data");
            Equal(1027, capped[^1], "other mod can use the last four bytes");
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            Buffer(budget);
            Multiplayer.NotifySessionChanged(client);
            SequenceEqual(new long[] { budget - 4, budget }, lengths, "drain returns the full byte budget");

            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            var switched = new List<int>();
            var nextSession = new MultiplayerSessionState(true, false, true, 9, new ushort[] { 1, 9 });
            Multiplayer.RegisterStateChange("test.s34.session", "mod.s34", r =>
            {
                int value = r.ReadInt32();
                switched.Add(value);
                if (value == 1) Multiplayer.NotifySessionChanged(nextSession);
                return true;
            });
            DispatchBufferedState("test.s34.session", 1);
            DispatchBufferedState("test.s34.session", 2);
            DispatchBufferedState("test.s34.session", 3);
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));
            SequenceEqual(new[] { 1 }, switched, "switching to another client session cuts off the old queue");

            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            var transportSwitch = new HandshakeProbeTransport();
            var sameSession = new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 });
            transportSwitch.Session = sameSession;
            var switchedTransport = new List<int>();
            Multiplayer.RegisterStateChange("test.s34.transport", "mod.s34", r =>
            {
                int value = r.ReadInt32();
                switchedTransport.Add(value);
                if (value == 1) Multiplayer.RegisterTransport(transportSwitch);
                return true;
            });
            DispatchBufferedState("test.s34.transport", 1);
            DispatchBufferedState("test.s34.transport", 2);
            Multiplayer.NotifySessionChanged(sameSession);
            DispatchBufferedState("test.s34.transport", 3);
            SequenceEqual(new[] { 1, 3 }, switchedTransport, "transport change discards the tail but accepts fresh traffic");
        }
        finally
        {
            var current = MultiplayerRuntime.Transport;
            if (current != null) Multiplayer.UnregisterTransport(current);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
        }

        LongVersionHandshakeMatching();
    }

    private static void DispatchBufferedState(string packetId, int value)
    {
        Multiplayer.DispatchPacket(packetId, Multiplayer.Write(w => w.Write(value)), new MultiplayerPacketContext(1, true));
    }

    private static void LongVersionHandshakeMatching()
    {
        var snapshot = new ProtoIdSnapshot([]);
        var differentSnapshot = new ProtoIdSnapshot([new(ProtoKind.Model, "factory", "tower", 1010, 2, "tower/path")]);
        const string longCore = "1.0.0-preview.2025.12.19+build.12345";
        Multiplayer.RegisterModSync("long.a", "1", checkVersion: (_, _) => true);
        Multiplayer.RegisterModSync("long.b", "2");
        string host = NebulaProtoIdHandshake.Version(longCore, snapshot);
        Contains(host, "+ids", "long version retains the ids marker");
        True(Encoding.UTF8.GetByteCount(host) <= 43, "long version compact token fits the close reason budget");
        True(NebulaProtoIdHandshake.Matches(host, host, host), "identical long versions match");

        Multiplayer.RegisterModSync("long.b", "3");
        string local = NebulaProtoIdHandshake.Version(longCore, snapshot);
        False(local == host, "mod version changes the long version digest");
        True(NebulaProtoIdHandshake.Matches(host, local, local), "version policy can defer a mod mismatch with a long core version");
        False(NebulaProtoIdHandshake.Matches(NebulaProtoIdHandshake.Version(longCore + ".1", snapshot), local, local),
            "long version policy does not defer a core mismatch");
        False(NebulaProtoIdHandshake.Matches(NebulaProtoIdHandshake.Version(longCore, differentSnapshot), local, local),
            "long version policy does not defer a snapshot mismatch");
        False(NebulaProtoIdHandshake.Matches(local.Replace("ids1", "ids2"), local, local),
            "long version policy does not defer a protocol mismatch");
    }

    private sealed class HandshakeProbeTransport : IMultiplayerSessionTransport
    {
        public MultiplayerSessionState Session { get; set; } = MultiplayerSessionState.Inactive;
        public bool IsHandlingRemoteRequest => false;
        public ushort RemoteRequestAuthor => 0;
        public bool SendPacket(string packetId, byte[] payload, MultiplayerSendTarget target, int targetId) => true;
        public bool SendHostRelay(string packetId, byte[] payload) => true;
        public bool RequestPlanetData(string requestId, int planetId) => true;
        public bool SendPacketToPlayer(string packetId, byte[] payload, ushort playerId) => true;
        public bool SendPacketToOthers(string packetId, byte[] payload, ushort excludedPlayerId) => true;
    }
}
