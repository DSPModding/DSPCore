using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void MultiplayerRegistryBoundaries()
    {
        RegistryValidationAndNullDispatch();
        RegistryOwnershipAndBuiltIns();
        RegistryReentryAndConcurrency();
    }

    private static void RegistryValidationAndNullDispatch()
    {
        Reject<ArgumentNullException>(() => DspCore.Multiplayer.RegisterModSync(null!));
        Reject<ArgumentException>(() => DspCore.Multiplayer.RegisterModSync(new ModSyncDescriptor(" ", "1")));
        Reject<ArgumentException>(() => DspCore.Multiplayer.RegisterModSync(new ModSyncDescriptor("mod.registry", " ")));

        Reject<ArgumentNullException>(() => DspCore.Multiplayer.RegisterPacket((MultiplayerPacketDescriptor)null!));
        Reject<ArgumentException>(() => DspCore.Multiplayer.RegisterPacket(new MultiplayerPacketDescriptor(" ", "mod.registry", _ => { })));
        Reject<ArgumentException>(() => DspCore.Multiplayer.RegisterPacket(new MultiplayerPacketDescriptor("mod.registry.packet", " ", _ => { })));
        Reject<ArgumentException>(() => DspCore.Multiplayer.RegisterPacket(new MultiplayerPacketDescriptor("mod.registry.packet", "mod.registry", null!)));

        Reject<ArgumentNullException>(() => DspCore.Multiplayer.RegisterRelay(null!));
        Reject<ArgumentException>(() => DspCore.Multiplayer.RegisterRelay(new MultiplayerRelayDescriptor(" ", "mod.registry", _ => { })));
        Reject<ArgumentException>(() => DspCore.Multiplayer.RegisterRelay(new MultiplayerRelayDescriptor("mod.registry.relay", " ", _ => { })));
        Reject<ArgumentException>(() => DspCore.Multiplayer.RegisterRelay(new MultiplayerRelayDescriptor("mod.registry.relay", "mod.registry", null!)));

        Reject<ArgumentNullException>(() => DspCore.Multiplayer.RegisterPlanetData(null!));
        Reject<ArgumentException>(() => DspCore.Multiplayer.RegisterPlanetData(
            new MultiplayerPlanetDataDescriptor(" ", "mod.registry", _ => [], (_, _) => { })));
        Reject<ArgumentException>(() => DspCore.Multiplayer.RegisterPlanetData(
            new MultiplayerPlanetDataDescriptor("mod.registry.planet", " ", _ => [], (_, _) => { })));
        Reject<ArgumentException>(() => DspCore.Multiplayer.RegisterPlanetData(
            new MultiplayerPlanetDataDescriptor("mod.registry.planet", "mod.registry", null!, (_, _) => { })));
        Reject<ArgumentException>(() => DspCore.Multiplayer.RegisterPlanetData(
            new MultiplayerPlanetDataDescriptor("mod.registry.planet", "mod.registry", _ => [], null!)));

        Reject<ArgumentNullException>(() => DspCore.Multiplayer.RegisterClientIntoOtherSave(null!));
        Reject<ArgumentException>(() => DspCore.Multiplayer.RegisterClientIntoOtherSave(new MultiplayerClientSaveDescriptor(" ", () => { })));
        Reject<ArgumentException>(() => DspCore.Multiplayer.RegisterClientIntoOtherSave(new MultiplayerClientSaveDescriptor("mod.registry", null!)));

        var empty = Multiplayer.GetAdapterSnapshot();
        Equal(0, empty.ModSyncs.Count, "rejected registrations leave mod syncs empty");
        Equal(0, empty.Packets.Count, "rejected registrations leave packets empty");
        Equal(0, empty.Relays.Count, "rejected registrations leave relays empty");
        Equal(0, empty.PlanetDataRequests.Count, "rejected registrations leave planet data empty");
        Equal(0, empty.ClientSaveInitializers.Count, "rejected registrations leave client saves empty");

        False(Multiplayer.TryGetPacket(null!, out _), "null packet id lookup returns false");
        False(Multiplayer.TryGetPacket(" ", out _), "empty packet id lookup returns false");
        False(Multiplayer.TryGetHostRelay(null!, out _), "null relay id lookup returns false");
        False(Multiplayer.TryGetHostRelay(" ", out _), "empty relay id lookup returns false");
        False(Multiplayer.TryGetPlanetDataRequest(null!, out _), "null planet request id lookup returns false");
        False(Multiplayer.TryGetPlanetDataRequest(" ", out _), "empty planet request id lookup returns false");
        False(Multiplayer.TryGetClientSaveInitializer(null!, out _), "null client save owner lookup returns false");
        False(Multiplayer.TryGetClientSaveInitializer(" ", out _), "empty client save owner lookup returns false");

        False(Multiplayer.DispatchPacket(null!, [], new MultiplayerPacketContext(1, true)), "null packet id dispatch returns false");
        False(Multiplayer.DispatchPacket(" ", [], new MultiplayerPacketContext(1, true)), "empty packet id dispatch returns false");
        False(Multiplayer.DispatchPacket("mod.registry.missing", null!, null!), "unknown packet accepts null payload and context");
        False(Multiplayer.DispatchHostRelay(null!, [], new MultiplayerPacketContext(1, true)), "null relay id dispatch returns false");
        False(Multiplayer.DispatchHostRelay(" ", null!, null!), "empty relay id dispatch returns false");
        False(Multiplayer.TryExportPlanetData(null!, 0, out _), "null planet export id returns false");
        False(Multiplayer.ImportPlanetData(null!, 0, []), "null planet import id returns false");
        DspCore.Multiplayer.RemoveAutoSync(null!);
        DspCore.Multiplayer.RemoveAutoSync(" ");

        byte[]? packetPayload = null;
        MultiplayerPacketContext? packetContext = null;
        Multiplayer.RegisterPacket("mod.registry.packet", "mod.registry", (payload, context) =>
        {
            packetPayload = payload;
            packetContext = context;
        });
        True(Multiplayer.DispatchPacket("mod.registry.packet", null!, null!), "packet dispatch normalizes null payload and context");
        True(packetPayload != null && packetPayload.Length == 0, "null packet payload becomes an empty array");
        Equal(MultiplayerPacketContext.Local, packetContext, "null packet context becomes local");

        byte[]? relayPayload = null;
        MultiplayerPacketContext? relayContext = null;
        Multiplayer.RegisterHostRelay(new MultiplayerRelayDescriptor(
            "mod.registry.relay",
            "mod.registry",
            _ => throw new InvalidOperationException("fallback must not run"),
            (payload, context) =>
            {
                relayPayload = payload;
                relayContext = context;
            }));
        True(Multiplayer.DispatchHostRelay("mod.registry.relay", null!, null!), "relay dispatch normalizes null payload and context");
        True(relayPayload != null && relayPayload.Length == 0, "null relay payload becomes an empty array");
        Equal(MultiplayerPacketContext.Local, relayContext, "null relay context becomes local");

        byte[]? fallbackPayload = null;
        Multiplayer.RegisterHostRelay(new MultiplayerRelayDescriptor(
            "mod.registry.relay.fallback",
            "mod.registry",
            payload => fallbackPayload = payload));
        True(Multiplayer.DispatchHostRelay("mod.registry.relay.fallback", null!, null!), "legacy relay dispatch uses handler");
        True(fallbackPayload != null && fallbackPayload.Length == 0, "legacy relay handler receives an empty array");
        Equal(0, DspCore.Errors.Reports.Count, "null dispatch normalization reports no handler errors");
    }

    private static void RegistryOwnershipAndBuiltIns()
    {
        var packetA = new MultiplayerPacketDescriptor("mod.ownership.packet", "mod.owner.a", _ => { });
        DspCore.Multiplayer.RegisterPacket(packetA);
        Reject<InvalidOperationException>(() =>
            DspCore.Multiplayer.RegisterPacket(new MultiplayerPacketDescriptor("mod.ownership.packet", "mod.owner.b", _ => { })));
        True(Multiplayer.TryGetPacket("mod.ownership.packet", out var storedPacket) && ReferenceEquals(storedPacket, packetA),
            "foreign packet registration keeps the first owner");
        var packetA2 = new MultiplayerPacketDescriptor("mod.ownership.packet", "mod.owner.a", _ => { });
        DspCore.Multiplayer.RegisterPacket(packetA2);
        True(Multiplayer.TryGetPacket("mod.ownership.packet", out storedPacket) && ReferenceEquals(storedPacket, packetA2),
            "same owner replaces its packet declaration");

        var relayA = new MultiplayerRelayDescriptor("mod.ownership.relay", "mod.owner.a", _ => { });
        DspCore.Multiplayer.RegisterRelay(relayA);
        Reject<InvalidOperationException>(() =>
            DspCore.Multiplayer.RegisterRelay(new MultiplayerRelayDescriptor("mod.ownership.relay", "mod.owner.b", _ => { })));
        True(Multiplayer.TryGetHostRelay("mod.ownership.relay", out var storedRelay) && ReferenceEquals(storedRelay, relayA),
            "foreign relay registration keeps the first owner");
        var relayA2 = new MultiplayerRelayDescriptor("mod.ownership.relay", "mod.owner.a", _ => { });
        DspCore.Multiplayer.RegisterRelay(relayA2);
        True(Multiplayer.TryGetHostRelay("mod.ownership.relay", out storedRelay) && ReferenceEquals(storedRelay, relayA2),
            "same owner replaces its relay declaration");

        var planetA = new MultiplayerPlanetDataDescriptor("mod.ownership.planet", "mod.owner.a", _ => [], (_, _) => { });
        DspCore.Multiplayer.RegisterPlanetData(planetA);
        Reject<InvalidOperationException>(() => DspCore.Multiplayer.RegisterPlanetData(
            new MultiplayerPlanetDataDescriptor("mod.ownership.planet", "mod.owner.b", _ => [], (_, _) => { })));
        True(Multiplayer.TryGetPlanetDataRequest("mod.ownership.planet", out var storedPlanet) && ReferenceEquals(storedPlanet, planetA),
            "foreign planet data registration keeps the first owner");

        var saveA = new MultiplayerClientSaveDescriptor("mod.owner.a", () => { });
        DspCore.Multiplayer.RegisterClientIntoOtherSave(saveA);
        var saveA2 = new MultiplayerClientSaveDescriptor("mod.owner.a", () => { });
        DspCore.Multiplayer.RegisterClientIntoOtherSave(saveA2);
        True(Multiplayer.TryGetClientSaveInitializer("mod.owner.a", out var storedSave) && ReferenceEquals(storedSave, saveA2),
            "client save initializer replaces by owner GUID");
        False(Multiplayer.TryGetClientSaveInitializer("mod.owner.b", out _), "client save initializer is isolated by owner");

        Reject<InvalidOperationException>(() =>
            Multiplayer.RegisterPacket("dspcore.mp.inv.give.req", "mod.owner.b", _ => { }));
        False(Multiplayer.TryGetPacket("dspcore.mp.inv.give.req", out _), "reserved packet id is not inserted for another owner");
        Reject<InvalidOperationException>(() =>
            Multiplayer.RegisterHostRelay("dspcore.mp.inv.take.ack", "mod.owner.b", _ => { }));
        False(Multiplayer.TryGetHostRelay("dspcore.mp.inv.take.ack", out _), "reserved relay id is not inserted for another owner");
        Reject<InvalidOperationException>(() => DspCore.Multiplayer.RegisterPlanetData(
            new MultiplayerPlanetDataDescriptor("dspcore.mp.inv.planet", "mod.owner.b", _ => [], (_, _) => { })));

        int builtInPackets = 0;
        int builtInRelays = 0;
        Multiplayer.RegisterPacket("dspcore.mp.inv.give.req", DSPCorePlugin.PluginGuid, (payload, context) =>
        {
            if (payload.Length == 0 && context.IsLocalEcho) builtInPackets++;
        });
        Multiplayer.RegisterHostRelay("dspcore.mp.inv.take.ack", DSPCorePlugin.PluginGuid, (payload, _) =>
        {
            if (payload.Length == 0) builtInRelays++;
        });
        True(Multiplayer.DispatchPacket("dspcore.mp.inv.give.req", null!, new MultiplayerPacketContext(0, false, true)),
            "built-in packet dispatch accepts null payload");
        True(Multiplayer.DispatchHostRelay("dspcore.mp.inv.take.ack", null!, new MultiplayerPacketContext(0, false, true)),
            "built-in relay dispatch accepts null payload");
        Equal((1, 1), (builtInPackets, builtInRelays), "built-in handlers receive empty payloads without null errors");
        Reject<InvalidOperationException>(() =>
            Multiplayer.RegisterPacket("dspcore.mp.inv.give.req", "mod.owner.b", _ => { }));
        Reject<InvalidOperationException>(() =>
            Multiplayer.RegisterHostRelay("dspcore.mp.inv.take.ack", "mod.owner.b", _ => { }));
        True(Multiplayer.TryGetPacket("dspcore.mp.inv.give.req", out var builtInPacket) &&
            builtInPacket.OwnerModGuid == DSPCorePlugin.PluginGuid, "built-in packet owner remains DSPCore");
        var replacementBuiltIn = new MultiplayerPacketDescriptor("dspcore.mp.inv.give.req", DSPCorePlugin.PluginGuid, _ => { });
        DspCore.Multiplayer.RegisterPacket(replacementBuiltIn);
        True(Multiplayer.TryGetPacket("dspcore.mp.inv.give.req", out builtInPacket) && ReferenceEquals(builtInPacket, replacementBuiltIn),
            "DSPCore can replace its own built-in declaration");
        Equal(0, DspCore.Errors.Reports.Count, "ownership and built-in checks report no handler errors");
    }

    private static void RegistryReentryAndConcurrency()
    {
        var events = new List<string>();
        bool replacementVisible = false;
        bool snapshotVisible = false;
        bool nestedDispatchFound = false;
        MultiplayerPacketDescriptor? replacement = null;
        Multiplayer.RegisterPacket("mod.reentry.outer", "mod.reentry", (payload, context) =>
        {
            events.Add("outer:" + payload[0]);
            replacement = new MultiplayerPacketDescriptor("mod.reentry.outer", "mod.reentry", next =>
            {
                events.Add("inner:" + next[0]);
            });
            Multiplayer.RegisterPacket(replacement);
            replacementVisible = Multiplayer.TryGetPacket("mod.reentry.outer", out var updated) &&
                ReferenceEquals(updated, replacement);
            snapshotVisible = Multiplayer.GetAdapterSnapshot().Packets.Any(item => item.PacketId == "mod.reentry.outer");
            nestedDispatchFound = Multiplayer.DispatchPacket("mod.reentry.outer", new byte[] { 2 }, context);
            events.Add("outer-done");
        });
        True(Multiplayer.DispatchPacket("mod.reentry.outer", new byte[] { 1 }, new MultiplayerPacketContext(3, false)),
            "outer packet dispatch completes");
        True(replacementVisible && snapshotVisible && nestedDispatchFound, "callback sees its own registration");
        SequenceEqual(new[] { "outer:1", "inner:2", "outer-done" }, events, "in-flight dispatch keeps the old descriptor");
        events.Clear();
        True(Multiplayer.DispatchPacket("mod.reentry.outer", new byte[] { 3 }, new MultiplayerPacketContext(3, false)),
            "replacement packet dispatch completes");
        SequenceEqual(new[] { "inner:3" }, events, "replacement handler persists after outer dispatch");

        int nestedCalls = 0;
        bool crossThreadReleased = false;
        Task? reentrantTask = null;
        Multiplayer.RegisterPacket("mod.reentry.threaded", "mod.reentry", (payload, context) =>
        {
            reentrantTask = Task.Run(() =>
            {
                Multiplayer.RegisterPacket("mod.reentry.threaded.inner", "mod.reentry", (Action<byte[]>)(_ => Interlocked.Increment(ref nestedCalls)));
                Multiplayer.RegisterHostRelay("mod.reentry.threaded.relay", "mod.reentry", (Action<byte[]>)(_ => Interlocked.Increment(ref nestedCalls)));
                DspCore.Multiplayer.RegisterModSync(new ModSyncDescriptor("mod.reentry.threaded.sync", "1"));
                DspCore.Multiplayer.RemoveAutoSync("mod.reentry.threaded.sync");
                Multiplayer.DispatchPacket("mod.reentry.threaded.inner", Array.Empty<byte>(), new MultiplayerPacketContext(1, true));
                Multiplayer.DispatchHostRelay("mod.reentry.threaded.relay", null!, null!);
                _ = Multiplayer.GetAdapterSnapshot();
            });
            crossThreadReleased = reentrantTask.Wait(TimeSpan.FromSeconds(5));
        });
        True(Multiplayer.DispatchPacket("mod.reentry.threaded", Array.Empty<byte>(), new MultiplayerPacketContext(1, true)),
            "threaded reentry outer dispatch completes");
        reentrantTask?.Wait(TimeSpan.FromSeconds(5));
        True(crossThreadReleased && reentrantTask != null && reentrantTask.IsCompletedSuccessfully,
            "dispatch invokes handlers outside the registry lock");
        Equal(2, nestedCalls, "cross-thread reentry registers and dispatches nested handlers");
        Equal(0, DspCore.Errors.Reports.Count, "reentry scenarios report no handler errors");

        const int threadCount = 4;
        const int iterations = 250;
        var stressErrors = new ConcurrentQueue<Exception>();
        var stressTasks = new Task[threadCount];
        for (int worker = 0; worker < threadCount; worker++)
        {
            int workerId = worker;
            stressTasks[worker] = Task.Run(() =>
            {
                try
                {
                    for (int i = 0; i < iterations; i++)
                    {
                        string id = "mod.race.shared" + (i % 4);
                        Multiplayer.RegisterPacket(id, "mod.race", (_, _) => { });
                        Multiplayer.RegisterHostRelay(id, "mod.race", _ => { });
                        DspCore.Multiplayer.RegisterPlanetData(new MultiplayerPlanetDataDescriptor(
                            id, "mod.race", _ => Array.Empty<byte>(), (_, _) => { }));
                        Multiplayer.TryGetPacket(id, out _);
                        Multiplayer.TryGetHostRelay(id, out _);
                        _ = Multiplayer.GetAdapterSnapshot();
                        DspCore.Multiplayer.RegisterModSync(new ModSyncDescriptor("mod.race.sync" + (i % 3), "v" + workerId));
                        DspCore.Multiplayer.RemoveAutoSync("mod.race.sync" + (i % 3));
                        Multiplayer.DispatchPacket(id, Array.Empty<byte>(), new MultiplayerPacketContext((ushort)(workerId + 1), false));
                        Multiplayer.DispatchHostRelay(id, null!, null!);
                    }
                }
                catch (Exception ex)
                {
                    stressErrors.Enqueue(ex);
                }
            });
        }

        True(Task.WaitAll(stressTasks, TimeSpan.FromSeconds(30)), "concurrent registry stress completes");
        True(stressErrors.IsEmpty, "concurrent registry stress throws no collection errors");
        Equal(4, DspCore.Multiplayer.GetAll().Count(item => item.PacketId.StartsWith("mod.race.shared", StringComparison.Ordinal)),
            "concurrent registrations keep every shared packet id");
        Equal(4, DspCore.Multiplayer.GetRelays().Count(item => item.PacketId.StartsWith("mod.race.shared", StringComparison.Ordinal)),
            "concurrent registrations keep every shared relay id");

        using var start = new ManualResetEventSlim(false);
        var owners = new[] { "mod.race.a", "mod.race.b", "mod.race.c", "mod.race.d" };
        var winners = new ConcurrentBag<string>();
        var conflicts = new ConcurrentQueue<Exception>();
        var ownershipTasks = owners.Select(owner => Task.Run(() =>
        {
            start.Wait();
            try
            {
                DspCore.Multiplayer.RegisterPacket(new MultiplayerPacketDescriptor("mod.race.owned", owner, _ => { }));
                winners.Add(owner);
            }
            catch (Exception ex)
            {
                conflicts.Enqueue(ex);
            }
        })).ToArray();
        start.Set();
        True(Task.WaitAll(ownershipTasks, TimeSpan.FromSeconds(10)), "concurrent ownership race completes");
        Equal(1, winners.Count, "exactly one owner wins a contested packet id");
        Equal(owners.Length - 1, conflicts.Count, "other owners observe conflicts");
        True(conflicts.All(error => error is InvalidOperationException), "ownership conflicts use InvalidOperationException");
        True(Multiplayer.TryGetPacket("mod.race.owned", out var winner) && winner.OwnerModGuid == winners.Single(),
            "the winning owner remains authoritative after the race");
    }
}
