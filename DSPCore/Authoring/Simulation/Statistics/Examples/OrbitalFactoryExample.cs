using DSPCore;

internal static class OrbitalFactoryExample
{
    private const string Owner = "example.orbit";
    private const string Key = Owner + ":orbit.0";
    private static long stored;

    internal static void Register() => VirtualStats.Register(new VirtualStatSourceDescriptor(Key, Owner, 0, "orbit.name")
    {
        ItemIds = new[] { 1101 },
        GetStorageCount = item => item == 1101 ? stored : 0,
        GetReferenceSpeed = item => item == 1101 ? 60 : 0
    });

    internal static void Produced(int count)
    {
        if (!VirtualStats.TryGetFactoryStat(Key, out var stat)) return;
        stored += count;
        stat.productRegister[1101] += count;
    }
}
