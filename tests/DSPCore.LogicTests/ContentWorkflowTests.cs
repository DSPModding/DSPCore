using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ContentWorkflow()
    {
        var iron = new ItemProto { ID = 1101, Name = "Iron", GridIndex = 1101, prefabDesc = PrefabDesc.none };
        LDB.items.dataArray = [iron, new ItemProto { ID = 6001 }, new ItemProto { ID = 6002 }];
        var mod = DspCore.Bind("precision", ModKind.Standard);
        mod.CreateProtos(data =>
        {
            var plate = data.CreateItem("plate", EItemType.Material, 100, "plate.png", "plate", 1801);
            var core = data.CreateItem("core", EItemType.Material, 100, "core.png", "core", 1802);
            var machine = data.CreateBuilding("machine", "Entities/Prefabs/assembler-mk-1", 50, "machine.png", "asm", 2801);
            data.CreateBuilding("grown-tower", "Entities/Prefabs/fractionator", 30, "tower.png", "pyt", 2802);
            var a = data.CreateRecipe("plate", ERecipeType.Assemble, 1, [new(1101, 2)], [new(plate)]);
            var b = data.CreateRecipe("core", ERecipeType.Assemble, 2, [new(plate, 2)], [new(core)]);
            var c = data.CreateRecipe("machine", ERecipeType.Assemble, 1, [new(core, 2)], [new(machine, 5)]).Productive(false);
            var costs = new[] { new ItemAmount(6001, 200), new ItemAmount(6002, 100) };
            var cost = ResearchCost.Seconds(300, costs);
            costs[0] = default;
            data.CreateTech("precision", cost).Page(TechPage.Technology).Position(45, -12)
                .UnlockRecipe(a.Id).UnlockRecipe(b.Id).UnlockRecipe(c.Id);
        });
        foreach (var phase in new[] { CoreDataPhase.Data, CoreDataPhase.DataUpdates, CoreDataPhase.DataFinalFixes })
            ProtoRegistrationRuntime.ApplyPhase(phase);
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        var tech = LDB.techs.dataArray.Single();
        // FE 2.2.14 electromagnetic ticket uses 18,000 hashes and 40 points for 200 blue matrices.
        Equal(18000L, tech.HashNeeded, "five minutes at base speed");
        SequenceEqual(new[] { 6001, 6002 }, tech.Items, "both matrix types survive projection");
        SequenceEqual(new[] { 40, 20 }, tech.ItemPoints, "points per hash, not total cubes");
        Equal(7, LDB.items.dataArray.Length, "both buildings are already items");
        Equal(3, LDB.recipes.dataArray.Length, "only explicitly crafted products have recipes");
        var tower = LDB.items.dataArray.Single(i => i.Name == "grown-tower");
        False(LDB.recipes.dataArray.Any(r => r.Results.Contains(tower.ID)), "cultivation does not invent a crafting recipe");
        Equal(3, tech.UnlockRecipes.Distinct().Count(), "a single technology unlocks all three recipes");
        int previous = 1101;
        foreach (var name in new[] { "plate", "core", "machine" })
        {
            var product = LDB.items.dataArray.Single(x => x.Name == name);
            var recipe = LDB.recipes.dataArray.Single(x => x.Results.Single() == product.ID);
            True(tech.UnlockRecipes.Contains(recipe.ID), "unlock must reference the recipe ID");
            SequenceEqual(new[] { previous }, recipe.Items, "each stage consumes the previous product");
            Equal(2, recipe.ItemCounts.Single(), "input quantity");
            Equal(name == "machine" ? 5 : 1, recipe.ResultCounts.Single(), "tower batch yield");
            Equal(product.GridIndex, recipe.GridIndex, "same picker cell");
            Equal(product.IconTag, recipe.IconTag, "same text icon");
            Equal("", recipe.IconPath, "vanilla must select the product sprite");
            previous = product.ID;
        }
        var machineModel = LDB.items.dataArray.Single(i => i.Name == "machine").ModelIndex;
        True(machineModel != tower.ModelIndex, "independent buildings have distinct models");
        SequenceEqual(new[] { machineModel, tower.ModelIndex }.OrderBy(id => id), LDB.models.dataArray.Select(m => m.ID).OrderBy(id => id), "one model for each building");
        Equal(1101, iron.GridIndex, "unrelated vanilla item did not move");
    }

    private static void InvalidContent()
    {
        var data = DspCore.Bind("bad", ModKind.Standard).TestPhase();
        foreach (string tag in new[] { "", "1234567", "a-b", "é", "铜", "x;" })
        {
            Reject<ArgumentException>(() => data.CreateItem("chip", EItemType.Material, 100, "chip.png", tag, 1801));
            var recipe = new RecipeProto { IconTag = "keep" };
            Reject<ArgumentException>(() => recipe.SetIconTag(tag));
            Equal("keep", recipe.IconTag, "rejected rename preserves existing tag");
        }
        Reject<ArgumentException>(() => data.CreateRecipe("chip", ERecipeType.Assemble, 1, [], [new(1101)]));
        Reject<ArgumentException>(() => data.CreateRecipe("chip", ERecipeType.Assemble, 1, [new(1101)], [default]));
        Reject<ArgumentException>(() => data.CreateTech("chip", ResearchCost.Seconds(7, new ItemAmount(6001, 1))));
        Reject<ArgumentOutOfRangeException>(() => ResearchCost.Hash(long.MaxValue, new ItemAmount(6001, 2)));
        Reject<ArgumentOutOfRangeException>(() => data.CreateBuilding("chip", "machine", 0, "icon", "aB0123", 2801));
        Equal(0, DspCore.ProtoRegistration.GetAll().Count, "reject before registering any partial declaration");
        False(data.TryGetItemId("chip", out _), "no item reservation");
        False(data.TryGetModelId("chip", out _), "no model reservation");
        True(data.CreateItem("chip", EItemType.Material, 100, "chip.png", "aB0123", 1801).Id > 0, "valid retry after rejected declarations");
    }
}
