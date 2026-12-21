namespace DSPCore.LogicTests;

internal static partial class Program
{
    private sealed class S43SyncTransport : IMultiplayerSessionTransport
    {
        public MultiplayerSessionState Session => Multiplayer.Session;
        public bool IsHandlingRemoteRequest => false;
        public ushort RemoteRequestAuthor => 0;
        public bool SendPacket(string packetId, byte[] payload, MultiplayerSendTarget target, int targetId) => true;
        public bool SendHostRelay(string packetId, byte[] payload) => true;
        public bool RequestPlanetData(string requestId, int planetId) => true;
        public bool SendPacketToPlayer(string packetId, byte[] payload, ushort playerId) => true;
        public bool SendPacketToOthers(string packetId, byte[] payload, ushort excludedPlayerId) => true;
    }

    private static void MegaStructureSyncReentrantJoinReplay()
    {
        MegaStructureSync.Initialize();
        var mod = DspCore.Bind("s43", ModKind.Standard);
        var transport = new S43SyncTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            Stars(2);
            bool reenter = true;
            var notifications = new System.Collections.Generic.List<string>();
            mod.CreateMegaStructure("replay-old", "Old")
                .OnAssigned(sphere =>
                {
                    notifications.Add("old" + sphere.starData.index);
                    if (!reenter || sphere.starData.index != 0) return;
                    reenter = false;
                    var replacement = Multiplayer.Write(w =>
                    {
                        w.Write(2);
                        w.Write(0);
                        w.Write("s43:replay-new");
                        w.Write(1);
                        w.Write("s43:replay-new");
                    });
                    Multiplayer.Read(replacement, MegaStructureSync.Join);
                }).Register();
            mod.CreateMegaStructure("replay-new", "New").OnAssigned(s => notifications.Add("new" + s.starData.index)).Register();
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 8, new ushort[] { 8 }));
            var first = Multiplayer.Write(w =>
            {
                w.Write(2);
                w.Write(0);
                w.Write("s43:replay-old");
                w.Write(1);
                w.Write("s43:replay-old");
            });
            Multiplayer.Read(first, MegaStructureSync.Join);
            False(reenter, "nested join delivered while replaying");
            Equal("s43:replay-new", MegaStructures.GetAssignedKey(0), "new snapshot wins first star");
            Equal("s43:replay-new", MegaStructures.GetAssignedKey(1), "new snapshot wins second star");
            int version = MegaStructureRuntime.Version;
            MegaStructureSync.ApplyPending();
            Equal(version, MegaStructureRuntime.Version, "replacement snapshot is not replayed again");
            SequenceEqual(new[] { "old0", "new0", "new1" }, notifications, "superseded tail cannot invoke old handlers even transiently");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            MegaStructureSync.Teardown();
            GameMain.data = null;
        }
    }

    private static void MegaStructureSyncSceneSwitchReplay()
    {
        MegaStructureSync.Initialize();
        var mod = DspCore.Bind("s43", ModKind.Standard);
        var transport = new S43SyncTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            var oldGame = Stars(2);
            bool switched = false;
            var applied = new System.Collections.Generic.List<DysonSphere>();
            mod.CreateMegaStructure("scene", "Scene")
                .OnAssigned(sphere =>
                {
                    applied.Add(sphere);
                    if (switched) return;
                    switched = true;
                    SaveRuntimePatches.GameDataDestroy(oldGame);
                    Stars(2);
                }).Register();
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 9, new ushort[] { 9 }));
            var join = Multiplayer.Write(w =>
            {
                w.Write(2);
                w.Write(0);
                w.Write("s43:scene");
                w.Write(1);
                w.Write("s43:scene");
            });
            Multiplayer.Read(join, MegaStructureSync.Join);
            True(switched, "scene switch reached during replay");
            True(applied.Count == 1 && ReferenceEquals(oldGame.dysonSpheres[0], applied[0]), "old snapshot started on the original world");
            Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(0), "replacement world first star untouched");
            Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(1), "old remaining entries do not leak");
            int version = MegaStructureRuntime.Version;
            MegaStructureSync.ApplyPending();
            Equal(version, MegaStructureRuntime.Version, "aborted snapshot is dropped");
            var fresh = Multiplayer.Write(w =>
            {
                w.Write(1);
                w.Write(1);
                w.Write("s43:scene");
            });
            Multiplayer.Read(fresh, MegaStructureSync.Join);
            Equal(2, applied.Count, "old tail dropped without starting callbacks on either world");
            True(ReferenceEquals(GameMain.data!.dysonSpheres[1], applied[1]), "fresh notification targets the replacement sphere");
            Equal("s43:scene", MegaStructures.GetAssignedKey(1), "fresh join applies to replacement world");
            Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(0), "fresh join keeps other stars vanilla");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            MegaStructureSync.Teardown();
            GameMain.data = null;
        }
    }

    private static void MegaStructureSyncOverflowRecovery()
    {
        MegaStructureSync.Initialize();
        var mod = DspCore.Bind("s43", ModKind.Standard);
        var transport = new S43SyncTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            var world = Stars(2);
            mod.CreateMegaStructure("overflow", "Overflow").Register();
            mod.CreateMegaStructure("drop", "Drop").Register();
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 10, new ushort[] { 10 }));
            GameMain.data = null;
            Multiplayer.Read(Multiplayer.Write(w => { w.Write(1); w.Write(0); w.Write("s43:overflow"); }), MegaStructureSync.Join);
            int warnings = DspCore.Logger!.WarningCount;
            byte[] overflow = Multiplayer.Write(w => { w.Write((byte)0); w.Write(0); w.Write("s43:overflow"); });
            for (int i = 0; i < 1024 + 6; i++)
                Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", overflow, new MultiplayerPacketContext(11, true));
            Equal(warnings + 1, DspCore.Logger.WarningCount, "join queue overflow logs once");
            var fresh = Multiplayer.Write(w => { w.Write(1); w.Write(0); w.Write("s43:drop"); });
            Multiplayer.Read(fresh, MegaStructureSync.Join);
            GameMain.data = world;
            MegaStructureSync.ApplyPending();
            Equal("s43:drop", MegaStructures.GetAssignedKey(0), "fresh snapshot replaces incomplete overflow queue");
            byte[] live = Multiplayer.Write(w => { w.Write((byte)0); w.Write(1); w.Write("s43:drop"); });
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", live, new MultiplayerPacketContext(11, true));
            Equal("s43:drop", MegaStructures.GetAssignedKey(1), "live state applies after recovered snapshot");

            MegaStructureSync.Teardown();
            GameMain.data = null;
            warnings = DspCore.Logger.WarningCount;
            Multiplayer.Read(Multiplayer.Write(w => { w.Write(1); w.Write(0); w.Write("s43:overflow"); }), MegaStructureSync.Join);
            for (int i = 0; i < 1023; i++)
                Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", overflow, new MultiplayerPacketContext(11, true));
            byte[] dropped = Multiplayer.Write(w => { w.Write((byte)0); w.Write(1); w.Write("s43:drop"); });
            var lastAccepted = Multiplayer.Write(w => { w.Write((byte)0); w.Write(0); w.Write("s43:drop"); });
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", lastAccepted, new MultiplayerPacketContext(11, true));
            Equal(warnings, DspCore.Logger.WarningCount, "the last available slot is usable");
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", dropped, new MultiplayerPacketContext(11, true));
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", dropped, new MultiplayerPacketContext(11, true));
            Equal(warnings + 1, DspCore.Logger.WarningCount, "capped drain recovery warns once");
            GameMain.data = world;
            MegaStructureSync.ApplyPending();
            Equal("s43:drop", MegaStructures.GetAssignedKey(0), "entry 1024 supersedes the snapshot and earlier live states");
            Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(1), "states past the cap stay dropped");
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", dropped, new MultiplayerPacketContext(11, true));
            Equal("s43:drop", MegaStructures.GetAssignedKey(1), "live state resumes immediately after drain");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            MegaStructureSync.Teardown();
            GameMain.data = null;
        }
    }

    private static void MegaStructureSyncDeferredJoinOrder()
    {
        MegaStructureSync.Initialize();
        var mod = DspCore.Bind("s43", ModKind.Standard);
        var transport = new S43SyncTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            var world = Stars(2);
            bool reentered = false;
            mod.CreateMegaStructure("drain-a", "DrainA")
                .OnAssigned(sphere =>
                {
                    if (reentered || sphere.starData.index != 1) return;
                    reentered = true;
                    var next = Multiplayer.Write(w =>
                    {
                        w.Write(2);
                        w.Write(0);
                        w.Write("s43:drain-b");
                        w.Write(1);
                        w.Write("s43:drain-b");
                    });
                    Multiplayer.Read(next, MegaStructureSync.Join);
                }).Register();
            mod.CreateMegaStructure("drain-b", "DrainB").Register();
            int completed = 0;
            mod.CreateMegaStructure("drain-c", "DrainC").OnAssigned(_ => completed++).Register();
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 12, new ushort[] { 12 }));
            GameMain.data = null;
            Multiplayer.Read(Multiplayer.Write(w => { w.Write(1); w.Write(0); w.Write("s43:drain-a"); }), MegaStructureSync.Join);
            byte[] first = Multiplayer.Write(w => { w.Write((byte)0); w.Write(1); w.Write("s43:drain-a"); });
            byte[] second = Multiplayer.Write(w => { w.Write((byte)0); w.Write(0); w.Write("s43:drain-c"); });
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", first, new MultiplayerPacketContext(13, true));
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", second, new MultiplayerPacketContext(13, true));
            GameMain.data = world;
            MegaStructureSync.ApplyPending();
            MegaStructureSync.ApplyPending();
            Equal(1, completed, "remaining live event delivered exactly once");
            True(reentered, "deferred state triggered a new snapshot during drain");
            Equal("s43:drain-c", MegaStructures.GetAssignedKey(0), "remaining pre-snapshot state replays after new snapshot");
            Equal("s43:drain-b", MegaStructures.GetAssignedKey(1), "new snapshot stays applied for its stars");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            MegaStructureSync.Teardown();
            GameMain.data = null;
        }
    }

    private static void MegaStructureSyncCrossModuleRecovery()
    {
        MegaStructureSync.Initialize();
        var mod = DspCore.Bind("s43", ModKind.Standard);
        var transport = new S43SyncTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            var world = Stars(2);
            mod.CreateMegaStructure("cross", "Cross").Register();
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 14, new ushort[] { 14 }));
            GameMain.data = null;
            Multiplayer.Read(Multiplayer.Write(w => { w.Write(1); w.Write(1); w.Write("s43:cross"); }), MegaStructureSync.Join);
            GameMain.data = world;
            MegaStructureSync.ApplyPending();
            SequenceEqual(new[] { 1 }, MegaStructures.GetStarsWith("s43:cross"), "recovered snapshot refreshes star query");
            True(DspCore.Blueprints.TryGet("DSPCore.MegaStructures", out _), "blueprint bridge remains registered");
            Multiplayer.UnregisterTransport(transport);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            var save = new MegaStructureSync();
            byte[] exported = Multiplayer.Write(save.Export);
            Multiplayer.Read(exported, reader =>
            {
                Equal(1, reader.ReadInt32(), "only the assigned star is serialized");
                Equal(1, reader.ReadInt32(), "save uses star index");
                Equal("s43:cross", reader.ReadString(), "recovered key is portable across sessions");
            });
            save.IntoOtherSave();
            Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(1), "save teardown clears runtime");
            Multiplayer.Read(exported, save.Import);
            Equal("s43:cross", MegaStructures.GetAssignedKey(1), "save import restores recovered assignment");
            SequenceEqual(new[] { 1 }, MegaStructures.GetStarsWith("s43:cross"), "save import refreshes star query");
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
