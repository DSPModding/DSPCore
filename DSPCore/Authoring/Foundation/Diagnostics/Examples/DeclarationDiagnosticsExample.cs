using DSPCore;

internal static class DeclarationDiagnosticsExample
{
    public static ProfilerSampleHandle Register(ModContext mod) => mod.RegisterProfilerEntry("tick", "Factory update");

    public static void UpdateFactory(PlanetFactory factory, ProfilerSampleHandle tick)
    {
        using var scope = tick.Sample();
        UpdateMachines(factory);
    }

    private static void UpdateMachines(PlanetFactory factory) { /* Mod simulation */ }

    public static void CheckAuthorRules(ModContext mod)
    {
        // DSPCore runs built-in checks at startup. Authors can add mod-specific checks
        // to the same diagnostic stream when the rule is not visible from DSPCore registries.
        bool recipeHasMachine = false;
        if (!recipeHasMachine)
        {
            mod.Warn(
                code: "example.recipe.unreachable",
                message: "Recipe is registered but no machine can craft it.",
                subject: "recipe=9554");
        }
    }
}
