using System;
using DSPCore;

internal static class GalaxyLifecycleExample
{
    public static IDisposable Register(ModContext mod, Action<int, long> sample) =>
        mod.OnStarTick((star, time) => sample(star.id, time));
}
