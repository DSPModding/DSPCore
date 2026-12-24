using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private sealed class LookupGalaxySystem : CoreGalaxySystem { }
    private sealed class LookupStarSystem : CoreStarSystem { }
    private sealed class OtherStarSystem : CoreStarSystem { }

    private static void SimulationContextTests()
    {
        DspCore.ResetForTests();
        var a = DspCore.Bind("sim.lookup.a", ModKind.Standard);
        var b = DspCore.Bind("sim.lookup.a:branch", ModKind.Standard);
        var stats = AttachStats();
        try
        {
            int[] products = [1101];
            Reject<InvalidOperationException>(() => a.RegisterVirtualStatSource("orbit", 0, "orbit.name",
                _ => throw new InvalidOperationException()));
            a.RegisterVirtualStatSource("orbit", 0, "orbit.name", options =>
            {
                options.IncludeTraffic = true;
                options.ItemIds = products;
            });
            products[0] = 1102;
            var source = VirtualStats.GetAll().Single(x => x.OwnerModGuid == a.Guid);
            Equal(1101, source.ItemIds!.Single(), "registration snapshots the list of products");
            Reject<ArgumentException>(() => a.RegisterVirtualStatSource("orbit", 0, "duplicate"));
            b.RegisterVirtualStatSource("orbit", 0, "orbit.name");
            True(a.TryGetVirtualFactoryStat("orbit", out var first), "first mod has a factory");
            True(b.TryGetVirtualFactoryStat("orbit", out var second) && !ReferenceEquals(first, second), "separate histories");
            True(a.TryGetVirtualTrafficStat("orbit", out var traffic), "first mod enabled traffic");
            False(b.TryGetVirtualTrafficStat("orbit", out _), "traffic is opt-in per source");
            False(a.UnregisterVirtualStatSource("branch:orbit"), "shared GUID prefixes cannot bypass ownership");
            False(b.UnregisterVirtualStatSource(source.SourceKey), "a foreign key cannot remove the other mod's source");
            True(a.UnregisterVirtualStatSource("orbit") && first.Freed && traffic.Freed, "removed histories released");
            False(a.UnregisterVirtualStatSource("orbit"), "repeated removal is a no-op");
            True(b.TryGetVirtualFactoryStat("orbit", out var moved) && ReferenceEquals(second, moved), "other source survived compaction");

            a.Save.Register(_ => { }, _ => { });
            b.Save.Register(_ => { }, _ => { });
            True(a.Save.Remove() && !a.Save.Remove(), "only the first removal succeeds");
            True(Saves.GetAll().Any(x => x.ModGuid == b.Guid), "the second mod keeps its save handler");

            a.RegisterGalaxySystem<LookupGalaxySystem>("galaxy");
            b.RegisterStarSystem("star", _ => new LookupStarSystem());
            var star = new StarData { id = 1 };
            var galaxy = new GalaxyData { stars = [star] };
            False(galaxy.TryGetGalaxySystem<LookupGalaxySystem>("galaxy", out _), "lookup does not create systems");
            GalaxyLifecycleRuntime.EnsureGalaxy(galaxy);
            True(galaxy.TryGetGalaxySystem<LookupGalaxySystem>("galaxy", out var g) && ReferenceEquals(g.Galaxy, galaxy), "galaxy context");
            True(star.TryGetStarSystem<LookupStarSystem>("star", out var s) && ReferenceEquals(s.Star, star), "star context");
            False(star.TryGetStarSystem<OtherStarSystem>("star", out _), "type mismatch");
            False(galaxy.TryGetGalaxySystem<LookupGalaxySystem>(null!, out _), "missing ID");
            GalaxyLifecycleRuntime.EnsureGalaxy(galaxy);
            True(star.TryGetStarSystem<LookupStarSystem>("star", out var retained) && ReferenceEquals(s, retained), "repeat ensure keeps live history");
            var nextStar = new StarData { id = star.id };
            var nextGalaxy = new GalaxyData { stars = [nextStar] };
            False(nextStar.TryGetStarSystem<LookupStarSystem>("star", out _), "unattached object cannot borrow the current star by id");
            GalaxyLifecycleRuntime.EnsureGalaxy(nextGalaxy);
            False(star.TryGetStarSystem<LookupStarSystem>("star", out _), "stale star with reused ID");
            False(galaxy.TryGetGalaxySystem<LookupGalaxySystem>("galaxy", out _), "previous galaxy");
            True(nextStar.TryGetStarSystem<LookupStarSystem>("star", out var replacement) && !ReferenceEquals(s, replacement)
                && ReferenceEquals(nextStar, replacement.Star), "reused id binds to the new star and a fresh system");
            True(nextGalaxy.TryGetGalaxySystem<LookupGalaxySystem>("galaxy", out var next) && !ReferenceEquals(g, next), "galaxy owner changes with the star");
            GalaxyLifecycleRuntime.ClearAllState();
            False(nextStar.TryGetStarSystem<LookupStarSystem>("star", out _), "teardown clears lookup");
        }
        finally
        {
            a.UnregisterVirtualStatSource("orbit");
            b.UnregisterVirtualStatSource("orbit");
            VirtualStatsRuntime.Detach(stats);
            DspCore.ResetForTests();
        }
    }
}
