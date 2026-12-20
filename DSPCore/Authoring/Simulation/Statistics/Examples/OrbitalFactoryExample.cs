using DSPCore;

internal static class OrbitalFactoryExample
{
    private static string sourceKey = string.Empty;
    private static long stored;

    internal static void Register(ModContext mod)
    {
        var source = mod.CreateVirtualStatSource("orbit.0", 0, "orbit.name") with
        {
            ItemIds = new[] { 1101 },
            GetStorageCount = item => item == 1101 ? stored : 0,
            GetReferenceSpeed = item => item == 1101 ? 60 : 0
        };
        mod.RegisterVirtualStatSource(source);
        sourceKey = source.SourceKey;
    }

    internal static void Produced(int count)
    {
        if (!VirtualStats.TryGetFactoryStat(sourceKey, out var stat)) return;
        stored += count;
        stat.productRegister[1101] += count;
    }
}
