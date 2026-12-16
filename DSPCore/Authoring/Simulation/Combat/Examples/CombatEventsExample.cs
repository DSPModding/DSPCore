using DSPCore;

internal static class CombatEventsExample
{
    private const string Owner = "com.example.encounters";
    private static int defeats;

    internal static void Register() => CombatHooks.Register(new CombatHooks(Owner) { BeforeZeroHp = Record });
    internal static void Unregister() => CombatHooks.Remove(Owner);

    private static bool Record(ref CombatStat stat, GameData game, SkillSystem skills)
    {
        System.Threading.Interlocked.Increment(ref defeats);
        return true;
    }
}
