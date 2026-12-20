using DSPCore;

internal static class CombatEventsExample
{
    private static int defeats;

    internal static void Register(ModContext mod) => mod.RegisterCombatHooks(beforeZeroHp: Record);
    internal static void Unregister(ModContext mod) => mod.RemoveCombatHooks();

    private static bool Record(ref CombatStat stat, GameData game, SkillSystem skills)
    {
        System.Threading.Interlocked.Increment(ref defeats);
        return true;
    }
}
