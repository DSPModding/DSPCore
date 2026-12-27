using System;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void RecipeTypeAuthoringTests()
    {
        var left = DspCore.Bind("precision.left", ModKind.Standard);
        var right = DspCore.Bind("precision.right", ModKind.Standard);
        var cast = left.RegisterRecipeType("casting");
        var roll = right.RegisterRecipeType("casting");
        Equal(cast, right.GetRecipeType("precision.left:casting"), "qualified category reference");
        False(cast == roll, "equal local names have distinct owners");
        left.RegisterItemType("bars", "Bars", options => options.ItemIds = [1101]);
        right.RegisterItemType("bars", "Bars", options => options.ItemIds = [1102]);
        left.RegisterItemType("metals", "Metals", options => options.CustomEnumValue = 12);
        Reject<System.IO.InvalidDataException>(() => left.ImportContent("""{"format":"dspcore-content","schemaVersion":1,"items":[{"key":"unknown","id":9100,"type":13,"stackSize":50,"gridIndex":0}]}"""));
        var source = ProductionMachine(2303, ERecipeType.Assemble);
        source.Type = EItemType.Production;
        source.StackSize = 50;
        source.IsEntity = source.CanBuild = true;
        source.BuildMode = 1;
        source.ModelIndex = 104;
        source.ModelCount = 1;
        LDB.models.dataArray = [new ModelProto { ID = 104, PrefabPath = "Entities/Prefabs/assembler-mk-1", prefabDesc = source.prefabDesc }];
        LDB.items.dataArray = [source, new ItemProto { ID = 1101 }, new ItemProto { ID = 1102, GridIndex = 1102 }];
        var dedicated = ProductionRecipe(93, ERecipeType.Smelt);
        dedicated.Items = [1102];
        dedicated.Results = [1101];
        left.RegisterRecipeType("legacy", "Legacy", options => { options.CustomEnumValue = 9; options.RecipeIds = [93]; });
        left.ImportContent("""
        {"format":"dspcore-content","schemaVersion":1,
         "items":[{"key":"metal","id":9100,"type":12,"stackSize":50,"gridIndex":0}],
         "recipes":[{"key":"refining","id":9101,"type":9,"seconds":2,"items":[1101],"itemCounts":[1],"results":[9100],"resultCounts":[1]}]}
        """);
        LDB.recipes.dataArray = [ProductionRecipe(91, ERecipeType.Assemble), ProductionRecipe(92, ERecipeType.Smelt), dedicated];
        var tech = new TechProto { ID = 101, UnlockRecipes = [91] };
        LDB.techs.dataArray = [tech];
        left.CreateProtos(data =>
        {
            foreach (var value in new[] { double.NaN, double.PositiveInfinity, 0, -1, 21475 / 60d })
                Reject<ArgumentOutOfRangeException>(() => data.CreateRecipe("left", cast, value, [new(1101)], [new(1102)]));
            Reject<ArgumentException>(() => data.CreateRecipe("left", default(RecipeType), 1, [new(1101)], [new(1102)]));
            False(data.TryGetRecipe("left", out _), "invalid duration and category do not reserve a recipe");
            var machine = data.CloneBuilding("mixed", source.ID).AssemblerRecipeType(ERecipeType.Smelt, cast);
            machine.AssemblerRecipeType(ERecipeType.Smelt, cast);
            Reject<ArgumentException>(() => machine.AssemblerRecipeType(roll, default(RecipeType)));
            data.CloneBuilding("copy", "mixed");
            data.CloneBuilding("plain", "mixed").AssemblerRecipeType(ERecipeType.Assemble);
            data.CreateRecipe("left", cast, 0.125, [new(1101)], [new(1102)]);
            data.CreateRecipe("invalid", cast, 1, [new(1101), new("missing")], [new(1102)]).UnlockByTech(101);
        });
        right.CreateProtos(data => data.CreateRecipe("right", roll, 21474 / 60d, [new(1101)], [new(1102)]).Productive(false).Handcraft(false));
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        var metal = LDB.items.dataArray.Single(i => i.Name == "metal");
        True(GameEnums.TryGetItemTypeId(metal.ID, out var metalType) && metalType == "precision.left:metals", "dedicated item type round trip");
        var refining = LDB.recipes.dataArray.Single(r => r.Name == "refining");
        True(GameEnums.TryGetRecipeType(refining.ID, out var refinement) && refinement.Id == "precision.left:legacy", "dedicated recipe type round trip");
        True(RecipeTypeRuntime.IsCustomRecipe(93), "a dedicated enum slot still represents a custom category");
        Equal((ERecipeType)9, dedicated.Type, "mask generation restores the dedicated extension value");
        True((LDB.items.Select(1101)!.productionMask & 1) != 0, "dedicated smelting category supplies a production source");
        True((LDB.items.Select(1102)!.consumptionMask & 1) != 0, "dedicated smelting category consumes the input");
        True(GameEnums.TryGetItemTypeId(1101, out var firstItem) && firstItem == "precision.left:bars", "shared item marker preserves the first owner");
        True(GameEnums.TryGetItemTypeId(1102, out var secondItem) && secondItem == "precision.right:bars", "shared item marker preserves the second owner");
        var mixed = LDB.items.dataArray.Single(i => i.Name == "mixed");
        var plain = LDB.items.dataArray.Single(i => i.Name == "plain");
        var copy = LDB.items.dataArray.Single(i => i.Name == "copy");
        // The test game's ItemProto.Preload omits the native model-to-item link.
        foreach (var item in new[] { mixed, plain, copy }) item.prefabDesc = LDB.models.Select(item.ModelIndex)!.prefabDesc;
        var a = LDB.recipes.dataArray.Single(r => r.Name == "left");
        var b = LDB.recipes.dataArray.Single(r => r.Name == "right");
        Equal(8, a.TimeSpend, "round half a game tick up");
        Equal(21474, b.TimeSpend, "last duration representable in the execution table");
        True(a.Handcraft && !a.NonProductive && !b.Handcraft && b.NonProductive, "explicit flags override defaults independently");
        Equal(1102, a.GridIndex, "inherit the first product cell");
        False(LDB.recipes.dataArray.Any(recipe => recipe.Name == "invalid"), "missing second ingredient rejects the entire recipe");
        SequenceEqual(new[] { 91 }, tech.UnlockRecipes, "no unlock for the rejected recipe");
        True(GameEnums.TryGetRecipeType(a.ID, out var projected) && projected == cast, "stable category survives projection");
        True(GameEnums.TryGetAssemblerRecipeTypes(mixed.ID, out var types), "mixed categories available");
        SequenceEqual(new RecipeType[] { ERecipeType.Smelt, cast }, types, "first call replaces inherited type and the next de-duplicates");
        True(GameEnums.CanMachineUseRecipe(copy.ID, a.ID), "clone inherits mixed categories");
        True(GameEnums.CanMachineUseRecipe(mixed.ID, 92), "smelting on a mixed machine");
        False(GameEnums.CanMachineUseRecipe(mixed.ID, 91), "replaced original category");
        True(GameEnums.CanMachineUseRecipe(plain.ID, 91), "clone can replace inherited categories");
        False(GameEnums.CanMachineUseRecipe(mixed.ID, b.ID), "second owner does not match by marker");
        False(GameEnums.CanMachineUseRecipe(source.ID, a.ID), "vanilla control rejects custom category");
        var factory = CreateFactory(57, 1, mixed.ID, mixed.ModelIndex);
        var clipboard = new BuildingParameters { type = BuildingType.Assembler, recipeId = a.ID, recipeType = a.Type };
        False(RecipeTypeRuntimePatches.GuardPaste(clipboard, 1, factory, false, out var skipped), "prior Harmony veto is final");
        RecipeTypeRuntime.EndPaste(skipped);
        True(RecipeTypeRuntimePatches.GuardPaste(clipboard, 1, factory, true, out var scope), "approved paste");
        try
        {
            RecipeTypeRuntime.SetCurrentAssembler(new UIAssemblerWindow { factory = factory, assemblerId = 1,
                factorySystem = new FactorySystem { factory = factory, assemblerPool = [default, new AssemblerComponent { id = 1, entityId = 1 }] } });
            True(RecipeTypeRuntime.MatchesPicker(LDB.recipes.Select(92)!, a.Type), "picker must include a native type before filtering by the marker");
            False(RecipeTypeRuntime.MatchesPicker(b, a.Type), "picker hides the other category");
        }
        finally
        {
            RecipeTypeRuntime.ClearCurrentAssembler();
            RecipeTypeRuntime.EndPaste(scope);
        }
        True(Production.GetProcesses().Single(p => p.Category == cast.Id).MachineItemIds.Contains(mixed.ID), "calculator admits the mixed machine");
        False(Production.GetProcesses().Single(p => p.Category == roll.Id).MachineItemIds.Contains(mixed.ID), "calculator excludes the other mod");
        using (left.ExcludeVanillaProductionMachine(mixed.ID, cast))
            False(Production.GetProcesses().Single(p => p.Category == cast.Id).MachineItemIds.Contains(mixed.ID), "typed exclusion follows the category");
    }

    private static void RecipePickerBoundaryTests()
    {
        LDB.items.dataArray = [new ItemProto { ID = 21, GridIndex = 3198 }];
        LDB.recipes.dataArray = [new RecipeProto { ID = 9, GridIndex = 3999 }];
        var grid = PickerTabRouting.MeasureGrid();
        Equal(891, grid.Capacity, "9 by 99 is the largest native grid");
        True(PickerTabRouting.TryResolveRecipeSelection(3999, grid.Columns, out var page, out var slot), "last cell remains selectable");
        Equal((3, 890), (page, slot), "last cell maps to the final backing slot");
        False(PickerTabRouting.ValidSignalIndex(60000, 60001), "invalid encoded signal");
        False(PickerTabRouting.ValidSignalIndex(3999, 3999), "short icon array");
        True(PickerTabRouting.ValidSignalIndex(59999, 60000), "last valid encoded signal");
    }
}
