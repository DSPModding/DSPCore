using System;
using System.Collections.Generic;
using System.Linq;
using PhaseAction = DSPCore.ProtoRegistryFacade.ProtoPhaseAction;

namespace DSPCore;

// Keep the original object references across Data, even when registrations replace the LDB arrays.
internal sealed class VanillaMutationAuditor
{
    private static readonly StringComparer ModIds = StringComparer.OrdinalIgnoreCase;
    private readonly DiagnosticRegistry diagnostics;
    private readonly List<Action> snapshots = new();
    private readonly Dictionary<(ProtoKind Kind, int Id, string Field), List<Writer>> writers = new();
    private readonly HashSet<(ProtoKind Kind, int Id, string Field, string First, string Second)> reported = new();
    private readonly Dictionary<int, HashSet<string>> predecessors = new();
    private PhaseAction? current;
    internal readonly Dictionary<(ProtoKind Kind, int Id), HashSet<string>> ModifiedBy = new();

    private readonly record struct Writer(string Owner, CoreDataPhase Phase);

    internal VanillaMutationAuditor(DiagnosticRegistry diagnostics, IEnumerable<ItemProto> items,
        IEnumerable<RecipeProto> recipes, IEnumerable<TechProto> techs, IEnumerable<ProtoRegistrationEntry> registrations)
    {
        this.diagnostics = diagnostics;
        var added = new HashSet<object>(registrations.Select(entry => entry.Proto));
        foreach (var item in items)
        {
            if (item == null || added.Contains(item)) continue;
            int id = item.ID;
            int grid = 0, stack = 0, fuel = 0, sub = 0, build = 0, craft = 0;
            long heat = 0;
            EItemType type = default;
            snapshots.Add(() =>
            {
                const ProtoKind kind = ProtoKind.Item;
                Check(kind, id, nameof(item.GridIndex), ref grid, item.GridIndex);
                Check(kind, id, nameof(item.StackSize), ref stack, item.StackSize);
                Check(kind, id, nameof(item.Type), ref type, item.Type);
                Check(kind, id, nameof(item.FuelType), ref fuel, item.FuelType);
                Check(kind, id, nameof(item.HeatValue), ref heat, item.HeatValue);
                Check(kind, id, nameof(item.SubID), ref sub, item.SubID);
                Check(kind, id, nameof(item.BuildIndex), ref build, item.BuildIndex);
                Check(kind, id, "MainCraft", ref craft, item.maincraft?.ID ?? 0);
            });
        }
        foreach (var recipe in recipes)
        {
            if (recipe == null || added.Contains(recipe)) continue;
            int id = recipe.ID, grid = 0, time = 0;
            ERecipeType type = default;
            int[]? inputs = null, counts = null, results = null, amounts = null;
            bool explicitRecipe = false, handcraft = false;
            snapshots.Add(() =>
            {
                const ProtoKind kind = ProtoKind.Recipe;
                Check(kind, id, nameof(recipe.GridIndex), ref grid, recipe.GridIndex);
                Check(kind, id, nameof(recipe.Type), ref type, recipe.Type);
                Check(kind, id, nameof(recipe.TimeSpend), ref time, recipe.TimeSpend);
                CheckArray(kind, id, nameof(recipe.Items), ref inputs, recipe.Items);
                CheckArray(kind, id, nameof(recipe.ItemCounts), ref counts, recipe.ItemCounts);
                CheckArray(kind, id, nameof(recipe.Results), ref results, recipe.Results);
                CheckArray(kind, id, nameof(recipe.ResultCounts), ref amounts, recipe.ResultCounts);
                Check(kind, id, nameof(recipe.Explicit), ref explicitRecipe, recipe.Explicit);
                Check(kind, id, nameof(recipe.Handcraft), ref handcraft, recipe.Handcraft);
            });
        }
        foreach (var tech in techs)
        {
            if (tech == null || added.Contains(tech)) continue;
            int id = tech.ID;
            int[]? pre = null, inputs = null, points = null, unlocks = null;
            long hash = 0;
            bool hidden = false;
            var position = tech.Position;
            snapshots.Add(() =>
            {
                const ProtoKind kind = ProtoKind.Tech;
                CheckArray(kind, id, nameof(tech.PreTechs), ref pre, tech.PreTechs);
                CheckArray(kind, id, nameof(tech.Items), ref inputs, tech.Items);
                CheckArray(kind, id, nameof(tech.ItemPoints), ref points, tech.ItemPoints);
                Check(kind, id, nameof(tech.HashNeeded), ref hash, tech.HashNeeded);
                CheckArray(kind, id, nameof(tech.UnlockRecipes), ref unlocks, tech.UnlockRecipes);
                Check(kind, id, nameof(tech.Position), ref position, tech.Position);
                Check(kind, id, nameof(tech.IsHiddenTech), ref hidden, tech.IsHiddenTech);
            });
        }
    }

