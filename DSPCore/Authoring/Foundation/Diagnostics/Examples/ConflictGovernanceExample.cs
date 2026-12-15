using System;
using DSPCore;

internal static class ConflictGovernanceExample
{
    internal static void Register(ModContext mod)
    {
        mod.ClaimExclusiveDomain(ExclusiveDomains.TechTreeOverhaul, "Rebuilds research prerequisites");
        mod.DeclareDomainCompatibleWith(ExclusiveDomains.TechTreeOverhaul, "example.research.partner");
        mod.DataUpdates(data =>
        {
            var recipe = data.FindRecipe(1);
            if (recipe != null) recipe.TimeSpend = Math.Max(1, recipe.TimeSpend / 2);
        }, after: new[] { "example.recipe.balance" });
    }

    internal static void Describe(Action<string> log)
    {
        foreach (var pair in Diagnostics.GetExclusiveDomainConflicts())
            log($"{pair.DomainId} | {pair.First.OwnerModGuid} | {pair.Second.OwnerModGuid}");
        foreach (var write in Diagnostics.GetVanillaMutationConflicts())
            log($"{write.ProtoKind} {write.ProtoId}.{write.FieldName} | {write.FirstModGuid} -> {write.SecondModGuid}");
        foreach (var patch in Diagnostics.GetHarmonyPatchCollisions())
            log($"{patch.TargetMethod} | {string.Join(", ", patch.Owners)} | ordered={patch.IsOrdered}");
    }
}
