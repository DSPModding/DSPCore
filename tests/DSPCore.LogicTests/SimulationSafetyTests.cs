using System;
using System.IO;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void VirtualStatsPendingRoundTrip()
    {
        var stats = AttachStats();
        var handler = new VirtualStatsRuntime();
        var mod = DspCore.Bind("late.stats", ModKind.Standard);
        void Register() => mod.RegisterVirtualStatSource("orbit", 0, "Orbit", o => o.IncludeTraffic = true);
        try
        {
            Register();
            True(mod.TryGetVirtualFactoryStat("orbit", out var first), "registered production");
            True(mod.TryGetVirtualTrafficStat("orbit", out var traffic), "registered traffic");
            True(VirtualStats.TryGetVirtualAstroId("late.stats:orbit", out var savedFilter), "selectable source");
            first.energyConsumption = 1234;
            traffic.count = 22;
            var original = Multiplayer.Write(handler.Export);
            mod.UnregisterVirtualStatSource("orbit");
            Multiplayer.Read(original, handler.Import);
            Equal(-1, VirtualStatsView.AvailableFilter(savedFilter), "temporarily missing selections are safe to use");
            True(handler.HasData, "saving while the supplying mod is absent must preserve its history");
            var second = Multiplayer.Write(handler.Export);
            handler.IntoOtherSave();
            Multiplayer.Read(second, handler.Import);
            var duplicate = Multiplayer.Write(w =>
            {
                w.Write(1);
                w.Write(2);
                for (int i = 0; i < 2; i++) w.Write(original, 8, original.Length - 8);
            });
            Reject<InvalidDataException>(() => Multiplayer.Read(duplicate, handler.Import));
            Register();
            Equal(savedFilter, VirtualStatsView.AvailableFilter(savedFilter), "same chart selection resolves after registration");
            True(mod.TryGetVirtualFactoryStat("orbit", out var restored), "history reattached");
            True(mod.TryGetVirtualTrafficStat("orbit", out var restoredTraffic), "traffic reattached");
            Equal(1234L, restored.energyConsumption, "bad replacement did not erase pending production");
            Equal(22, restoredTraffic.count, "traffic survived a save without the provider");
            Equal(456L, stats.production.factoryStatPool[0].energyConsumption, "physical factory retained");
        }
        finally
        {
            mod.UnregisterVirtualStatSource("orbit");
            VirtualStatsRuntime.Detach(stats);
        }
    }

    private static void VirtualStatsMutationBoundary()
    {
        var stats = AttachStats();
        var mod = DspCore.Bind("tick.stats", ModKind.Standard);
        try
        {
            mod.RegisterVirtualStatSource("first", 0, "First", o => o.IncludeTraffic = true);
            mod.RegisterVirtualStatSource("second", 1, "Second");
            True(mod.TryGetVirtualFactoryStat("first", out var first), "production present");
            True(mod.TryGetVirtualTrafficStat("first", out var traffic), "traffic present");
            True(mod.TryGetVirtualFactoryStat("second", out var second), "peer present");
            VirtualStatsRuntime.BeginTick();
            try
            {
                True(mod.UnregisterVirtualStatSource("first"), "request removal");
                mod.RegisterVirtualStatSource("third", 0, "Third");
                False(first.Freed || traffic.Freed, "workers retain both histories until they join");
                True(ReferenceEquals(first, stats.production.factoryStatPool[8]), "first slot still bound");
                True(ReferenceEquals(second, stats.production.factoryStatPool[9]), "peer cannot move mid-frame");
            }
            finally { VirtualStatsRuntime.EndTick(); }
            True(first.Freed && traffic.Freed, "resources released after the frame");
            True(ReferenceEquals(second, stats.production.factoryStatPool[8]), "peer moved after the frame");
            True(mod.TryGetVirtualFactoryStat("third", out _), "queued addition committed");
        }
        finally
        {
            foreach (var key in new[] { "first", "second", "third" }) mod.UnregisterVirtualStatSource(key);
            VirtualStatsRuntime.Detach(stats);
        }
    }

    private static void MegaReceiverAuthority()
    {
        var mod = DspCore.Bind("authority", ModKind.Standard);
        var factory = ReceiverFactory(mod, "hub");
        var transport = new S43SyncTransport();
        Multiplayer.RegisterTransport(transport);
        try
        {
            var package = new StorageComponent { size = 1, grids = [new() { stackSize = 10 }] };
            GameMain.data!.mainPlayer = new Player { package = package };
            ref var gen = ref factory.powerSystem.genPool[1];
            gen.productId = 1208;
            gen.productCount = 3.5f;
            var change = Multiplayer.Write(w => { w.Write((byte)1); w.Write(101); w.Write(1); w.Write(6006); });
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, [1, 2]));
            MegaStructureSync.Receive(change, false);
            Equal(0, package.GetItemCount(1208), "remote request cannot refund to host");
            Equal(3.5f, gen.productCount, "remote request cannot discard host stock");
            True(mod.RequestReceiverProduct(101, 1, 6006), "host may switch its own receiver");
            True(mod.RequestReceiverProduct(101, 1, 6006), "repeated command is safe");
            Equal(3, package.GetItemCount(1208), "whole items refunded exactly once");
            var snapshot = MegaStructureSync.ExportReceivers(101);
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, [1, 2]));
            gen.productId = 1208;
            gen.productCount = 3.5f;
            MegaStructureSync.Receive(change, true);
            Equal(6006, gen.productId, "authoritative switch overrides stale client mode");
            Equal(0f, gen.productCount, "old stock never changes identity");
            gen.productCount = 2;
            MegaStructureSync.Receive(change, true);
            Equal(2f, gen.productCount, "duplicate mode update preserves new production");
            gen.productId = 1208;
            MegaStructureSync.ImportReceivers(101, snapshot);
            Equal(6006, gen.productId, "planet snapshot also replaces stale client mode");
            Equal(3, package.GetItemCount(1208), "client replay cannot pay again");
        }
        finally
        {
            Multiplayer.UnregisterTransport(transport);
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            MegaStructureSync.Teardown();
            GameMain.data = null;
        }
    }

    private static void MegaTickIsolation()
    {
        var first = DspCore.Bind("tick.throws", ModKind.Standard);
        var peer = DspCore.Bind("tick.peer", ModKind.Standard);
        var sphere = Stars(1).CreateDysonSphere(0);
        int calls = 0;
        using var before = first.OnMegaStructureBeforeGameTick(_ => throw new IOException());
        using var tick = first.OnMegaStructureGameTick((_, _) => throw new IOException());
        using var galaxy = first.OnMegaStructureGalaxyTick(_ => throw new IOException());
        using var observer1 = peer.OnMegaStructureBeforeGameTick(_ => calls++);
        using var observer2 = peer.OnMegaStructureGameTick((_, _) => calls++);
        using var observer3 = peer.OnMegaStructureGalaxyTick(_ => calls++);
        MegaStructures.BeforeGameTick(sphere);
        MegaStructures.GameTick(sphere, 10);
        MegaStructures.GalaxyTick(10);
        Equal(3, calls, "peer receives each phase despite earlier exceptions");
    }

    private static void BlueprintVetoAndCount()
    {
        var mod = DspCore.Bind("paste.guard", ModKind.Standard);
        int checkedId = 0, writes = 0;
        bool allowed = false;
        mod.RegisterBlueprint("mode", (_, _) => [42], (_, _, _) => writes++, o =>
            o.CanPaste = (_, id, _) => { checkedId = id; return allowed; });
        var factory = new PlanetFactory { entityPool = [default, new() { id = 1, protoId = 2001 }],
            prebuildPool = [default, new() { id = 1, protoId = 2001, paramCount = 2, parameters = [8, 9] }] };
        var source = new BuildingParameters { type = BuildingType.Belt, itemId = 2001, parameters = [1, 2] };
        BuildingParameterRuntime.AddCopiedBlocks(ref source, 1, factory);
        bool preview = true;
        BuildingParameterRuntimePatches.CanPasteToFactoryObject(source, ref preview, -1, factory);
        False(preview, "prebuild must honor a veto");
        Equal(-1, checkedId, "prebuild validator receives the signed object ID");
        var tagged = source.parameters;
        foreach (int target in new[] { 1, -1 })
        {
            checkedId = 0;
            False(BuildingParameterRuntimePatches.BeforePaste(ref source, target, factory, out var rejected), "veto precedes vanilla writes");
            Equal(target, checkedId, "direct paste validates without preview");
            bool accepted = false;
            BuildingParameterRuntimePatches.PasteToFactoryObject(ref source, ref accepted, target, factory, rejected, false);
            False(accepted, "no successful paste tip on refusal");
            True(ReferenceEquals(tagged, source.parameters), "clipboard remains reusable");
            SequenceEqual(new[] { 8, 9 }, factory.prebuildPool[1].parameters, "prebuild retained old settings");
        }
        allowed = true;
        checkedId = 0;
        False(BuildingParameterRuntimePatches.BeforePaste(ref source, 1, factory, out _, false), "earlier cancellation is final");
        Equal(0, checkedId, "earlier cancellation skips the validator");
        True(BuildingParameterRuntimePatches.BeforePaste(ref source, 1, factory, out var approved), "valid entity reaches vanilla");
        bool canceled = false;
        BuildingParameterRuntimePatches.PasteToFactoryObject(ref source, ref canceled, 1, factory, approved, false);
        True(ReferenceEquals(tagged, source.parameters), "later cancellation restores the clipboard");
        Equal(0, writes, "canceled actions never dispatch a block");
        var items = LDB.items.dataArray;
        try
        {
            LDB.items.dataArray = [new ItemProto { ID = 2001, prefabDesc = new PrefabDesc() }];
            BuildingParameterRuntime.ApplyPrebuild(1, tagged, factory);
            Equal(0, writes, "omitting ApplyPrebuild does not reuse a live-entity paste handler");
        }
        finally { LDB.items.dataArray = items; }
        var plain = new BuildingParameters { parameters = [11, 12] };
        True(BuildingParameterRuntimePatches.BeforePaste(ref plain, 1, factory, out var plainState), "ordinary vanilla path");
        True(plainState == null, "ordinary data needs no restoration");
        var buffer = new int[tagged.Length + 5];
        tagged.CopyTo(buffer, 0);
        factory.prebuildPool[1].parameters = buffer;
        factory.prebuildPool[1].paramCount = tagged.Length;
        True(BuildingParameterRuntimePatches.BeforeCopy(-1, factory, out var copyState), "copy supported prebuild");
        try { SequenceEqual(tagged, factory.prebuildPool[1].parameters, "copy reads exactly the declared range"); }
        finally { BuildingParameterRuntimePatches.RestoreCopy(factory, copyState); }
        True(ReferenceEquals(buffer, factory.prebuildPool[1].parameters), "copy restores the backing buffer");
        BuildingParameterRuntimePatches.BeforeCreateEntityLogicComponents(factory, 1, 1, out var state);
        try
        {
            Equal(2, factory.prebuildPool[1].paramCount, "only vanilla data participates during construction");
            SequenceEqual(new[] { 1, 2 }, factory.prebuildPool[1].parameters, "ignore unused capacity");
        }
        finally { BuildingParameterRuntimePatches.RestoreCreateEntityLogicComponents(factory, state); }
        True(ReferenceEquals(buffer, factory.prebuildPool[1].parameters), "restore original capacity");
        Equal(tagged.Length, factory.prebuildPool[1].paramCount, "restore original logical length");
        factory.prebuildPool[1].parameters = tagged;
        factory.prebuildPool[1].paramCount = 2;
        BuildingParameterRuntimePatches.BeforeCreateEntityLogicComponents(factory, 1, 1, out var stale);
        try
        {
            var raw = factory.prebuildPool[1].parameters;
            BuildingParameterRuntimePatches.BeforeApplyPrebuild(factory, 1, ref raw, out var payload);
            Equal(0, BuildingParameterRuntime.ReadBlocks(payload).Count, "stale capacity cannot restore a discarded block");
        }
        finally { BuildingParameterRuntimePatches.RestoreCreateEntityLogicComponents(factory, stale); }
    }

    private static void BlueprintStrictMap()
    {
        var mod = DspCore.Bind("strict", ModKind.Standard);
        mod.RegisterBlueprint("product", (_, _) => [9001], (_, _, _) => { }, o =>
            o.RemapIds = (data, map) => data[0] = map(ProtoKind.Item, data[0]));
        var source = new BuildingParameters { parameters = [123] };
        BuildingParameterRuntime.AddCopiedBlocks(ref source, 1, new PlanetFactory());
        var map = new ProtoIdRemapTable(new ProtoIdSnapshot([new ProtoIdEntry(ProtoKind.Item, "strict", "missing", 9001)]),
            new ProtoIdSnapshot(Array.Empty<ProtoIdEntry>()));
        Reject<InvalidDataException>(() => BuildingParameterIdRemapper.MapBlocks(source.parameters, map.Map));
        Equal(9001, BuildingParameterRuntime.ReadBlocks(source.parameters)[0].Data[0], "strict failure leaves source untouched");
    }
}
