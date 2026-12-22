using System;
using DSPCore;

internal static class ConflictGovernanceExample
{
    internal static void Register(BepInEx.BaseUnityPlugin plugin)
    {
        var mod = DspCore.Bind(plugin)
            .Exclusive(ExclusiveDomain.TechTreeOverhaul, "Rebuilds research prerequisites")
            .CompatibleWith(ExclusiveDomain.TechTreeOverhaul, "example.research.partner");
        mod.DataUpdates(data =>
        {
            var recipe = data.GetRecipe(1);
            if (recipe != null) recipe.TimeSpend = Math.Max(1, recipe.TimeSpend / 2);
        }, o => o.After("example.recipe.balance"));
    }

    internal static void Describe(Action<string> log) => log(Errors.BuildDiagnosticText());
}
