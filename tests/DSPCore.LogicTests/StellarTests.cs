using System;
using System.IO;
using System.Linq;
using DSPCore.NebulaAdapter;
using NebulaAPI;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static GameData Stars(int count = 2049)
    {
        MegaStructureSync.Teardown();
        GameMain.localPlanet = null;
        return GameMain.data = new GameData
        {
            galaxy = new GalaxyData { stars = Enumerable.Range(0, count).Select(i => new StarData { id = i + 1, index = i }).ToArray() },
            dysonSpheres = new DysonSphere[count], factories = new PlanetFactory[8], factoryCount = 2
        };
    }

    private static void StellarAssignments()
    {
        var game = Stars();
        var save = new MegaStructureSync();
        Equal(0, Multiplayer.Write(save.Export).Length, "no vanilla payload");
        int assigned = 0, removed = 0, reset = 0;
        var mod = DspCore.Bind("test", ModKind.Standard);
        var stars = new[] { EStarType.MainSeqStar };
        var type = mod.CreateMegaStructure("one", "One")
            .LegacyTypeId(1).MaxPerGalaxy(1).AllowedStars(stars)
            .CanAssign(star => new(star.index != 2))
            .OnAssigned(_ => assigned++).OnRemoved(_ => removed++).OnReset(_ => reset++).Register();
        stars[0] = EStarType.GiantStar;
        Reject<ArgumentException>(() => mod.CreateMegaStructure("duplicate", "Duplicate").LegacyTypeId(1).Register());
        False(mod.AssignMegaStructure(2, type.Key).Allowed, "author rejection");
        game.galaxy!.stars![3].type = EStarType.GiantStar;
        False(mod.AssignMegaStructure(3, type.Key).Allowed, "star type");
        False(mod.AssignMegaStructure(-1, type.Key, true).Allowed, "invalid index");
        game.CreateDysonSphere(2048).totalNodeCount = 1;
        False(mod.AssignMegaStructure(2048, type.Key).Allowed, "nonempty sphere");
        game.gameDesc.isSandboxMode = true;
        True(mod.AssignMegaStructure(2048, type.Key).Allowed, "sandbox");
        True(MegaStructures.TryGetAssigned(2048, out var result) && result == type, "last star");
        True(mod.AssignMegaStructure(2048, type.Key).Allowed, "reselection at the galaxy limit is idempotent");
        Equal(0, removed, "reselection cannot retire the current star");
        True(mod.UpdateReceiverProducts(type.Key, _ => [new(6006, 9000000000L)]), "receiver update accepted");
        Equal(6006, MegaStructures.GetAssigned(2048).ReceiverProducts.Single().ItemId, "active receiver list refreshed");
        False(mod.AssignMegaStructure(1, type.Key).Allowed, "galaxy limit");
        True(MegaStructures.GetAssigned(0).CountSwarmEnergy && !type.CountSwarmEnergy, "swarm defaults");
        Equal(1, assigned, "one notification");
        var legacy = new int[2049];
        legacy[15] = 1;
        legacy[16] = 99;
        mod.ImportLegacyMegaStructureTypes(legacy);
        SequenceEqual(new[] { 15 }, MegaStructures.GetStarsWith(type.Key), "legacy assignment");
        Equal(1, removed, "legacy zero removed");
        MegaStructureRuntime.Set(30, "missing:star", true, true);
        var bytes = Multiplayer.Write(save.Export);
        save.IntoOtherSave();
        Equal(1, reset, "reset on exit");
        Multiplayer.Read(bytes, save.Import);
        Equal(type.Key, MegaStructures.GetAssignedKey(15), "save key");
        Equal("missing:star", MegaStructures.GetAssignedKey(30), "unresolved key retained");
        Reject<InvalidDataException>(() => Multiplayer.Read(BitConverter.GetBytes(-1), save.Import));
        Equal(type.Key, MegaStructures.GetAssignedKey(15), "malformed table fails before mutation");
        var restored = MegaStructures.GetStarsWith(type.Key);
        SequenceEqual(new[] { 15 }, restored, "snapshot after import");
        True(ReferenceEquals(restored, MegaStructures.GetStarsWith(type.Key)), "snapshot reused without changes");
        True(MegaStructures.HasStarsWith(type.Key), "presence check");
        SequenceEqual(new[] { 30 }, MegaStructures.GetStarsWith("missing:star"), "unresolved key snapshot");
        True(MegaStructures.HasStarsWith("missing:star"), "unresolved key presence");
        False(MegaStructures.HasStarsWith("missing:none"), "missing key presence");
        Equal(2047, MegaStructures.GetStarsWith(MegaStructures.VanillaDysonSphereKey).Count, "vanilla snapshot");
        True(mod.AssignMegaStructure(20, type.Key, true).Allowed, "force assign after import");
        SequenceEqual(new[] { 15, 20 }, MegaStructures.GetStarsWith(type.Key), "snapshot rebuilt after assignment");
        SequenceEqual(new[] { 15 }, restored, "earlier snapshot unchanged");
        MegaStructureRuntime.Clear();
        Equal(0, Multiplayer.Write(save.Export).Length, "clearing both resolved and missing assignments restores vanilla save bytes");
        Equal(0, MegaStructures.GetStarsWith(type.Key).Count, "snapshot rebuilt after reset");
        False(MegaStructures.HasStarsWith(type.Key), "presence cleared on reset");
        Equal(2049, MegaStructures.GetStarsWith(MegaStructures.VanillaDysonSphereKey).Count, "vanilla restored after reset");
        MegaStructureSync.Teardown();
    }

    private static void StellarRoutes()
    {
        var game = Stars(2);
        var mod = DspCore.Bind("test", ModKind.Standard);
        var routes = mod.CreateMegaStructure("routes", "Routes").ResolveRocket(() => 9001).ResolveSail(() => 6006).Register();
        True(mod.AssignMegaStructure(1, routes.Key).Allowed, "route type assigned");
        var sphere = game.dysonSpheres[1];
        mod.RegisterSiloAmmoOverride("low", (_, _, entity) => entity == 8 ? 811 : 0, 1);
        mod.RegisterSiloAmmoOverride("high", (_, _, entity) => entity == 8 ? 812 : 0, 5);
        mod.RegisterEjectorAmmoOverride("sail", (_, _, entity) => entity == 1 ? 813 : 0);
        mod.RegisterSiloAmmoOverride("local", (_, planet, entity) => planet == 201 && entity == 8 ? 814 : 0, 6);
        mod.RegisterSiloAmmoOverride("bad", (_, _, entity) => entity == 8 ? throw new InvalidOperationException("bad route") : 0, 10);
        Equal(814, MegaStructureRuntime.Silos.Resolve(sphere, 8, 1503, 201), "planet-specific override");
        Equal(812, MegaStructureRuntime.Silos.Resolve(sphere, 8, 1503), "higher priority");
        var other = DspCore.Bind("route.other", ModKind.Standard);
        other.RegisterSiloAmmoOverride("local", (_, planet, entity) => planet == 202 && entity == 8 ? 815 : 0, 7);
        Equal(815, sphere.ResolveSiloAmmo(202, 8, 1503), "second mod can override the same local route on a different planet");
        Equal(814, sphere.ResolveSiloAmmo(201, 8, 1503), "second registration preserves the first planet");
        Equal(9001, MegaStructureRuntime.Silos.Resolve(sphere, 5, 1503), "descriptor fallback");
        Equal(813, MegaStructureRuntime.Ejectors.Resolve(sphere, 1, 1501), "ejector override");
        Equal(6006, sphere.ResolveEjectorAmmo(201, 2, 1501), "ejector fallback");
        var vanilla = new DysonSphere { starData = game.galaxy!.stars![0] };
        var route = MegaStructureRuntime.Silos;
        Equal(7111, route.Select(vanilla, 101, 5, 7111, 10), "unrelated loaded third-party silo keeps refilling");
        Equal(7111, route.Select(vanilla, 101, 5, 7111, 0), "unrelated empty third-party silo keeps ammo");
        Equal(9001, route.Select(sphere, 201, 5, 7111, 0), "managed star claims empty silo");
        Equal(7111, route.Select(vanilla, 201, 5, 9001, 2), "drain old item before restoring");
        Equal(7111, route.Select(vanilla, 201, 5, 9001, 0), "restore original item only after draining");
        Equal(9001, route.Select(sphere, 201, 5, 7111, 0), "claim again");
        Equal(7333, route.Select(vanilla, 201, 5, 7333, 0), "external replacement wins");
        Equal(9001, route.Select(sphere, 201, 5, 7111, 0), "claim before removal");
        route.Forget(201, 5);
        Equal(9001, route.Select(vanilla, 201, 5, 9001, 0), "reused entity owns its own ammo");
        Equal(7444, vanilla.ResolveEjectorAmmo(101, 2, 7444), "vanilla ejector keeps third-party fallback");
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10000; i++)
        {
            route.Select(vanilla, 101, 5, 7111, 0);
            route.Select(sphere, 201, 5, 9001, 1);
        }
        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - start, "per-star lookup and routing");
        var cached = MegaStructures.GetStarsWith("test:routes");
        SequenceEqual(new[] { 1 }, cached, "assigned star snapshot");
        start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10000; i++)
        {
            MegaStructures.HasStarsWith("test:routes");
            MegaStructures.HasStarsWith("test:absent");
            MegaStructures.GetStarsWith("test:routes");
        }
        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - start, "cached snapshot and presence checks");
    }

    private static PlanetFactory ReceiverFactory(ModContext mod, string localKey)
    {
        var data = Stars(2);
        var planet = GameMain.localPlanet = new PlanetData { id = 101, star = data.galaxy!.stars![0] };
        var factory = planet.factory = new PlanetFactory { planet = planet, entityPool = [default, new() { id = 1, powerGenId = 1 }] };
        factory.powerSystem = new PowerSystem { factory = factory, genPool = [default, new() { gamma = true, id = 1 }, new() { gamma = true, id = 2 }, new() { id = 3 }] };
        var type = mod.CreateMegaStructure(localKey, "Receiver")
            .AllowPowerMode(false).AddReceiverProduct(() => 6006, 9000000000L, true).Register();
        True(mod.AssignMegaStructure(0, type.Key).Allowed, "receiver type assigned");
        return factory;
    }

    private static void ReceiverProducts()
    {
        var mod = DspCore.Bind("test", ModKind.Standard);
        var factory = ReceiverFactory(mod, "receiver");
        ref var gen = ref factory.powerSystem.genPool[1];
        var type = MegaStructures.GetAssigned(0);
        False(MegaStructureRuntime.CanReceive(type, ref gen), "power disabled");
        gen.productId = 1208;
        False(MegaStructureRuntime.CanReceive(type, ref gen), "mismatch");
        gen.productCount = 2;
        True(mod.RequestReceiverProduct(101, 0, 6006), "whole planet");
        Equal(1208, gen.productId, "existing stock preserved");
        Equal(6006, factory.powerSystem.genPool[2].productId, "other gamma selected");
        Equal(0, factory.powerSystem.genPool[3].productId, "ordinary generator excluded");
        var package = new StorageComponent { size = 1, grids = [new() { stackSize = 1 }] };
        GameMain.data!.mainPlayer = new Player { package = package };
        False(mod.RequestReceiverProduct(101, 1, 9999), "unsupported product cannot withdraw stock");
        Equal(0, package.GetItemCount(1208), "validate before withdrawal");
        False(mod.RequestReceiverProduct(101, 1, 6006), "partial return retains mode");
        Equal(1, package.GetItemCount(1208), "accepted stock returned once");
        Equal(1f, gen.productCount, "unaccepted stock remains");
        False(mod.RequestReceiverProduct(101, 1, 6006), "full package rejects switch");
        Equal(1208, gen.productId, "full package preserves mode");
        Equal(2f, gen.productCount + package.GetItemCount(1208), "repeated rejection conserves all stock");
        package.grids[0].stackSize = 2;
        True(mod.RequestReceiverProduct(101, 1, 6006), "one receiver");
        Equal(2, package.GetItemCount(1208), "retry conserves stock");
        Equal(0f, gen.productCount, "old stock cannot become output in the new mode");
        True(MegaStructureRuntime.CanReceive(type, ref gen), "valid product");
        Equal(9000000000L, gen.productHeat, "long heat");
        Equal(2, MegaStructureRuntime.Pile(2.9f, 4, true), "available stock");
        Equal(3, MegaStructureRuntime.Pile(12, 3, true), "piler level");
        Equal(1, MegaStructureRuntime.Pile(12, 3, false), "no piling");
        True(DspCore.Blueprints.TryGet("DSPCore.MegaStructures", out var descriptor), "blueprint bridge");
        var block = descriptor.Copy(factory, 1)!;
        gen.productId = 0;
        gen.productHeat = 0;
        int[] tagged = BuildingParameterRuntime.AppendBlocks([], [block]);
        True(MegaStructureSync.CanPasteTagged(tagged, factory, 1), "custom mode accepted when vanilla rejects it");
        var mapped = BuildingParameterIdRemapper.MapBlocks(tagged, (_, id) => id + 1);
        Equal(6007, BuildingParameterRuntime.ReadBlocks(mapped)[0].Data[0], "receiver tag ID remapping");
        Equal(6006, block.Data[0], "source unchanged");
        var receiver = new BuildingParameters { type = BuildingType.Receiver, parameters = tagged };
        bool preview = false, pasted = false;
        BuildingParameterRuntimePatches.CanPasteToFactoryObject(receiver, ref preview, 1, factory);
        BuildingParameterRuntimePatches.BeforePaste(ref receiver, 1, factory, out var saved);
        BuildingParameterRuntimePatches.PasteToFactoryObject(ref receiver, ref pasted, 1, factory, saved);
        True(preview && pasted, "receiver override survives vanilla rejection");
        Equal(6006, gen.productId, "receiver product applied by direct paste");
        gen.productId = 0;
        gen.productHeat = 0;
        descriptor.ApplyPrebuild!(factory, 1, block);
        Equal(9000000000L, gen.productHeat, "blueprint long heat");
        Equal(6006, gen.productId, "blueprint product");
    }

    private static void EarlyReceiverSnapshot()
    {
        var mod = DspCore.Bind("test", ModKind.Standard);
        var factory = ReceiverFactory(mod, "early");
        True(mod.RequestReceiverProduct(101, 1, 6006), "host receiver configured");
        var modes = MegaStructureSync.ExportReceivers(101);
        var join = Multiplayer.Write(MegaStructureSync.WriteTable);
        var game = GameMain.data;
        MegaStructureRuntime.Clear();
        ref var gen = ref factory.powerSystem.genPool[1];
        gen.productId = 0;
        gen.productHeat = 0;
        var adapter = new NebulaMultiplayerTransport(new BepInEx.Logging.ManualLogSource());
        NebulaModAPI.MultiplayerSession = new Session();
        Multiplayer.RegisterTransport(adapter);
        try
        {
            GameMain.data = null;
            Multiplayer.Read(join, MegaStructureSync.Join);
            GameMain.data = game;
            Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(0), "assignment still pending");
            MegaStructureSync.ImportReceivers(101, modes);
            Equal("test:early", MegaStructures.GetAssignedKey(0), "assignment precedes receiver validation");
            Equal(6006, gen.productId, "initial planet product before galaxy tick");
            Equal(9000000000L, gen.productHeat, "initial planet heat");
            int version = MegaStructureRuntime.Version;
            gen.productCount = 1.5f;
            MegaStructureSync.ApplyPending();
            Equal(1.5f, gen.productCount, "opening tick preserves newly generated stock");
            Equal(version, MegaStructureRuntime.Version, "first tick does not replay join");
        }
        finally
        {
            GameMain.data = game;
            Multiplayer.UnregisterTransport(adapter);
            NebulaModAPI.MultiplayerSession = null!;
        }
    }

    private static void StellarNetwork()
    {
        var mod = DspCore.Bind("test", ModKind.Standard);
        var factory = ReceiverFactory(mod, "network");
        var network = MegaStructures.GetAssigned(0);
        var adapter = new NebulaMultiplayerTransport(new BepInEx.Logging.ManualLogSource());
        var session = NebulaModAPI.MultiplayerSession = new Session();
        Multiplayer.RegisterTransport(adapter);
        try
        {
            True(mod.RequestMegaStructureAssignment(1, network.Key).Allowed, "send client request");
            Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(1), "wait for host");
            var hostState = Multiplayer.Write(w => { w.Write((byte)0); w.Write(1); w.Write("test:network"); });
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", hostState, new(3, false));
            SequenceEqual(new[] { 0 }, MegaStructures.GetStarsWith(network.Key), "peer cannot forge a structure assignment");
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", hostState, new(1, true));
            Equal("test:network", MegaStructures.GetAssignedKey(1), "host assignment applied");
            SequenceEqual(new[] { 0, 1 }, MegaStructures.GetStarsWith("test:network"), "snapshot updated by host state");
            True(MegaStructures.HasStarsWith("test:network"), "presence after host state");
            MegaStructureRuntime.Set(1, "missing:remote", true, true);
            Equal("missing:remote", MegaStructures.GetAssignedKey(1), "retain missing host key");
            Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssigned(1).Key, "stop running previous host type");
            True(mod.RequestReceiverProduct(101, 0, 6006), "request receiver");
            Equal(2, session.Network.Broadcasts, "two relays");
            var packet = Multiplayer.Write(w => { w.Write((byte)1); w.Write(101); w.Write(0); w.Write(6006); });
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", packet, new(3, false));
            Equal(0, factory.powerSystem.genPool[1].productId, "reject peer");
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", packet, new(1, true));
            Equal(6006, factory.powerSystem.genPool[2].productId, "apply host state");
            var modes = MegaStructureSync.ExportReceivers(101);
            factory.powerSystem.genPool[2].productId = 0;
            MegaStructureSync.ImportReceivers(101, modes);
            Equal(6006, factory.powerSystem.genPool[2].productId, "loaded planet snapshot");
            var snapshot = Multiplayer.GetAdapterSnapshot().ModSyncs.Single();
            var bytes = Multiplayer.Write(snapshot.ExportJoinState!);
            var game = GameMain.data;
            GameMain.data = null;
            MegaStructureRuntime.Clear();
            Multiplayer.Read(bytes, snapshot.ImportJoinState!);
            GameMain.data = game;
            DSPGame.IsMenuDemo = true;
            MegaStructureSync.ApplyPending();
            Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(0), "do not mutate menu galaxy");
            MegaStructureSync.Teardown();
            DSPGame.IsMenuDemo = false;
            MegaStructureSync.ApplyPending();
            Equal("test:network", MegaStructures.GetAssignedKey(0), "join before galaxy");
            session.LocalPlayer.IsHost = session.IsServer = true;
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, []));
            Multiplayer.DispatchHostRelay("DSPCore.MegaStructures.request", packet, new(4, false));
            Equal(3, session.Network.Broadcasts, "host rebroadcast");
        }
        finally { Multiplayer.UnregisterTransport(adapter); NebulaModAPI.MultiplayerSession = null!; }
    }
}
