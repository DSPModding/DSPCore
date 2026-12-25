using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

internal static class VanillaProduction
{
    internal static IEnumerable<IProductionProcess> GetProcesses()
    {
        var recipes = LDB.recipes?.dataArray;
        if (recipes == null || recipes.Length == 0) yield break;

        var exclusions = DspCore.Production.SnapshotVanillaMachineExclusions();
        var machines = new Dictionary<RecipeType, List<ItemProto>>();
        var assemblers = new List<ItemProto>();
        foreach (var item in LDB.items?.dataArray ?? Array.Empty<ItemProto>())
        {
            if (item?.prefabDesc is not { } desc || item.ID <= 0) continue;
            if (desc.isAssembler && desc.assemblerSpeed > 0)
            {
                if (!exclusions.Contains((item.ID, null))) assemblers.Add(item);
            }
            if (desc.isLab && desc.labAssembleSpeed > 0) Add(ERecipeType.Research, item);
            if (desc.isFractionator) Add(ERecipeType.Fractionate, item);
            if (desc.isPowerExchanger && desc.maxExcEnergy > 0) Add(ERecipeType.Exchange, item);
            if (desc.gammaRayReceiver && desc.powerProductHeat > 0) Add(ERecipeType.PhotonStore, item);
        }

        var byCategory = new Dictionary<RecipeType, List<ItemProto>>();
        foreach (var recipe in recipes)
        {
            if (recipe == null || !RecipeTypeRuntime.TryResolveRecipeType(recipe.ID, out var type)) continue;
            bool overrides = RecipeTypeRuntime.HasLegacyMachineOverrides(recipe.ID);
            if (overrides || !byCategory.TryGetValue(type, out var group))
            {
                group = machines.TryGetValue(type, out var special) ? new List<ItemProto>(special) : new List<ItemProto>();
                foreach (var item in assemblers)
                    if (!exclusions.Contains((item.ID, type)) && RecipeTypeRuntime.CanMachineUseRecipe(item.ID, recipe.ID) && special?.Contains(item) != true)
                        group.Add(item);
                // Legacy machine lists can differ even for two recipes with the same final category.
                if (!overrides) byCategory.Add(type, group);
            }
            IEnumerable<ItemProto> candidates = group;
            if (type.Native == ERecipeType.PhotonStore)
                candidates = candidates.Where(item => item.prefabDesc!.powerProductId == recipe.Results?.FirstOrDefault());
            if (type.Native == ERecipeType.Exchange)
                candidates = candidates.Where(item => MatchesExchange(item.prefabDesc!, recipe));
            yield return new RecipeProcess(recipe, recipe.Type, type.Id ?? recipe.Type.ToString(), candidates);
        }

        void Add(RecipeType type, ItemProto item)
        {
            if (exclusions.Contains((item.ID, null)) || exclusions.Contains((item.ID, type))) return;
            if (!machines.TryGetValue(type, out var list)) machines[type] = list = new List<ItemProto>();
            list.Add(item);
        }
    }

    private static bool MatchesExchange(PrefabDesc desc, RecipeProto recipe)
    {
        var input = recipe.Items?.FirstOrDefault();
        var output = recipe.Results?.FirstOrDefault();
        return (input == desc.emptyId && output == desc.fullId) || (input == desc.fullId && output == desc.emptyId);
    }
}
