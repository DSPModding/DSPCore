using DSPCore;

internal sealed class ExampleGalaxySystem : CoreGalaxySystem
{
    public override void Update(long time)
    {
        GalaxyData? galaxy = Galaxy;
    }
}

internal static class GalaxyLifecycleExample
{
    public static void Register(ModContext mod)
    {
        mod.GalaxySystem<ExampleGalaxySystem>(
            systemId: "com.example.galaxy");
    }
}
