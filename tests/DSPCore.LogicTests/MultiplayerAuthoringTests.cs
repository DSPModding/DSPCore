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
        a.RegisterModSync("2", o =>
        {
            o.CheckVersion = (host, local) => { events.Add(host + "/" + local); return true; };
            o.ImportJoinState = r => events.Add("a" + r.ReadInt32());
            o.OnJoinAborted = () => events.Add("undo-a");
        });
        b.RegisterModSync("1", o =>
        {
            o.CheckVersion = (host, local) => { events.Add("check-b"); return host == local; };
            o.ImportJoinState = r => { events.Add("b" + r.ReadInt32()); throw new InvalidOperationException(); };
            o.OnJoinAborted = () => events.Add("undo-b");
        });
        Reject<ArgumentException>(() => b.RegisterModSync("1", o =>
        {
            o.ImportJoinState = _ => events.Add("unexpected");
            o.ImportWhenWorldReady = _ => events.Add("unexpected");
        }));
        Reject<InvalidDataException>(() => Multiplayer.Read(frame, r => NebulaProtoIdHandshake.Import(r, snapshot)));
        SequenceEqual(new[] { "1/2", "check-b", "a1", "b2", "undo-b", "undo-a" }, events, "preflight, import, reverse rollback");

        var transport = new OrderingTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, [1, 2]));
            var sender = a.RegisterPacket("factory-mode.v1", _ => { });
            Reject<InvalidOperationException>(() => b.RegisterPacket("factory-mode.v1", _ => { }));
            True(sender.SendToPlayer(2, w => w.Write(42)), "registered packet sends without repeating its ID");
            Equal("factory-mode.v1", transport.TargetedSends[0].Id, "preserve protocol ID");
            Equal((ushort)2, transport.TargetedSends[0].PlayerId, "preserve target");
            Equal(42, BitConverter.ToInt32(transport.TargetedSends[0].Payload, 0), "writer payload");
            var change = a.RegisterStateChange("factory-state.v1", _ => true);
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
            value.Value = 1;
            subscription.Dispose();
            subscription.Dispose();
            value.Value = 3;
            SequenceEqual(new[] { 2 }, seen, "reentry suppresses stale callbacks and disposal removes the entire subscription");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            MultiplayerPragmaticRuntime.ResetForTests();
        }
    }
}
