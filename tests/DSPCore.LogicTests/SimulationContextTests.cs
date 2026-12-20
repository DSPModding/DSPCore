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
            var source = a.CreateVirtualStatSource("orbit", 0, "orbit.name") with { IncludeTraffic = true };
            Reject<ArgumentException>(() => b.RegisterVirtualStatSource(source));
            a.RegisterVirtualStatSource(source);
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

            a.Save(_ => { }, _ => { });
            b.Save(_ => { }, _ => { });
            True(a.RemoveSave() && !a.RemoveSave(), "only the first removal succeeds");
            True(Saves.GetAll().Any(x => x.ModGuid == b.Guid), "the second mod keeps its save handler");

            a.GalaxySystem<LookupGalaxySystem>("galaxy");
            b.StarSystem("star", _ => new LookupStarSystem());
            var star = new StarData { id = 1 };
            var galaxy = new GalaxyData { stars = [star] };
            False(GalaxySystems.TryGetGalaxy<LookupGalaxySystem>(galaxy, "galaxy", out _), "lookup does not create systems");
            GalaxyLifecycleRuntime.EnsureGalaxy(galaxy);
            True(GalaxySystems.TryGetGalaxy<LookupGalaxySystem>(galaxy, "galaxy", out var g) && ReferenceEquals(g.Galaxy, galaxy), "galaxy context");
            True(GalaxySystems.TryGetStar<LookupStarSystem>(star, "star", out var s) && ReferenceEquals(s.Star, star), "star context");
            False(GalaxySystems.TryGetStar<OtherStarSystem>(star, "star", out _), "type mismatch");
            False(GalaxySystems.TryGetGalaxy<LookupGalaxySystem>(galaxy, null!, out _), "missing ID");
            var nextStar = new StarData { id = star.id };
            GalaxyLifecycleRuntime.EnsureGalaxy(new GalaxyData { stars = [nextStar] });
            False(GalaxySystems.TryGetStar<LookupStarSystem>(star, "star", out _), "stale star with reused ID");
            False(GalaxySystems.TryGetGalaxy<LookupGalaxySystem>(galaxy, "galaxy", out _), "previous galaxy");
            True(GalaxySystems.TryGetStar<LookupStarSystem>(nextStar, "star", out _), "current star still resolves");
            GalaxyLifecycleRuntime.ClearAllState();
            False(GalaxySystems.TryGetStar<LookupStarSystem>(nextStar, "star", out _), "teardown clears lookup");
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