    internal void BeginPhase(IReadOnlyList<PhaseAction> actions)
    {
        // Vanilla preload runs between the two phases. Refresh values without attributing that work to a mod.
        current = null;
        foreach (var snapshot in snapshots) snapshot();
        predecessors.Clear();
        var byOwner = actions.ToLookup(a => a.OwnerModGuid, ModIds);
        var before = actions.SelectMany(a => a.BeforeMods.Select(target => (target, action: a)))
            .ToLookup(edge => edge.target, edge => edge.action, ModIds);
        foreach (var action in actions)
        {
            // Only inherit edges of this callback, never those of an unrelated callback from the same mod.
            var ordered = new HashSet<string>(action.AfterMods, ModIds);
            foreach (var earlier in action.AfterMods.SelectMany(id => byOwner[id]).Concat(before[action.OwnerModGuid]))
            {
                if (!predecessors.TryGetValue(earlier.Order, out var ancestors)) continue;
                ordered.Add(earlier.OwnerModGuid);
                ordered.UnionWith(ancestors);
            }
            predecessors.Add(action.Order, ordered);
        }
    }

    internal void AfterCallback(PhaseAction action)
    {
        current = action;
        foreach (var snapshot in snapshots) snapshot();
    }

    private void Check<T>(ProtoKind kind, int id, string field, ref T previous, T value)
    {
        if (EqualityComparer<T>.Default.Equals(previous, value)) return;
        previous = value;
        if (current != null) Record(kind, id, field, current);
    }

    private void CheckArray(ProtoKind kind, int id, string field, ref int[]? previous, int[]? value)
    {
        if (previous == null && value == null) return;
        if (previous != null && value != null && previous.Length == value.Length)
        {
            int i = 0;
            while (i < value.Length && previous[i] == value[i]) i++;
            if (i == value.Length) return;
            Array.Copy(value, previous, value.Length);
        }
        else previous = (int[]?)value?.Clone();
        if (current != null) Record(kind, id, field, current);
    }

    private void Record(ProtoKind kind, int id, string field, PhaseAction action)
    {
        var key = (kind, id, field);
        if (!writers.TryGetValue(key, out var prior)) writers[key] = prior = new List<Writer>();
        string owner = action.OwnerModGuid;
        if (!ModifiedBy.TryGetValue((kind, id), out var owners)) ModifiedBy[(kind, id)] = owners = new(ModIds);
        owners.Add(owner);
        for (int i = prior.Count - 1; i >= 0; i--)
        {
            var writer = prior[i];
            if (ModIds.Equals(writer.Owner, owner))
            {
                prior.RemoveAt(i);
                continue;
            }
            if (predecessors[action.Order].Contains(writer.Owner) || diagnostics.AreCompatible(writer.Owner, owner)) continue;
            string first = writer.Owner.ToUpperInvariant(), second = owner.ToUpperInvariant();
            if (string.CompareOrdinal(first, second) > 0) (first, second) = (second, first);
            if (reported.Add((kind, id, field, first, second)))
                diagnostics.RecordVanillaMutation(new VanillaMutationConflict(kind, id, field, writer.Owner, writer.Phase, owner, action.Phase));
        }
        prior.Add(new Writer(owner, action.Phase));
    }
}
