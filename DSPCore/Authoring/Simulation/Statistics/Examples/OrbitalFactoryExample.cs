using DSPCore;

internal static class OrbitalFactoryExample
{
    private const string Key = "orbit.0";
    private static long stored;

    internal static void Register(ModContext mod)
    {
        var source = mod.CreateVirtualStatSource(Key, 0, "orbit.name") with
        {
            ItemIds = new[] { 1101 },
            GetStorageCount = item => item == 1101 ? stored : 0,
            GetReferenceSpeed = item => item == 1101 ? 60 : 0
        };
        mod.RegisterVirtualStatSource(source);
    }

    internal static void Unregister(ModContext mod) => mod.UnregisterVirtualStatSource(Key);

    internal static void Produced(ModContext mod, int count)
    {
        if (!mod.TryGetVirtualFactoryStat(Key, out var stat)) return;
        stored += count;
        stat.productRegister[1101] += count;
    }
}
