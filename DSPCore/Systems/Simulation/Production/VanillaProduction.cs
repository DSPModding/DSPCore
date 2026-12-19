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
        var machines = new Dictionary<ERecipeType, List<ItemProto>>();
        var assemblers = new List<ItemProto>();
        foreach (var item in LDB.items?.dataArray ?? Array.Empty<ItemProto>())
        {
            if (item?.prefabDesc is not { } desc || item.ID <= 0) continue;
            if (desc.isAssembler && desc.assemblerSpeed > 0)
            {
                if (!exclusions.Contains((item.ID, null))) assemblers.Add(item);
                Add(desc.assemblerRecipeType, item);
            }
            if (desc.isLab && desc.labAssembleSpeed > 0) Add(ERecipeType.Research, item);
            if (desc.isFractionator) Add(ERecipeType.Fractionate, item);
            if (desc.isPowerExchanger && desc.maxExcEnergy > 0) Add(ERecipeType.Exchange, item);
            if (desc.gammaRayReceiver && desc.powerProductHeat > 0) Add(ERecipeType.PhotonStore, item);
        }

        // Expand each machine type once per production snapshot, before grouping recipes.
        foreach (var type in recipes.Where(r => r != null).Select(r => r.Type).Distinct())
        {
            foreach (var item in assemblers)
            {
                var machine = item.prefabDesc!.assemblerRecipeType;
                if (machine != type && RecipeTypeRuntime.AcceptsByRegisteredMatcher(machine, type)) Add(type, item);
            }
        }
        var custom = GameEnums.GetRecipeTypes().SelectMany(type => (type.RecipeIds ?? Array.Empty<int>())
            .Select(id => (Id: id, Type: type))).ToLookup(pair => pair.Id, pair => pair.Type);
        foreach (var recipe in recipes)
        {
            if (recipe == null || recipe.ID <= 0) continue;
            if (custom.Contains(recipe.ID))
            {
                var types = custom[recipe.ID];
                var allowed = new HashSet<int>();
                var unrestricted = false;
                foreach (var declaration in types)
                {
                    if (declaration.AssemblerItemIds == null || declaration.AssemblerItemIds.Count == 0)
                        unrestricted = true;
                    else
                        allowed.UnionWith(declaration.AssemblerItemIds!);
                }
                var type = (ERecipeType)(types.Last().CustomEnumValue ?? GameEnums.CustomRecipeTypeValue);
                yield return new RecipeProcess(recipe, type, types.Last().Id, assemblers.Where(item =>
                    !exclusions.Contains((item.ID, type)) && (allowed.Contains(item.ID) ||
                        (unrestricted && (type == (ERecipeType)GameEnums.CustomRecipeTypeValue || item.prefabDesc!.assemblerRecipeType == type)) ||
                        RecipeTypeRuntime.AcceptsByRegisteredMatcher(item.prefabDesc!.assemblerRecipeType, type))));
                continue;
            }

            IEnumerable<ItemProto> candidates = machines.TryGetValue(recipe.Type, out var group) ? group : Array.Empty<ItemProto>();
            if (recipe.Type == ERecipeType.PhotonStore)
                candidates = candidates.Where(item => item.prefabDesc!.powerProductId == recipe.Results?.FirstOrDefault());
            if (recipe.Type == ERecipeType.Exchange)
                candidates = candidates.Where(item => MatchesExchange(item.prefabDesc!, recipe));
            yield return new RecipeProcess(recipe, recipe.Type, recipe.Type.ToString(), candidates);
        }

        void Add(ERecipeType type, ItemProto item)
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
