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
        Multiplayer.RegisterModSync("a", "1", importJoinState: _ => calls++);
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
        Equal(0, calls, "no partial settings on failed preflight");
        string cancelled = "";
        DspCore.Bind("a", ModKind.Standard).RegisterModSync("1", o => { o.ImportJoinState = _ => calls++; o.OnJoinAborted = () => cancelled += "a"; });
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
    }

    private static void PlanetSync()
    {
        var adapter = new NebulaMultiplayerTransport(new BepInEx.Logging.ManualLogSource());
        var session = NebulaModAPI.MultiplayerSession = new Session();
        Multiplayer.RegisterTransport(adapter);
        var events = new List<string>();
        void Request(int id) => events.Add("request" + id);
        void Finished(int id) => events.Add("done" + id);
        var requestSubscription = Multiplayer.OnPlanetLoadRequest(Request);
        var finishedSubscription = Multiplayer.OnPlanetLoadFinished(Finished);
        try
        {
            Multiplayer.RegisterPlanetData("a", "mod", _ => [], (id, bytes) => events.Add($"{id}/{bytes[0]}"), true);
            Multiplayer.RegisterPlanetData("b", "mod", _ => [], (id, bytes) => events.Add($"b{id}/{bytes[0]}"), true);
            Multiplayer.RegisterPlanetData("legacy", "mod", _ => [], (_, _) => events.Add("legacy"));
            Multiplayer.NotifyPlanetLoadRequest(11);
            Multiplayer.NotifyPlanetLoadRequest(12);
            Equal(4, session.Network.Broadcasts, "only auto registrations requested");
            Multiplayer.ImportPlanetData("a", 11, [1]);
            Multiplayer.ImportPlanetData("a", 12, [2]);
            Multiplayer.ImportPlanetData("a", 11, [3]);
            Multiplayer.ImportPlanetData("b", 11, [4]);
            Multiplayer.ImportPlanetData("legacy", 11, []);
            Multiplayer.NotifyPlanetLoadFinished(11);
            Multiplayer.NotifyPlanetLoadFinished(11);
            Multiplayer.ImportPlanetData("a", 11, [5]);
            SequenceEqual(new[] { "request11", "request12", "legacy", "11/3", "b11/4", "done11", "done11", "11/5" }, events, "latest retry applied once before finished");
            requestSubscription.Dispose();
            finishedSubscription.Dispose();
            GameMain.data = new GameData { galaxy = new GalaxyData() };
            GameMain.localPlanet = new PlanetData { id = 12, factory = new PlanetFactory() };
            int count = events.Count;
            Multiplayer.ImportPlanetData("a", 12, [6]);
            Equal(count, events.Count, "factory allocation does not finish deserialization");
            Multiplayer.NotifyPlanetLoadFinished(12);
            Equal("12/6", events[^1], "only the latest packet applies at factory readiness");
            Multiplayer.NotifyPlanetLoadFinished(12);
            Equal(++count, events.Count, "duplicate finish cannot replay the packet");
            Multiplayer.NotifyPlanetLoadRequest(13);
            Multiplayer.ImportPlanetData("a", 13, [7]);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            Multiplayer.NotifyPlanetLoadFinished(13);
            Multiplayer.NotifySessionChanged(adapter.Session);
            Multiplayer.NotifyPlanetLoadRequest(14);
            Multiplayer.ImportPlanetData("a", 14, [8]);
            SaveRuntimePatches.GameDataDestroy(GameMain.data);
            Multiplayer.NotifyPlanetLoadFinished(14);
            Equal(count, events.Count, "teardown removes pending responses");
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, []));
            Multiplayer.NotifyPlanetLoadRequest(15);
            Equal(8, session.Network.Broadcasts, "host never auto requests");
        }
        finally
        {
            requestSubscription.Dispose();
            finishedSubscription.Dispose();
            Multiplayer.UnregisterTransport(adapter);
            NebulaModAPI.MultiplayerSession = null!;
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
            True(Multiplayer.SendPacket("a", w => w.Write("中")), "packet writer");
            var roster = NebulaPlayerRoster.Players = new NebulaPlayerRoster.Roster();
            roster.Connected[3] = new NebulaAPI.Player { Id = 3 };
            roster.Connected[7] = new NebulaAPI.Player { Id = 7 };
            True(Multiplayer.SendPacketToPlayer(3, "b", w => w.Write(1)), "player writer");
            True(Multiplayer.SendPacketToOthers(7, "c", w => w.Write(2)), "others writer");
        }
        finally { Multiplayer.UnregisterTransport(adapter); NebulaModAPI.MultiplayerSession = null!; NebulaPlayerRoster.Players = null; }
    }
}
