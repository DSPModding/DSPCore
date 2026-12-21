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
        mod.RegisterGalaxySystem<ExampleGalaxySystem>("sample-galaxy");
        mod.RegisterStarSystem<ExampleStarSystem>("sample-star");
    }

    public static bool IsReady(GalaxyData galaxy, StarData star) =>
        galaxy.TryGetGalaxySystem<ExampleGalaxySystem>("sample-galaxy", out _) &&
        star.TryGetStarSystem<ExampleStarSystem>("sample-star", out _);
}
