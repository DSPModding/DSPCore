using System;
using System.Collections.Generic;
using System.IO;
using DSPCore.NebulaAdapter;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void MultiplayerAuthoringTests()
    {
        var a = DspCore.Bind("author.a", ModKind.Standard);
        var b = DspCore.Bind("author.b", ModKind.Standard);
        var events = new List<string>();
        var snapshot = new ProtoIdSnapshot([]);
        b.RegisterModSync("1", o => o.ExportJoinState = w => w.Write(2));
        a.RegisterModSync("1", o => o.ExportJoinState = w => w.Write(1));
        var frame = Multiplayer.Write(w => NebulaProtoIdHandshake.Export(w, snapshot));
        int modeA = 17, modeB = 28;
        bool rejectJoin = true;
        a.RegisterModSync("2", o =>
        {
            o.CheckVersion = (host, local) => { events.Add(host + "/" + local); return true; };
            o.ImportJoinState = r => { modeA = r.ReadInt32(); events.Add("a" + modeA); };
            o.OnJoinAborted = () => { modeA = 17; events.Add("undo-a"); };
        });
        b.RegisterModSync("1", o =>
        {
            o.CheckVersion = (host, local) => { events.Add("check-b"); return host == local; };
            o.ImportJoinState = r => { modeB = r.ReadInt32(); events.Add("b" + modeB); if (rejectJoin) throw new InvalidOperationException(); };
            o.OnJoinAborted = () => { modeB = 28; events.Add("undo-b"); };
        });
        Reject<ArgumentException>(() => b.RegisterModSync("1", o =>
        {
            o.ImportJoinState = _ => events.Add("unexpected");
            o.ImportWhenWorldReady = _ => events.Add("unexpected");
        }));
        Reject<InvalidDataException>(() => Multiplayer.Read(frame, r => NebulaProtoIdHandshake.Import(r, snapshot)));
        SequenceEqual(new[] { "1/2", "check-b", "a1", "b2", "undo-b", "undo-a" }, events, "preflight, import, reverse rollback");

        Equal((17, 28), (modeA, modeB), "failed join restores both pre-existing factory modes");
        events.Clear();
        rejectJoin = false;
        Multiplayer.Read(frame, r => NebulaProtoIdHandshake.Import(r, snapshot));
        Equal((1, 2), (modeA, modeB), "retry commits the host modes");
        SequenceEqual(new[] { "1/2", "check-b", "a1", "b2" }, events, "retry has no stale rollback");

        var transport = new OrderingTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, [1, 2]));
            int applied = 0;
            var sender = a.RegisterPacket("factory-mode.v1", bytes => Multiplayer.Read(bytes, r => applied += r.ReadInt32()));
            int appliedB = 0;
            var senderB = b.RegisterPacket("factory-mode.v1", (bytes, _) => appliedB += bytes[0]);
            True(sender.SendToPlayer(2, w => w.Write(42)), "registered packet sends without repeating its ID");
            Equal("author.a:factory-mode.v1", transport.TargetedSends[0].Id, "wire ID includes owner");
            Equal((ushort)2, transport.TargetedSends[0].PlayerId, "preserve target");
            var sent = transport.TargetedSends[0];
            Equal(0, applied, "remote send has no local echo");
            True(Multiplayer.DispatchPacket(sent.Id, sent.Payload, new MultiplayerPacketContext(1, true)), "wire ID resolves after collision");
            Equal(42, applied, "original owner handles the writer payload exactly once");
            True(senderB.Send([7]), "B broadcasts on its own channel");
            var broadcast = transport.PacketSends[0];
            Equal("author.b:factory-mode.v1", broadcast.Id, "distinct owner on broadcast");
            True(Multiplayer.DispatchPacket(broadcast.Id, broadcast.Payload), "B packet dispatch");
            Equal((42, 7), (applied, appliedB), "each mod receives only its own packet");
            var relay = b.RegisterHostRelay("factory-action", (_, _) => { });
            True(relay.Send([2]), "relay accepted");
            Equal("author.b:factory-action", transport.HostRelays[0].Id, "relay keeps owner");
            var planet = a.RegisterPlanetData("levels", _ => [], (_, _) => { });
            True(planet.Request(42), "manual planet request accepted");
            Equal(("author.a:levels", 42), transport.PlanetRequests[0], "request keeps owner and planet");
            var change = a.RegisterStateChange("factory-state.v1", reader => { applied += reader.ReadByte(); return true; });
            var changeB = b.RegisterStateChange("factory-state.v1", reader => { appliedB += reader.ReadByte(); });
            True(changeB.Send([3]), "host broadcasts state with B's sender");
            Equal("author.b:factory-state.v1", transport.PacketSends[^1].Id, "state broadcast ID");
            var client = new MultiplayerPacketContext(2, false);
            False(Multiplayer.DispatchHostRelay("factory-state.v1", [1], client), "ambiguous legacy state cannot mutate either owner");
            True(Multiplayer.DispatchHostRelay("author.a:factory-state.v1", [4], client), "qualified state relay");
            Equal((46, 7), (applied, appliedB), "only the selected host handler applies the change");
            Equal("author.a:factory-state.v1", transport.OthersSends[0].Id, "forwarding preserves the owner");
            transport.IsHandlingRemoteRequest = true;
            False(change.Send(_ => throw new InvalidOperationException()), "guard runs before writer");
            transport.IsHandlingRemoteRequest = false;

            var channel = a.RegisterAutoSync("mode", _ => { }, _ => { });
            True(channel.UsesJoinState, "automatic snapshots join by default");
            var value = b.RegisterSyncedValue("mode", 0);
            var seen = new List<int>();
            Action<int> listener = next => { if (next == 1) value.Value = 2; };
            listener += seen.Add;
            var subscription = value.OnChanged(listener);
            using var independent = value.OnChanged(next => events.Add("mode" + next));
            events.Clear();
            value.Value = 1;
            subscription.Dispose();
            subscription.Dispose();
            value.Value = 3;
            value.Value = 3;
            SequenceEqual(new[] { "mode2", "mode3" }, events, "independent listener sees committed transitions once");
            SequenceEqual(new[] { 2 }, seen, "reentry suppresses stale callbacks and disposal removes the entire subscription");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            MultiplayerPragmaticRuntime.ResetForTests();
        }
    }
}
