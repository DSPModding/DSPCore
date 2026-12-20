using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void MultiAmmoTests()
    {
        var game = Stars(3);
        var a = new ModContext("ammo.a", ModKind.Standard, "", typeof(Program).Assembly, null);
        var b = new ModContext("ammo.b", ModKind.Standard, "", typeof(Program).Assembly, null);
        var rockets = new[] { 8101, 8102, 8103 };
        var type = new MegaStructureDescriptor("hub", "Hub") { RocketItemIds = rockets, SailItemIds = [8201, 8202] };
        Reject<ArgumentException>(() => a.RegisterMegaStructure(type with { RocketItemIds = [1, 2, 3, 4, 5, 6, 7] }));
        Reject<ArgumentException>(() => a.RegisterMegaStructure(type with { SailItemIds = [1, 1] }));
        Reject<ArgumentException>(() => a.RegisterMegaStructure(type with { SailItemIds = [12000] }));
        Reject<ArgumentException>(() => a.RegisterMegaStructure(type with { RocketItemIds = null! }));
        MegaStructureRuntime.Set(1, "ammo.a:hub", true, true);
        b.RegisterMegaStructure(type with { RocketItemIds = [8401, 8402], ResolveSailItemId = () => 8501 });
        a.RegisterMegaStructure(type with { ResolveSailItemId = () => throw new InvalidOperationException() });
        rockets[1] = 0;
        True(MegaStructures.Assign(2, "ammo.b:hub").Allowed, "second mod owns its local key");
        var sphere = game.dysonSpheres[1];
        var other = game.dysonSpheres[2];
        Equal(8102, MegaStructures.ResolveSiloAmmo(sphere, 201, 42, 8102), "late registration snapshots candidates");
        Equal(8401, MegaStructures.ResolveSiloAmmo(other, 301, 42, 8102), "other mod has independent list");
        Equal(8501, MegaStructures.ResolveEjectorAmmo(other, 301, 42, 8202), "old resolver wins");
        Equal(8202, MegaStructures.ResolveEjectorAmmo(sphere, 201, 42, 8202), "failed resolver passes to list");
        a.RegisterSiloAmmoOverride("pick", (_, planet, entity) => planet == 201 && entity == 43 ? 8601 : 0);
        b.RegisterSiloAmmoOverride("pick", (_, planet, entity) => planet == 301 && entity == 43 ? 8602 : 0);
        Equal(8601, MegaStructures.ResolveSiloAmmo(sphere, 201, 43, 8101), "first override retained");
        Equal(8602, MegaStructures.ResolveSiloAmmo(other, 301, 43, 8401), "second override retained");

        var ejectors = MegaStructureRuntime.Ejectors;
        int sail = ejectors.Select(sphere, 201, 44, 1501, 0, out var sails);
        int[] sailNeeds = [sail, 0, 0, 0, 0, 0];
        sails?.Publish(sailNeeds, sail, 0);
        Equal(8202, ejectors.PrepareInsert(201, 44, sailNeeds, ref sail, 0, 8202, 1), "only alternate sail supplied");
        Equal(8202, sail, "ejector checks and inventory agree");
        ejectors.Select(sphere, 201, 44, sail, 1, out sails);
        sails?.Publish(sailNeeds, sail, 0);
        Equal(8201, sailNeeds[1], "final launch reopens alternatives on the same update");
        ejectors.Forget(201, 44);
        Equal(0, sailNeeds[1], "removal withdraws pending sail demand");

        var route = MegaStructureRuntime.Silos;
        int[] needs = [0, 7777, 0, 0, 0, 0];
        int bullet = 7111;
        void Tick(int count)
        {
            int next = route.Select(sphere, 201, 42, bullet, count, out var offer);
            if (count == 0) bullet = next;
            needs[0] = bullet;
            if (next != bullet) needs[0] = 0;
            offer?.Publish(needs, bullet, count);
        }
        Tick(2);
        Equal(7111, bullet, "old loaded stack drains");
        Equal(0, needs[0], "draining suppresses refill");
        Tick(0);
        SequenceEqual(new[] { 8101, 7777, 8102, 8103, 0, 0 }, needs, "empty silo requests all with external slot");
        route.PrepareInsert(201, 42, needs, ref bullet, 0, 7777, 1);
        Equal(8101, bullet, "external slot does not authorize ammunition");
        Equal(8102, route.PrepareInsert(201, 42, needs, ref bullet, 0, 8102, 1), "alternate rocket passes vanilla demand check");
        Equal(8102, bullet, "only second candidate supplied");
        SequenceEqual(new[] { 8102, 7777, 0, 0, 0, 0 }, needs, "first insertion locks demand");
        route.PrepareInsert(201, 42, needs, ref bullet, 1, 8101, 1);
        Tick(1);
        Equal(8102, bullet, "loaded item never mixes");
        Tick(0);
        Equal(8101, needs[2], "depletion reopens alternatives");
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10000; i++) Tick(0);
        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - start, "steady multi-ammo routing");
        needs[3] = 7778;
        True(MegaStructures.Assign(1, MegaStructures.VanillaDysonSphereKey).Allowed, "return to ordinary star");
        Equal(0, route.PrepareInsert(201, 42, needs, ref bullet, 0, 8102, 1), "stale primary rejected before next update");
        route.PrepareInsert(201, 42, needs, ref bullet, 0, 8101, 1);
        Equal(8102, bullet, "late insertion cannot claim stale offer");
        Tick(0);
        SequenceEqual(new[] { 7111, 7777, 0, 7778, 0, 0 }, needs, "restore original and preserve external edits");
        Equal(7123, route.Select(sphere, 201, 99, 7123, 0), "ordinary third party silo unaffected");
        MegaStructureSync.Teardown();
    }
}
