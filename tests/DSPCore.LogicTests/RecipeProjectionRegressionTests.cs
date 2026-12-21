using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void RecipeProjectionRegressions()
    {
        RecipeProjectionRuntime.ResetForTests();
        var previousRecipes = LDB.recipes.dataArray;
        var previousItems = LDB.items.dataArray;
        var previousZh = Localization.isZHCN;
        var previousLanguage = Localization.CurrentLanguageLCID;
        try
        {
            var smelt = new RecipeProto { ID = 8801, Type = ERecipeType.Smelt };
            var assemble = new RecipeProto { ID = 8810, Type = ERecipeType.Assemble };
            var restricted = new RecipeProto { ID = 8820, Type = ERecipeType.Assemble };
            var mk1 = new ItemProto { ID = 8830, prefabDesc = new PrefabDesc { isAssembler = true, assemblerRecipeType = ERecipeType.Assemble } };
            var mk2 = new ItemProto { ID = 8831, prefabDesc = new PrefabDesc { isAssembler = true, assemblerRecipeType = ERecipeType.Assemble } };
            LDB.recipes.dataArray = new[] { smelt, assemble, restricted };
            LDB.items.dataArray = new[] { mk1, mk2 };

            var mod = DspCore.Bind("logic.recipe-projection", ModKind.Standard);
            mod.RegisterRecipeType("logic.recipe-projection.smelt", "Custom Smelt", options => options.RecipeIds = [smelt.ID]);
            mod.RegisterRecipeType("logic.recipe-projection.restricted", "Restricted", options =>
            {
                options.RecipeIds = [restricted.ID];
                options.AssemblerItemIds = [mk2.ID];
                options.CustomEnumValue = 9;
            });

            RecipeProjectionRuntime.Rebuild();
            RecipeTypeRuntime.Apply();
            Equal((ERecipeType)GameEnums.CustomRecipeTypeValue, smelt.Type, "custom smelt recipe is projected");
            Equal((ERecipeType)9, restricted.Type, "restricted custom recipe type is projected");
            Equal(ERecipeType.Smelt, RecipeProjectionRuntime.GetEffectiveRecipeType(smelt.ID, smelt.Type), "custom smelt keeps base Smelt type");
            Equal(ERecipeType.Assemble, RecipeProjectionRuntime.GetEffectiveRecipeType(restricted.ID, restricted.Type), "custom assemble keeps base Assemble type");
            Equal(100, RecipeProjectionRuntime.ProductLimit(smelt.ID, smelt.Type, 3), "custom smelt keeps 100 product cap");

            var products = new[] { 300 };
            var counts = new[] { 1 };
            var produced = new[] { 20 };
            var register = new int[400];
            True(
                RecipeProjectionRuntime.TryProduceProductsForRecipe(
                    smelt.ID, smelt.Type, 0, products, counts, produced, register),
                "custom smelt continues at 20 instead of stopping at the default 19x cap");
            Equal(21, produced[0], "custom smelt produced count");
            Equal(1, register[300], "custom smelt production stat");

            RecipeProjectionRuntime.Rebuild();
            Equal(ERecipeType.Smelt, RecipeProjectionRuntime.GetEffectiveRecipeType(smelt.ID, smelt.Type), "later Rebuild preserves custom smelt base type");
            smelt.ID = 8802;
            RecipeProjectionRuntime.Rebuild();
            Equal(ERecipeType.Smelt, RecipeProjectionRuntime.GetEffectiveRecipeType(8802, smelt.Type), "remapped recipe id carries base type");
            Equal(100, RecipeProjectionRuntime.ProductLimit(8802, smelt.Type, 1), "remapped custom smelt cap");

            var restrictedParameters = new BuildingParameters
            {
                type = BuildingType.Assembler,
                recipeId = restricted.ID,
                recipeType = restricted.Type,
                parameters = new[] { 1 }
            };
            var mk1Factory = CreateRecipeTestFactory(planetId: 71, entityId: 1, protoId: mk1.ID);
            var mk2Factory = CreateRecipeTestFactory(planetId: 71, entityId: 1, protoId: mk2.ID);
            False(RecipeTypeRuntimePatches.BeforePasteToFactoryObjectRecipe(ref restrictedParameters, 1, mk1Factory),
                "direct paste without prior preview must reject an incompatible machine");
            foreach (var (factory, eligible) in new[] { (mk1Factory, false), (mk2Factory, true), (mk1Factory, false) })
            {
                Equal(eligible, RecipeTypeRuntimePatches.BeforeCanPasteToFactoryObjectRecipe(ref restrictedParameters, 1, factory),
                    "preview checks machine on current factory despite reused planet and entity IDs");
                Equal(eligible, RecipeTypeRuntimePatches.BeforePasteToFactoryObjectRecipe(ref restrictedParameters, 1, factory),
                    "paste checks same eligibility before inventory can be cleared");
                Equal(restricted.ID, restrictedParameters.recipeId, "preview and paste preserve clipboard recipe");
                Equal(restricted.Type, restrictedParameters.recipeType, "clipboard retains custom type");
                SequenceEqual(new[] { 1 }, restrictedParameters.parameters, "clipboard payload remains reusable");
            }

            var clearParameters = restrictedParameters;
            clearParameters.recipeId = 0;
            True(
                RecipeTypeRuntimePatches.BeforePasteToFactoryObjectRecipe(ref clearParameters, 1, mk1Factory),
                "clearing an assembler recipe remains pasteable on any machine");
            restrictedParameters.recipeId = assemble.ID;
            restrictedParameters.recipeType = assemble.Type;
            True(
                RecipeTypeRuntimePatches.BeforePasteToFactoryObjectRecipe(ref restrictedParameters, 1, mk1Factory),
                "unrestricted recipe paste remains allowed");

            var extraProducts = new[] { 200, 201 };
            var extraCounts = new[] { 1, 2 };
            var extraProduced = new[] { 10, 0 };
            var extraRegister = new int[300];
            True(
                RecipeProjectionRuntime.TryProduceExtraProducts(
                    assemble.ID,
                    assemble.Type,
                    RecipeOverflowMasks.FirstProduct,
                    extraProducts,
                    extraCounts,
                    extraProduced,
                    extraRegister),
                "overflow extra cycle is handled");
            Equal(10, extraProduced[0], "full overflow product is not incremented by extra cycle");
            Equal(0, extraRegister[200], "full overflow product is not recorded by extra cycle");
            Equal(2, extraProduced[1], "other product still gets extra output");
            Equal(2, extraRegister[201], "other product extra output is recorded");

            True(
                RecipeProjectionRuntime.TryProduceProductsForRecipe(
                    assemble.ID,
                    assemble.Type,
                    RecipeOverflowMasks.FirstProduct,
                    extraProducts,
                    extraCounts,
                    extraProduced,
                    extraRegister),
                "normal cycle runs after skipped extra output");
            Equal(10, extraProduced[0], "normal cycle keeps full product count without deleting stock");
            Equal(0, extraRegister[200], "production statistics do not count deleted overflow stock");
            Equal(4, extraProduced[1], "normal cycle still produces other product");
            Equal(4, extraRegister[201], "normal cycle records only its own output");

            extraProduced = new[] { 10, 19 };
            extraRegister = new int[300];
            True(
                RecipeProjectionRuntime.TryProduceExtraProducts(
                    assemble.ID,
                    assemble.Type,
                    RecipeOverflowMasks.FirstProduct,
                    extraProducts,
                    extraCounts,
                    extraProduced,
                    extraRegister),
                "extra cycle handles mixed allowed and blocked products");
            Equal(19 + 2, extraProduced[1], "blocked product keeps vanilla extra output");
            Equal(2, extraRegister[201], "blocked product extra output stays counted");
            False(
                RecipeProjectionRuntime.TryProduceProductsForRecipe(
                    assemble.ID,
                    assemble.Type,
                    RecipeOverflowMasks.FirstProduct,
                    extraProducts,
                    extraCounts,
                    extraProduced,
                    extraRegister),
                "normal cycle stops on blocked full product");
            Equal(19 + 2, extraProduced[1], "blocked product stock is not clamped");
            Equal(2, extraRegister[201], "blocked product statistics match stock");

            var singleProducts = new[] { 301 };
            var singleCounts = new[] { 1 };
            var singleProduced = new[] { 100 };
            var singleRegister = new int[400];
            True(
                RecipeProjectionRuntime.TryProduceExtraProducts(
                    8802,
                    smelt.Type,
                    RecipeOverflowMasks.All,
                    singleProducts,
                    singleCounts,
                    singleProduced,
                    singleRegister),
                "single product overflow extra cycle is handled");
            Equal(100, singleProduced[0], "full single overflow product skips extra output");
            Equal(0, singleRegister[301], "full single overflow product skips production stats");

            var untouched = new[] { 1 };
            var untouchedRegister = new int[10];
            False(
                RecipeProjectionRuntime.TryProduceExtraProducts(
                    assemble.ID,
                    assemble.Type,
                    0,
                    new[] { 2 },
                    new[] { 1 },
                    untouched,
                    untouchedRegister),
                "extra cycle stays vanilla when overflow is disabled");
            Equal(1, untouched[0], "vanilla extra cycle leaves produced untouched");
            Equal(0, untouchedRegister[2], "vanilla extra cycle leaves stats untouched");

            smelt.SetPowerFactor(3).SetOverflowMask(RecipeOverflowMasks.All);
            RecipeProjectionRuntime.Rebuild();
            Localization.isZHCN = true;
            var zh = RecipeProjectionRuntime.ResolveRecipeDescription(smelt, "base");
            Contains(zh, "此配方允许所有产物溢出运行", "Chinese overflow hint follows language");
            Contains(zh, "额外功率：900 kW", "Chinese power hint follows language");
            Localization.isZHCN = false;
            Localization.CurrentLanguageLCID = Localization.LCID_ENUS;
            var en = RecipeProjectionRuntime.ResolveRecipeDescription(smelt, "base");
            Contains(en, "This recipe allows all products to overflow.", "English overflow hint follows language");
            Contains(en, "Extra power: 900 kW", "English power hint follows language");

            True(
                RecipeProjectionRuntime.TryComputeRequiredEnergy(8802, true, 10000, 500, 270000, out var energy),
                "absolute extra power applies while enabled");
            Equal((10000L * 3 / 2 + 270000L) * 1500 / 1000, energy, "absolute extra power energy formula");
            Equal(10000L * 3 / 2 * 1500 / 100 * 6, RecipeProjectionRuntime.ComputeExtraPowerWatts(8802, 10000, 500), "absolute extra power watts");

            smelt.SetPowerFactor(1).SetOverflowMask(0);
            RecipeProjectionRuntime.Rebuild();
            Equal("base", RecipeProjectionRuntime.ResolveRecipeDescription(smelt, "base"), "disabled recipe drops hints in both languages");
            False(
                RecipeProjectionRuntime.TryComputeRequiredEnergy(8802, true, 10000, 500, 270000, out _),
                "disabled recipe returns to vanilla power");
            Equal(0L, RecipeProjectionRuntime.ComputeExtraPowerWatts(8802, 10000, 500), "disabled recipe has no extra watts");
            Equal(ERecipeType.Smelt, RecipeProjectionRuntime.GetEffectiveRecipeType(8802, smelt.Type), "disable Rebuild keeps base type");
            Equal(100, RecipeProjectionRuntime.ProductLimit(8802, smelt.Type, 1), "disable Rebuild keeps custom smelt cap");
        }
        finally
        {
            Localization.isZHCN = previousZh;
            Localization.CurrentLanguageLCID = previousLanguage;
            LDB.recipes.dataArray = previousRecipes;
            LDB.items.dataArray = previousItems;
            RecipeProjectionRuntime.ResetForTests();
        }
    }

    private static PlanetFactory CreateRecipeTestFactory(int planetId, int entityId, int protoId)
    {
        var factory = new PlanetFactory
        {
            planet = new PlanetData { id = planetId },
            entityPool = new EntityData[Math.Max(entityId + 1, 4)]
        };
        factory.planet.factory = factory;
        factory.entityPool[entityId] = new EntityData { id = entityId, protoId = protoId };
        return factory;
    }
}
