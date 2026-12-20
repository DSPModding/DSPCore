using DSPCore;

internal sealed class ExampleGalaxySystem : CoreGalaxySystem
{
    public override void Update(long time)
    {
        GalaxyData? galaxy = Galaxy;
    }
}

internal sealed class ExampleStarSystem : CoreStarSystem { }

internal static class GalaxyLifecycleExample
{
    public static void Register(ModContext mod)
    {
        mod.GalaxySystem<ExampleGalaxySystem>("com.example.galaxy");
        mod.StarSystem<ExampleStarSystem>("com.example.star");
    }

    public static bool IsReady(GalaxyData galaxy, StarData star) =>
        GalaxySystems.TryGetGalaxy<ExampleGalaxySystem>(galaxy, "com.example.galaxy", out _) &&
        GalaxySystems.TryGetStar<ExampleStarSystem>(star, "com.example.star", out _);
}
