using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DSPCore.NebulaAdapter;
using NebulaAPI;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ModSyncHandshake()
    {
        var snapshot = new ProtoIdSnapshot([]);
        string Version() => NebulaProtoIdHandshake.Version("1.0.0", snapshot);
        var empty = Version();
        Equal("1.0.0+ids1." + snapshot.Digest.Substring(0, 16), empty, "legacy version");
        var protoFrame = Multiplayer.Write(w => NebulaProtoIdHandshake.Export(w, snapshot));
        var events = new List<string>();
        var longVersion = new string('中', 256);
        Multiplayer.RegisterModSync("z", longVersion, w => w.Write("settings"));
        Multiplayer.RegisterModSync("A", "1", w => w.Write(123));
        Equal("A", Multiplayer.GetAdapterSnapshot().ModSyncs[0].ModGuid, "sorted adapter declarations");
        string host = Version();
        False(host == empty, "sync digest added");
        True(host.Length < 64 && Encoding.UTF8.GetByteCount($"org.dspmodding.dspcore.nebula-adapter;{host};{host}") <= 123, "combined close reason cap");
        var frame = Multiplayer.Write(w => { NebulaProtoIdHandshake.Export(w, snapshot); w.Write(456); });
        DspCore.ResetForTests();
        Multiplayer.RegisterModSync("A", "1", importJoinState: r =>
        {
            True(Multiplayer.IsClient && !Multiplayer.IsHost && Multiplayer.Session.IsActive, "client role during early handshake");
            Equal(123, r.ReadInt32(), "isolated int");
            Reject<EndOfStreamException>(() => r.ReadByte());
            events.Add("A");
        });
        Multiplayer.RegisterModSync("z", longVersion);
        Equal(host, Version(), "ordinal digest independent of registration order");
        Multiplayer.RegisterModSync("z", "2", importJoinState: r => events.Add(r.ReadString()),
            checkVersion: (remote, local) => remote == longVersion && local == "2");
        False(host == Version(), "version in digest");
        True(NebulaProtoIdHandshake.Matches(host, Version(), Version()), "custom policy defers to framed validation");
        False(NebulaProtoIdHandshake.Matches(empty, Version(), Version()), "legacy peers do not have frames");
        False(NebulaProtoIdHandshake.Matches(host.Replace("ids1", "ids2"), Version(), Version()), "custom policy cannot change identity protocol");
        Multiplayer.Read(frame, r => { NebulaProtoIdHandshake.Import(r, snapshot); Equal(456, r.ReadInt32(), "next mod preserved"); });
        SequenceEqual(new[] { "A", "settings" }, events, "all callbacks in ordinal order");
        False(Multiplayer.Session.IsActive, "handshake does not publish a started session");

        // A peer using a different enumeration order still supplies complete, individually framed settings.
        var reversed = Multiplayer.Write(w =>
        {
            var settings = Multiplayer.Write(block =>
            {
                block.Write(2);
                block.Write("z"); block.Write(longVersion);
                var text = Multiplayer.Write(payload => payload.Write("settings"));
                block.Write(text.Length); block.Write(text);
                block.Write("A"); block.Write("1"); block.Write(sizeof(int)); block.Write(123);
            });
            w.Write(protoFrame); w.Write(settings.Length); w.Write(settings);
        });
        Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
        events.Clear();
        Multiplayer.Read(reversed, r => NebulaProtoIdHandshake.Import(r, snapshot));
        SequenceEqual(new[] { "A", "settings" }, events, "import order follows ordinal GUIDs even when wire records arrive reversed");
    }

    private static void ModSyncErrors()
    {
        var snapshot = new ProtoIdSnapshot([]);
        Multiplayer.RegisterModSync("a", "1");
        Multiplayer.RegisterModSync("z", "1");
        var data = Multiplayer.Write(w => NebulaProtoIdHandshake.Export(w, snapshot));
        void Import(byte[] bytes) => Multiplayer.Read(bytes, r => NebulaProtoIdHandshake.Import(r, snapshot));
        DspCore.ResetForTests();
        int calls = 0;
        int preflightRollbacks = 0;
        var owner = DspCore.Bind("a", ModKind.Standard);
        owner.RegisterModSync("1", options =>
        {
            options.ImportJoinState = _ => calls++;
            options.OnJoinAborted = () => preflightRollbacks++;
        });
        Reject<InvalidDataException>(() => Import(data));
        Multiplayer.RegisterModSync("z", "2");
        try { Import(data); throw new Exception("missing version rejection"); }
        catch (InvalidDataException ex)
        {
            Contains(ex.Message, "版本", "Chinese error");
            Contains(ex.Message, "mismatch for z", "mod identified");
            Contains(ex.Message, "host 1", "host version");
            Contains(ex.Message, "local 2", "local version");
        }
        Multiplayer.RegisterModSync("z", "1", checkVersion: (_, _) => false);
        Reject<InvalidDataException>(() => Import(data));
        Multiplayer.RegisterModSync("z", "1");
        Reject<EndOfStreamException>(() => Import(data[..^1]));
        var corrupt = (byte[])data.Clone();
        BitConverter.GetBytes(int.MaxValue).CopyTo(corrupt, corrupt.Length - 4);
        Reject<InvalidDataException>(() => Import(corrupt));
        Equal((0, 0), (calls, preflightRollbacks), "failed preflight never enters either import or rollback");
        False(Multiplayer.IsClient || Multiplayer.Session.IsActive, "preflight releases the temporary role");
        string cancelled = "";
        owner.RegisterModSync("1", o => { o.ImportJoinState = _ => calls++; o.OnJoinAborted = () => cancelled += "a"; });
        DspCore.Bind("z", ModKind.Standard).RegisterModSync("1", o => { o.ImportJoinState = r => r.ReadByte(); o.OnJoinAborted = () => cancelled += "z"; });
        Reject<InvalidDataException>(() => Import(data));
        Equal("za", cancelled, "started imports cancelled in reverse order including failing importer");
        Equal(1, DspCore.Errors.Reports.Count, "callback error reported");
        False(MultiplayerRuntime.ShouldSkipIntoOtherSaveOnClient("a"), "failed join leaves no skip marker");
        False(Multiplayer.IsClient, "failed import releases client role");
        int deferred = 0;
        Multiplayer.RegisterModSyncWhenWorldReady("a", "1", importWhenWorldReady: _ => deferred++);
        Reject<InvalidDataException>(() => Import(data));
        Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));
        MultiplayerRuntime.FlushPendingJoinStates();
        Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
        Equal(0, deferred, "rejected join leaves no deferred settings");
        Multiplayer.RegisterModSync("z", "1");
        Import(data);
        Equal(0, deferred, "successful retry still waits for world readiness");
        Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, [1, 2]));
        MultiplayerRuntime.FlushPendingJoinStates();
        MultiplayerRuntime.FlushPendingJoinStates();
        Equal(1, deferred, "only the successful attempt imports and only once");
        Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
    }

    private static void PlanetSync()
    {
        var adapter = new NebulaMultiplayerTransport(new BepInEx.Logging.ManualLogSource());
        var previousData = GameMain.data;
        var previousPlanet = GameMain.localPlanet;
        var previousSession = NebulaModAPI.MultiplayerSession;
        var previousReady = NebulaPlayerRoster.ClientWorldReady;
        var session = NebulaModAPI.MultiplayerSession = new Session { LocalPlayer = new NebulaAPI.Player { Id = 7 } };
        GameMain.data = new GameData { galaxy = new GalaxyData { stars = [new StarData { id = 1 }] } };
        void Load(int id)
        {
            GameMain.localPlanet = new PlanetData { id = id };
            Multiplayer.NotifyPlanetLoadRequest(id);
        }
        Multiplayer.RegisterTransport(adapter);
        var events = new List<string>();
        void Request(int id) => events.Add("request" + id);
        void Finished(int id) => events.Add("done" + id);
        var requestSubscription = Multiplayer.OnPlanetLoadRequest(Request);
        var finishedSubscription = Multiplayer.OnPlanetLoadFinished(Finished);
        try
        {
            var a = DspCore.Bind("planet.a", ModKind.Standard);
            var b = DspCore.Bind("planet.b", ModKind.Standard);
            a.RegisterPlanetData("a", _ => [], (id, bytes) => events.Add($"{id}/{bytes[0]}"), true);
            b.RegisterPlanetData("b", _ => [], (id, bytes) => events.Add($"b{id}/{bytes[0]}"), true);
            a.RegisterPlanetData("legacy", _ => [], (_, _) => events.Add("legacy"));
            False(adapter.RequestPlanetData("a", 11), "invalid planet cannot be requested");
            NebulaPlayerRoster.ClientWorldReady = false;
            Load(101);
            MultiplayerRuntime.Update();
            Equal(0, session.Network.Broadcasts, "birth factory requests wait until Nebula sends SyncComplete");
            NebulaPlayerRoster.ClientWorldReady = true;
            MultiplayerRuntime.Update();
            MultiplayerRuntime.Update();
            Equal(2, session.Network.Broadcasts, "each initial auto request reaches the host once");
            Load(102);
            Equal(4, session.Network.Broadcasts, "only auto registrations requested");
            Multiplayer.ImportPlanetData("a", 101, [1]);
            Multiplayer.ImportPlanetData("a", 102, [2]);
            Multiplayer.ImportPlanetData("planet.a:a", 101, [3]);
            Multiplayer.ImportPlanetData("b", 101, [4]);
            Multiplayer.ImportPlanetData("legacy", 101, []);
            SequenceEqual(new[] { "request101", "request102", "legacy" }, events, "manual route applies immediately while both automatic imports wait");
            Multiplayer.NotifyPlanetLoadFinished(101);
            Multiplayer.NotifyPlanetLoadFinished(101);
            Multiplayer.ImportPlanetData("a", 101, [5]);
            SequenceEqual(new[] { "request101", "request102", "legacy", "101/3", "b101/4", "done101", "done101", "101/5" }, events, "latest retry applied once before finished");
            requestSubscription.Dispose();
            finishedSubscription.Dispose();
            GameMain.localPlanet!.factory = new PlanetFactory();
            int count = events.Count;
            Multiplayer.ImportPlanetData("b", 102, [9]);
            Multiplayer.ImportPlanetData("a", 102, [6]);
            Equal(count, events.Count, "factory allocation does not finish deserialization");
            Multiplayer.NotifyPlanetLoadFinished(102);
            True(events.Count == count + 2 && events.Contains("102/6") && events.Contains("b102/9"), "second planet drains both mods with their latest independent values");
            Multiplayer.NotifyPlanetLoadFinished(102);
            count += 2;
            Equal(count, events.Count, "duplicate finish cannot replay the packet");
            NebulaPlayerRoster.ClientWorldReady = false;
            Load(103);
            Multiplayer.ImportPlanetData("a", 103, [7]);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            Multiplayer.NotifyPlanetLoadFinished(103);
            Multiplayer.NotifySessionChanged(adapter.Session);
            NebulaPlayerRoster.ClientWorldReady = true;
            MultiplayerRuntime.Update();
            Equal(4, session.Network.Broadcasts, "a previous join's deferred requests never reach the next host");
            Load(104);
            Multiplayer.ImportPlanetData("a", 104, [8]);
            SaveRuntimePatches.GameDataDestroy(GameMain.data);
            Multiplayer.NotifyPlanetLoadFinished(104);
            Equal(count, events.Count, "teardown removes pending responses");
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, []));
            Load(105);
            Equal(6, session.Network.Broadcasts, "host never auto requests");
            Multiplayer.NotifySessionChanged(adapter.Session);
            Multiplayer.ImportPlanetData("a", 103, [10]);
            Multiplayer.ImportPlanetData("b", 104, [11]);
            Equal(("103/10", "b104/11"), (events[^2], events[^1]), "old loading flags cannot block new world imports");
        }
        finally
        {
            requestSubscription.Dispose();
            finishedSubscription.Dispose();
            Multiplayer.UnregisterTransport(adapter);
            NebulaModAPI.MultiplayerSession = previousSession;
            NebulaPlayerRoster.ClientWorldReady = previousReady;
            GameMain.data = previousData;
            GameMain.localPlanet = previousPlanet;
        }
    }

    private static void BinaryPackets()
    {
        var adapter = new NebulaMultiplayerTransport(new BepInEx.Logging.ManualLogSource());
        NebulaModAPI.MultiplayerSession = new Session { IsServer = true, LocalPlayer = new NebulaAPI.Player { Id = 12, IsHost = true } };
        Multiplayer.RegisterTransport(adapter);
        try
        {
            int value = 0;
            MultiplayerPacketContext? sender = null;
            Multiplayer.RegisterHostRelay("r", "mod", (bytes, context) =>
            {
                sender = context;
                Multiplayer.Read(bytes, r => value = r.ReadInt32());
            });
            True(Multiplayer.SendHostRelay("r", w => w.Write(123)), "local relay");
            Equal(123, value, "binary payload");
            Equal(new MultiplayerPacketContext(12, true, true), sender, "sender context");
            var network = NebulaModAPI.MultiplayerSession.Network;
            Equal(0, network.Broadcasts, "local relay stays local");
            True(Multiplayer.SendPacket("a", w => w.Write("中")), "packet writer");
            var broadcast = (DSPCoreEnvelopePacket)network.LastPacket!;
            Equal((DSPCoreEnvelopeKind.Packet, "a"), (broadcast.Kind, broadcast.Id), "ordinary packet channel");
            Multiplayer.Read(broadcast.Payload, reader => Equal("中", reader.ReadString(), "UTF-8 packet round trip"));
            var roster = NebulaPlayerRoster.Players = new NebulaPlayerRoster.Roster();
            roster.Connected[3] = new NebulaAPI.Player { Id = 3 };
            roster.Connected[7] = new NebulaAPI.Player { Id = 7 };
            True(Multiplayer.SendPacketToPlayer(3, "b", w => w.Write(1)), "player writer");
            var direct = (DSPCoreEnvelopePacket)network.LastMatchingPacket!;
            Equal(("b", 1, (ushort)3), (direct.Id, BitConverter.ToInt32(direct.Payload, 0), network.Recipient), "direct writer reaches player 3");
            True(Multiplayer.SendPacketToOthers(3, "c", w => w.Write(2)), "others writer");
            var others = (DSPCoreEnvelopePacket)network.LastMatchingPacket!;
            Equal(("c", 2, (ushort)7), (others.Id, BitConverter.ToInt32(others.Payload, 0), network.Recipient), "excluded player does not receive the second payload");
        }
        finally { Multiplayer.UnregisterTransport(adapter); NebulaModAPI.MultiplayerSession = null!; NebulaPlayerRoster.Players = null; }
    }
}
