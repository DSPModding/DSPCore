using System.Collections.Generic;
using System.Linq;
using DSPCore.NebulaAdapter;
using NebulaAPI;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ReceiverOutputRegression()
    {
        var mod = DspCore.Bind("test", ModKind.Standard);
        var factory = ReceiverFactory(mod, "output");
        var previousPrefabs = PlanetFactory.PrefabDescByModelIndex;
        var previousInsert = PlanetFactory.InsertIntoHandler;
        var history = GameMain.history;
        int previousPiler = history.stationPilerLevel;
        try
        {
            factory.entityPool = [default, new() { id = 1, powerGenId = 1, modelIndex = 2 }, new() { id = 2, beltId = 2 }];
            ref var gen = ref factory.powerSystem.genPool[1];
            gen.entityId = 1;
            gen.productId = 6006;
            gen.productCount = 6.5f;
            var prefabs = new PrefabDesc[]
            {
                new PrefabDesc(), new PrefabDesc(),
                new PrefabDesc { powerProductId = 1208, powerProductHeat = 9000000L },
                new PrefabDesc()
            };
            PlanetFactory.PrefabDescByModelIndex = prefabs;
            history.stationPilerLevel = 4;

            var type = MegaStructures.GetAssigned(0);
            Equal("test:output", type.Key, "receiver type key");
            True(MegaStructureRuntime.Product(type, 6006) != null, "registered product resolves");
            True(MegaStructureRuntime.Product(type, 0) == null, "item zero is not a product");
            True(MegaStructureRuntime.Product(type, 12000) == null, "item above range is rejected");
            Reject<System.ArgumentOutOfRangeException>(() => mod.CreateMegaStructure("invalid", "Invalid").AddReceiverProduct(6006, 0));
            Reject<System.ArgumentOutOfRangeException>(() => mod.CreateMegaStructure("invalid", "Invalid").AddReceiverProduct(12000, 10));
            var invalid = type with { ReceiverProducts = [new(6006, 0)] };
            True(MegaStructureRuntime.Product(invalid, 6006) == null, "non-positive heat product rejected");
            var noProducts = type with { ReceiverProducts = null! };
            True(MegaStructureRuntime.Product(noProducts, 6006) == null, "missing product list rejected");

            gen.productId = 1208;
            True(MegaStructureRuntime.CanReceive(MegaStructures.Vanilla, ref gen, factory), "vanilla prefab product accepted");
            Equal(9000000L, gen.productHeat, "vanilla prefab heat applied");
            gen.productId = 1207;
            False(MegaStructureRuntime.CanReceive(MegaStructures.Vanilla, ref gen, factory), "vanilla product mismatch rejected");
            gen.productId = 1208;
            prefabs[2].powerProductHeat = 0;
            False(MegaStructureRuntime.CanReceive(MegaStructures.Vanilla, ref gen, factory), "vanilla zero heat rejected");
            prefabs[2].powerProductHeat = 9000000L;
            prefabs[3] = null!;
            factory.entityPool[1].modelIndex = 3;
            False(MegaStructureRuntime.CanReceive(MegaStructures.Vanilla, ref gen, factory), "vanilla missing prefab rejected");
            factory.entityPool[1].modelIndex = 2;
            False(MegaStructureRuntime.CanReceive(MegaStructures.Vanilla, ref gen, null), "vanilla missing factory rejected");
            prefabs[0] = new PrefabDesc { powerProductId = 1208, powerProductHeat = 9000000L };
            gen.entityId = 0;
            False(MegaStructureRuntime.CanReceive(MegaStructures.Vanilla, ref gen, factory), "vanilla zero entity rejected");
            gen.entityId = 1;
            False(MegaStructureRuntime.ValidDestination(factory, 99, 6006), "invalid destination entity rejected");
            False(MegaStructureRuntime.ValidDestination(factory, 2, 6006), "non-generator destination rejected");
            False(MegaStructureRuntime.ValidDestination(null!, 1, 6006), "null factory destination rejected");
            var genPool = factory.powerSystem.genPool;
            factory.powerSystem.genPool = null!;
            False(MegaStructureRuntime.ValidDestination(factory, 1, 6006), "null generator pool destination rejected");
            factory.powerSystem.genPool = genPool;
            gen.productId = 6006;

            int accepted = 4;
            int delivered = 0;
            var deliveredItems = new List<int>();
            int partialLimit = -1;
            var calls = new List<(int Target, byte Count)>();
            int Handle(PlanetFactory f, int target, int slot, int item, byte count, byte inc, out byte remain)
            {
                calls.Add((target, count));
                remain = 0;
                if (target != 2) return 0;
                int moved = partialLimit >= 0 ? System.Math.Min((int)count, partialLimit) : count <= accepted ? count : 0;
                if (moved > 0) deliveredItems.Add(item);
                delivered += moved;
                return moved;
            }

            PlanetFactory.InsertIntoHandler = Handle;

            Equal(1, MegaStructureRuntime.InsertReceiverOutput(factory, 2, 0, 6006, 1, 0, out byte remainInc, ref gen), "full pile accepted");
            Equal(3.5f, gen.productCount, "pile accounts for all but vanilla first item");
            Equal(1, calls.Count, "full pile uses one insert");
            Equal(4, (int)calls[0].Count, "full pile count");
            Equal(0, (int)remainInc, "no inc");

            partialLimit = 2;
            gen.productCount = 6.5f;
            calls.Clear();
            Equal(1, MegaStructureRuntime.InsertReceiverOutput(factory, 2, 0, 6006, 1, 0, out remainInc, ref gen), "partial insert accepted");
            Equal(5.5f, gen.productCount, "partial insert keeps uninserted leftover in stock");
            Equal(1, calls.Count, "partial insert does not retry");
            Equal(4, (int)calls[0].Count, "partial insert attempts full pile");
            // Vanilla debits the first unit for every successful port. Let the next port drain the rest.
            gen.productCount -= 1;
            partialLimit = -1;
            int nextPort = MegaStructureRuntime.InsertReceiverOutput(factory, 2, 1, 6006, 1, 0, out remainInc, ref gen);
            gen.productCount -= nextPort;
            Equal(0.5f, gen.productCount, "two ports leave fractional production for the next tick");
            Equal(10, delivered, "one full pile followed by a partial and another full pile");
            SequenceEqual(new[] { 6006, 6006, 6006 }, deliveredItems, "every successful insert routes the selected product");

            accepted = 0;
            gen.productCount = 6.5f;
            calls.Clear();
            Equal(0, MegaStructureRuntime.InsertReceiverOutput(factory, 2, 0, 6006, 1, 0, out remainInc, ref gen), "full belt returns failure");
            Equal(6.5f, gen.productCount, "full belt preserves all product");
            SequenceEqual(new[] { 4 }, calls.Select(x => (int)x.Count), "full belt yields to the next port");
            Equal(0, (int)remainInc, "failed insert keeps inc");

            calls.Clear();
            Equal(0, MegaStructureRuntime.InsertReceiverOutput(factory, 2, 0, 6006, 1, 7, out byte failedInc, ref gen), "full belt fails with inc");
            Equal(10, delivered, "blocked retries cannot duplicate delivery");
            Equal(7, (int)failedInc, "failed pile returns original inc");
            Equal(6.5f, gen.productCount, "failed pile leaves stock intact");

            factory.entityPool[2].beltId = 0;
            accepted = 1;
            gen.productCount = 6.5f;
            calls.Clear();
            Equal(1, MegaStructureRuntime.InsertReceiverOutput(factory, 2, 0, 6006, 1, 0, out remainInc, ref gen), "non-belt insert");
            Equal(6.5f, gen.productCount, "non-belt does not pile");
            Equal(1, calls.Count, "non-belt single insert");
            Equal(1, (int)calls[0].Count, "non-belt count");

            factory.entityPool[2].beltId = 2;
            True(mod.UpdateReceiverProducts(type.Key, _ => [new(6006, 9000000000L, false)]), "disable auto pile");
            accepted = 4;
            gen.productCount = 6.5f;
            calls.Clear();
            Equal(1, MegaStructureRuntime.InsertReceiverOutput(factory, 2, 0, 6006, 1, 0, out remainInc, ref gen), "product without auto pile inserts once");
            Equal(6.5f, gen.productCount, "product without auto pile keeps stock");
            Equal(1, calls.Count, "product without auto pile single insert");
            Equal(1, (int)calls[0].Count, "product without auto pile count");
            True(mod.UpdateReceiverProducts(type.Key, _ => [new(6006, 9000000000L, true)]), "restore auto pile");

            accepted = 4;
            history.stationPilerLevel = 0;
            gen.productCount = 6.5f;
            calls.Clear();
            Equal(1, MegaStructureRuntime.InsertReceiverOutput(factory, 2, 0, 6006, 1, 0, out remainInc, ref gen), "piler level zero");
            Equal(6.5f, gen.productCount, "piler level zero does not subtract");
            Equal(1, (int)calls[0].Count, "piler level zero count");

            history.stationPilerLevel = 4;
            calls.Clear();
            Equal(0, MegaStructureRuntime.InsertReceiverOutput(factory, 0, 0, 6006, 1, 0, out remainInc, ref gen), "invalid output target");
            Equal(0, MegaStructureRuntime.InsertReceiverOutput(factory, factory.entityPool.Length, 0, 6006, 1, 0, out remainInc, ref gen), "out-of-range output target");
            Equal(0, MegaStructureRuntime.InsertReceiverOutput(null!, 2, 0, 6006, 1, 0, out remainInc, ref gen), "null output factory");
            Equal(0, calls.Count, "invalid output targets are not inserted");

            Equal(1, MegaStructureRuntime.Pile(float.NaN, 4, true), "NaN stock");
            Equal(4, MegaStructureRuntime.Pile(float.PositiveInfinity, 4, true), "infinite stock capped by piler level");
            Equal(1, MegaStructureRuntime.Pile(2, 0, true), "zero piler level");
            Equal(1, MegaStructureRuntime.Pile(-2, 4, true), "negative stock");
            Equal(1, MegaStructureRuntime.Pile(float.NaN, 4, false), "disabled pile returns single");

            False(MegaStructureRuntime.Apply(null!, 1, 6006), "null factory apply rejected");
            var powerSystem = factory.powerSystem;
            factory.powerSystem = null!;
            False(MegaStructureRuntime.Apply(factory, 1, 6006), "null power system apply rejected");
            factory.powerSystem = powerSystem;
            var savedPool = powerSystem.genPool;
            powerSystem.genPool = null!;
            False(MegaStructureRuntime.Apply(factory, 1, 6006), "null gen pool apply rejected");
            powerSystem.genPool = savedPool;
            False(MegaStructureRuntime.Apply(factory, -1, 6006), "negative generator apply rejected");
            False(MegaStructureRuntime.Apply(factory, 1, -1), "negative item apply rejected");

            gen.productId = 1208;
            gen.productCount = 2f;
            gen.productHeat = 555;
            False(MegaStructureRuntime.Apply(factory, 1, 6006), "other product with stock is preserved");
            Equal(1208, gen.productId, "other product id preserved");
            Equal(2f, gen.productCount, "other product count preserved");
            Equal(555L, gen.productHeat, "other product heat preserved");

            var power = mod.CreateMegaStructure("power", "Power").AllowPowerMode().AddReceiverProduct(6006, 123).Register();
            Equal("test:power", power.Key, "power type key");
            True(mod.AssignMegaStructure(0, power.Key, true).Allowed, "power type assigned");
            gen.productId = 6006;
            gen.productHeat = 123;
            gen.productCount = 0;
            True(MegaStructureRuntime.Apply(factory, 1, 0), "switch to power mode");
            Equal(0, gen.productId, "power mode clears product");
            Equal(0L, gen.productHeat, "power mode clears product heat");
        }
        finally
        {
            PlanetFactory.PrefabDescByModelIndex = previousPrefabs;
            PlanetFactory.InsertIntoHandler = previousInsert;
            history.stationPilerLevel = previousPiler;
        }
    }

    private static void LegacyImportLoading()
    {
        Stars(3);
        var mod = DspCore.Bind("test", ModKind.Standard);
        mod.CreateMegaStructure("legacy", "Legacy").LegacyTypeId(5).Register();
        var previousState = Multiplayer.Session;
        var adapter = new NebulaMultiplayerTransport(new BepInEx.Logging.ManualLogSource());
        var session = NebulaModAPI.MultiplayerSession = new Session();
        Multiplayer.RegisterTransport(adapter);
        try
        {
            session.LocalPlayer.IsHost = session.IsServer = false;
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));
            int clientBroadcasts = session.Network.Broadcasts;
            mod.ImportLegacyMegaStructureTypes(new[] { 99, 5, 0 });
            Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(1), "client cannot override host assignments");
            Equal(clientBroadcasts, session.Network.Broadcasts, "client legacy import does not broadcast or host relay");

            session.LocalPlayer.IsHost = session.IsServer = true;
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 2 }));
            int hostBroadcasts = session.Network.Broadcasts;
            mod.ImportLegacyMegaStructureTypes(new[] { 99, 0, 5, 0, 5 });
            Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(1), "legacy zero restores vanilla");
            Equal("test:legacy", MegaStructures.GetAssignedKey(2), "legacy import applies on host");
            SequenceEqual(new[] { 2 }, MegaStructures.GetStarsWith("test:legacy"), "migration skips unknown and out-of-galaxy entries");
            Equal(hostBroadcasts, session.Network.Broadcasts, "host legacy import does not broadcast");
            Equal(MegaStructures.VanillaDysonSphereKey, MegaStructures.GetAssignedKey(0), "unknown legacy ID skipped");
        }
        finally
        {
            Multiplayer.NotifySessionChanged(previousState);
            Multiplayer.UnregisterTransport(adapter);
            NebulaModAPI.MultiplayerSession = null!;
        }
    }

    private static void ReceiverClientRequestDoesNotWriteHost()
    {
        var mod = DspCore.Bind("test", ModKind.Standard);
        var factory = ReceiverFactory(mod, "output-client");
        var adapter = new NebulaMultiplayerTransport(new BepInEx.Logging.ManualLogSource());
        var session = NebulaModAPI.MultiplayerSession = new Session();
        Multiplayer.RegisterTransport(adapter);
        try
        {
            ref var gen = ref factory.powerSystem.genPool[1];
            session.LocalPlayer.IsHost = session.IsServer = false;
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, false, true, 2, new ushort[] { 1, 2 }));
            gen.productId = 1208;
            gen.productCount = 0;
            gen.productHeat = 555;
            int broadcasts = session.Network.Broadcasts;
            True(mod.RequestReceiverProduct(101, 1, 6006), "client receiver request relayed");
            Equal(broadcasts + 1, session.Network.Broadcasts, "client receiver request uses host relay");
            Equal(1208, gen.productId, "client receiver request leaves local generator untouched");
            Equal(555L, gen.productHeat, "client receiver request leaves local heat untouched");

            var state = Multiplayer.Write(w => { w.Write((byte)1); w.Write(101); w.Write(1); w.Write(6006); });
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", state, new MultiplayerPacketContext(3, false));
            Equal(1208, gen.productId, "peer cannot acknowledge a pending request");
            Equal(555L, gen.productHeat, "forged reply cannot refresh the heat");
            Multiplayer.DispatchPacket("DSPCore.MegaStructures.state", state, new MultiplayerPacketContext(1, true));
            Equal(0, factory.powerSystem.genPool[2].productId, "single receiver acknowledgment does not switch its neighbor");
            Equal(6006, gen.productId, "authoritative host state applies on client");
            Equal(9000000000L, gen.productHeat, "authoritative host state heat applies");

            session.LocalPlayer.IsHost = session.IsServer = true;
            Multiplayer.NotifySessionChanged(new MultiplayerSessionState(true, true, false, 1, new ushort[] { 1, 2 }));
            gen.productId = 1208;
            gen.productCount = 0;
            gen.productHeat = 555;
            broadcasts = session.Network.Broadcasts;
            var relay = Multiplayer.Write(w => { w.Write((byte)1); w.Write(101); w.Write(1); w.Write(6006); });
            Multiplayer.DispatchHostRelay("DSPCore.MegaStructures.request", relay, new MultiplayerPacketContext(2, false));
            Equal(6006, gen.productId, "host applies authorized remote receiver request");
            Equal(9000000000L, gen.productHeat, "host applies registered product heat");
            Equal(broadcasts + 1, session.Network.Broadcasts, "host broadcasts accepted receiver mode");

            broadcasts = session.Network.Broadcasts;
            gen.productId = 1208;
            gen.productCount = 0;
            var echo = Multiplayer.Write(w => { w.Write((byte)1); w.Write(101); w.Write(1); w.Write(6006); });
            Multiplayer.DispatchHostRelay("DSPCore.MegaStructures.request", echo, MultiplayerPacketContext.Local);
            Equal(1208, gen.productId, "local host relay echo is ignored");
            Equal(broadcasts, session.Network.Broadcasts, "ignored host echo does not broadcast");
        }
        finally
        {
            Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
            Multiplayer.UnregisterTransport(adapter);
            NebulaModAPI.MultiplayerSession = null!;
        }
    }
}
