using System;
using System.IO;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void RecipeCategoryTests()
    {
        var a = DspCore.Bind("casting.a", ModKind.Standard);
        var b = DspCore.Bind("casting.b", ModKind.Standard);
        var marker = (ERecipeType)GameEnums.CustomRecipeTypeValue;
        LDB.items.dataArray = [ProductionMachine(701, marker), ProductionMachine(702, marker), ProductionMachine(703, ERecipeType.Assemble)];
        LDB.recipes.dataArray = [ProductionRecipe(901, ERecipeType.Assemble), ProductionRecipe(902, ERecipeType.Assemble), ProductionRecipe(903, ERecipeType.Assemble)];
        a.RegisterRecipeType("casting", "A", o => { o.RecipeIds = [901]; o.AssemblerItemIds = [701]; });
        b.RegisterRecipeType("casting", "B", o => { o.RecipeIds = [902]; o.AssemblerItemIds = [702]; });
        RecipeTypeRuntime.Apply();
        var factory = CreateFactory(71, 1, 701, 0);
        factory.prebuildPool = [default, new PrebuildData { id = 1, protoId = 702 }];
        var source = new BuildingParameters { type = BuildingType.Assembler, recipeId = 901, recipeType = marker, parameters = [8, 9] };
        True(RecipeTypeRuntime.CanPasteRecipe(source, 1, factory), "entity belongs to the first mod");
        False(RecipeTypeRuntime.CanPasteRecipe(source, -1, factory), "same entity index on a prebuild belongs to the second mod");
        False(RecipeTypeRuntime.CanPasteRecipe(source, int.MinValue, factory), "invalid negative object ID never indexes the pool");
        False(GameEnums.CanMachineTypeUseRecipeType(marker, marker), "a shared projection is insufficient evidence of membership");
        False(GameEnums.CanMachineTypeUseRecipeType(ERecipeType.None, ERecipeType.None), "missing category is not a recipe");
        False(RecipeTypeRuntime.CanAssemblerUseRecipe(1, 9999, factory), "unknown recipe is not clear");
        source.recipeId = 0;
        True(RecipeTypeRuntime.CanPasteRecipe(source, -1, factory), "clear the recipe without an identity");
        var match = (Func<ERecipeType, ERecipeType, bool>)Delegate.CreateDelegate(typeof(Func<ERecipeType, ERecipeType, bool>),
            typeof(RecipeTypeRuntime).GetMethod("PasteMachineFirst", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!);
        foreach (int target in new[] { 1, -1 })
        {
            True(RecipeTypeRuntimePatches.GuardPaste(source, target, factory, true, out var scope), "vanilla decides empty recipe compatibility");
            try
            {
                False(match(ERecipeType.Assemble, ERecipeType.Smelt), "empty furnace cannot overwrite assembler settings");
                True(match(ERecipeType.Smelt, ERecipeType.Smelt), "matching empty furnace remains valid");
            }
            finally { RecipeTypeRuntime.EndPaste(scope); }
        }
        True(RecipeTypeRuntimePatches.BeforeApplyPrebuild(factory, 1, 0, true, out var empty), "empty prebuild keeps vanilla checks");
        try { False(match(ERecipeType.Assemble, ERecipeType.Smelt), "empty prebuild cannot bypass the target type"); }
        finally { RecipeTypeRuntime.EndPaste(empty); }
        SequenceEqual(new[] { 8, 9 }, source.parameters, "veto leaves the clipboard reusable");
        factory.entityPool[1].protoId = 703;
        True(RecipeTypeRuntime.CanAssemblerUseRecipe(1, 903, factory), "unmodified vanilla assembly remains available");
        False(RecipeTypeRuntime.CanAssemblerUseRecipe(1, 901, factory), "same base recipe type cannot bypass custom membership");
    }

    private static void RecipeContentFileTests()
    {
        var mod = DspCore.Bind("category.file", ModKind.Standard);
        LDB.items.dataArray = [new ItemProto { ID = 1101, GridIndex = 1101 }, new ItemProto { ID = 1102, GridIndex = 1102 }];
        const string json = """
        {"format":"dspcore-content","schemaVersion":1,
         "items":[{"id":8100,"key":"belt","type":5,"stackSize":10,"gridIndex":0,"prefabPath":"Entities/Prefabs/belt","iconPath":"belt.png","iconTag":"belt"}],
         "recipes":[{"id":8200,"key":"make","type":4,"timeSpend":120,"items":[1101],"itemCounts":[1],"results":[1102],"resultCounts":[2],"iconTag":"geAr2"}]}
        """;
        Reject<InvalidDataException>(() => mod.ImportContent(json.Replace("\"timeSpend\":120,", "")));
        Reject<InvalidDataException>(() => mod.ImportContent(json.Replace(":120,", ":21475,")));
        Reject<InvalidDataException>(() => mod.ImportContent(json.Replace("geAr2", "bad-tag")));
        Reject<InvalidDataException>(() => mod.ImportContent(json.Replace("\"type\":4", "\"type\":260")));
        var local = mod.RegisterTab("line", "Local");
        var external = DspCore.Bind("category.peer", ModKind.Standard).RegisterTab("line", "External");
        mod.ImportContent(json);
        mod.ImportContent("""
            {"format":"dspcore-content","schemaVersion":1,"tabs":[{"slot":7,"id":"line"},{"slot":8,"id":"category.peer:line"}],
             "items":[{"id":1102,"gridIndex":8102},{"id":8300,"key":"part","type":2,"gridIndex":7101,"stackSize":10,"iconTag":"part","iconPath":"part.png"}]}
            """);
        mod.ImportContent("""
            {"format":"dspcore-content","schemaVersion":1,"tabs":[{"slot":3,"id":"missing:line"}],
             "items":[{"id":1101,"gridIndex":1202}]}
            """);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataFinalFixes);
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        Equal(1101, LDB.items.Select(1101)!.GridIndex, "a failed file must not run its updates");
        Equal(external.GridIndex(1, 2), LDB.items.Select(1102)!.GridIndex, "qualified tab belongs to the referenced owner");
        Equal(local.GridIndex(1, 1), LDB.items.dataArray.Single(item => item.Name == "part").GridIndex, "a file-local tab cannot resolve to a peer");
        Equal(EItemType.Logistics, LDB.items.dataArray.Single(item => item.Name == "belt").Type, "building item type survives import");
        var recipe = LDB.recipes.dataArray.Single(r => r.Name == "make");
        Equal("geAr2", recipe.IconTag, "file tag overrides the product tag");
        True(recipe.Handcraft && !recipe.NonProductive, "new file recipes permit handcraft and productivity");
    }
}
