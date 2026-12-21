using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void MultiAmmoTests()
    {
        var game = Stars(3);
        var a = DspCore.Bind("ammo.a", ModKind.Standard);
        var b = DspCore.Bind("ammo.b", ModKind.Standard);
        var rockets = new[] { 8101, 8102, 8103 };
        var draft = a.CreateMegaStructure("hub", "Hub");
        Reject<ArgumentException>(() => draft.Rockets(1, 2, 3, 4, 5, 6, 7));
        Reject<ArgumentException>(() => draft.Sails(1, 1));
        Reject<ArgumentException>(() => draft.Sails(12000));
        Reject<ArgumentNullException>(() => draft.Rockets(null!));
        MegaStructureRuntime.Set(1, "ammo.a:hub", true, true);
        var hub = b.CreateMegaStructure("hub", "Hub").Rockets(8401, 8402).Sails(8201, 8202).ResolveSail(() => 8501).Register();
        draft.Rockets(rockets).Sails(8201, 8202).ResolveSail(() => throw new InvalidOperationException());
        rockets[1] = 0;
        draft.Register();
        Reject<ArgumentException>(() => draft.Register());
        Equal("ammo.b:hub", hub.Key, "second mod qualifies its hub key");
        True(b.AssignMegaStructure(2, hub.Key).Allowed, "second mod owns its local key");
        var sphere = game.dysonSpheres[1];
        var other = game.dysonSpheres[2];
        Equal(8102, sphere.ResolveSiloAmmo(201, 42, 8102), "late registration snapshots candidates");
        Equal(8401, other.ResolveSiloAmmo(301, 42, 8102), "other mod has independent list");
        Equal(8501, other.ResolveEjectorAmmo(301, 42, 8202), "dynamic resolver wins");
        Equal(8202, sphere.ResolveEjectorAmmo(201, 42, 8202), "failed resolver passes to list");
        a.RegisterSiloAmmoOverride("pick", (_, planet, entity) => planet == 201 && entity == 43 ? 8601 : 0);
        b.RegisterSiloAmmoOverride("pick", (_, planet, entity) => planet == 301 && entity == 43 ? 8602 : 0);
        Equal(8601, sphere.ResolveSiloAmmo(201, 43, 8101), "first override retained");
        Equal(8602, other.ResolveSiloAmmo(301, 43, 8401), "second override retained");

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
        int[] foreignNeeds = new int[6];
        int foreignBullet = route.Select(other, 301, 42, 1503, 0, out var foreignOffer);
        foreignNeeds[0] = foreignBullet;
        foreignOffer?.Publish(foreignNeeds, foreignBullet, 0);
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
        Equal(8102, bullet, "belt insertion cannot change a loaded stack before the next tick");
        SequenceEqual(new[] { 8401, 8402, 0, 0, 0, 0 }, foreignNeeds, "same entity id on a second planet retains its own offers");
        Tick(1);
        Equal(8102, bullet, "loaded item never mixes");
        Tick(0);
        Equal(8101, needs[2], "depletion reopens alternatives");
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10000; i++) Tick(0);
        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - start, "steady multi-ammo routing");
        needs[3] = 7778;
        True(a.AssignMegaStructure(1, MegaStructures.VanillaDysonSphereKey).Allowed, "return to ordinary star");
        Equal(0, route.PrepareInsert(201, 42, needs, ref bullet, 0, 8102, 1), "stale primary rejected before next update");
        route.PrepareInsert(201, 42, needs, ref bullet, 0, 8101, 1);
        Equal(8102, bullet, "late insertion cannot claim stale offer");
        Tick(0);
        SequenceEqual(new[] { 7111, 7777, 0, 7778, 0, 0 }, needs, "restore original and preserve external edits");
        Equal(8402, route.PrepareInsert(301, 42, foreignNeeds, ref foreignBullet, 0, 8402, 1), "unassigning the first star leaves the second planet routable");
        Equal(8402, foreignBullet, "second silo accepts its alternate rocket");
        Equal(7123, route.Select(sphere, 201, 99, 7123, 0), "ordinary third party silo unaffected");
        MegaStructureSync.Teardown();
    }
}
