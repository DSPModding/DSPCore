using System;
using DSPCore;

internal static class PlanetSystemExample
{
    public static IDisposable Register(ModContext mod, Action<int, long> sample) =>
        mod.OnFactoryTick((factory, time, active) => sample(factory.planet.id, time));
}
