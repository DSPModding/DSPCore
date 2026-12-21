using DSPCore;

internal static class CombatEventsExample
{
    private static int defeats;

    private static System.IDisposable? hooks;

    internal static void Register(ModContext mod) => hooks = mod.RegisterCombatHooks(h => h.BeforeZeroHp = Record);
    internal static void Unregister() => hooks?.Dispose();

    private static bool Record(ref CombatStat stat, GameData game, SkillSystem skills)
    {
        System.Threading.Interlocked.Increment(ref defeats);
        return true;
    }
}
