using System;
using System.IO;
using DSPCore;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static class BuilderDeclarationBoundaryTests
{
    internal static void Run()
    {
        ValidateItemBuilder();
        ValidateRecipeBuilder();
        ValidateTechBuilder();
        ValidateBuilderNullConversions();
        ValidateFixedDeclarations();
        ValidateStableBuildingValidationBeforeAllocation();
        ValidatePendingVirtualIconPaths();
    }

    private static void ValidateItemBuilder()
    {
        var item = new ItemProto { ID = 1201 };
        var builder = new ItemProtoBuilder("mod.builder.item", "stack-item", item);
        Throws<ArgumentOutOfRangeException>(() => builder.StackSize(0), "stackSize");
        Throws<ArgumentOutOfRangeException>(() => builder.StackSize(-5), "stackSize");
        Equal(0, item.StackSize, "invalid stack sizes leave the proto unchanged");
        Equal(21, builder.StackSize(21).Proto.StackSize, "valid stack size still applies");

        Throws<ArgumentOutOfRangeException>(() => builder.UnlockLike(0), "sourceItemId");
        Throws<ArgumentOutOfRangeException>(() => builder.UnlockLike(-2), "sourceItemId");
        Equal(0, item.UnlockKey, "invalid unlock source leaves the proto unchanged");
        Equal(42, builder.UnlockLike(42).Proto.UnlockKey, "valid unlock source applies");
        Equal(-1, builder.UnlockAlways().Proto.UnlockKey, "unlock always remains valid");
        Equal(0, builder.UnlockByRecipe().Proto.UnlockKey, "unlock by recipe remains valid");
    }

    private static void ValidateRecipeBuilder()
    {
        var recipe = new RecipeProto { ID = 1202 };
        var builder = new RecipeProtoBuilder("mod.builder.recipe", "make-item", recipe);
        Throws<ArgumentOutOfRangeException>(() => builder.Input(0, 1), "itemId");
        Throws<ArgumentOutOfRangeException>(() => builder.Input(1, 0), "count");
        Throws<ArgumentException>(() => builder.Input(" ", 1), "itemKeyOrQualifiedKey");
        Throws<ArgumentOutOfRangeException>(() => builder.Output(-1, 1), "itemId");
        Throws<ArgumentOutOfRangeException>(() => builder.Output(1, -2), "count");
        Throws<ArgumentException>(() => builder.Output("", 1), "itemKeyOrQualifiedKey");
        True(recipe.Items.Length == 0 && recipe.Results.Length == 0, "invalid recipe inputs and outputs do not mutate the proto");

        builder.Input(1, 2).Input(3, 4).Output(4, 5);
        SequenceEqual(new[] { 1, 3 }, recipe.Items, "valid recipe inputs still apply");
        SequenceEqual(new[] { 2, 4 }, recipe.ItemCounts, "valid recipe counts still apply");
        Equal(4, recipe.Results![0], "valid integer output is inserted");
        Equal(5, recipe.ResultCounts![0], "valid output count is inserted");
    }

    private static void ValidateTechBuilder()
    {
        var tech = new TechProto { ID = 1203 };
        var builder = new TechProtoBuilder("mod.builder.tech", "tech", tech);
        Throws<ArgumentOutOfRangeException>(() => builder.CostItem(0, 1), "itemId");
        Throws<ArgumentOutOfRangeException>(() => builder.CostItem(1, 0), "itemPoints");
        Throws<ArgumentException>(() => builder.CostItem(" ", 1), "itemKeyOrQualifiedKey");
        Throws<ArgumentOutOfRangeException>(() => builder.Matrix(0, 1), "itemId");
        Throws<ArgumentOutOfRangeException>(() => builder.Matrix(1, -3), "itemPoints");
        Throws<ArgumentOutOfRangeException>(() => builder.PreTech(0), "techId");
        Throws<ArgumentException>(() => builder.PreTech(""), "techKeyOrQualifiedKey");
        Throws<ArgumentOutOfRangeException>(() => builder.PreTechImplicit(0), "techId");
        Throws<ArgumentOutOfRangeException>(() => builder.PreItem(0), "itemId");
        Throws<ArgumentOutOfRangeException>(() => builder.UnlockRecipe(0), "recipeId");
        True(tech.Items.Length == 0 && tech.ItemPoints.Length == 0 && tech.PreTechs.Length == 0, "invalid tech references and costs do not mutate the proto");

        builder.CostItem(10, 30).Matrix(11, 5).PreTech(100).UnlockRecipe(200);
        SequenceEqual(new[] { 10, 11 }, tech.Items, "valid tech costs still apply");
        SequenceEqual(new[] { 30, 5 }, tech.ItemPoints, "valid tech points still apply");
        SequenceEqual(new[] { 100 }, tech.PreTechs, "valid tech prerequisite still applies");
        SequenceEqual(new[] { 200 }, tech.UnlockRecipes, "valid unlocked recipe still applies");
    }

    private static void ValidateBuilderNullConversions()
    {
        True((ItemProto)(ItemProtoBuilder)null! == null, "null item builder converts to null proto");
        True((RecipeProto)(RecipeProtoBuilder)null! == null, "null recipe builder converts to null proto");
        True((TechProto)(TechProtoBuilder)null! == null, "null tech builder converts to null proto");
    }

    private static void ValidateFixedDeclarations()
    {
        var data = new ProtoPhaseContext("mod.fixed.boundaries", CoreDataPhase.Data, DspCore.ProtoRegistration);
        var registryCount = DspCore.ProtoRegistration.GetAll().Count;
        Throws<ArgumentNullException>(
            () => FixedProtoExtensions.AddItem(null!, 1301, "name", "desc", "icon", 0, 1, EItemType.Material, default, default),
            "data");
        Throws<ArgumentOutOfRangeException>(
            () => data.AddItem(1301, "name", "desc", "icon", 0, 0, EItemType.Material, default, default),
            "stackSize");
        Throws<ArgumentOutOfRangeException>(
            () => data.AddItem(1301, "name", "desc", "icon", 0, -4, EItemType.Material, default, default),
            "stackSize");
        Equal(registryCount, DspCore.ProtoRegistration.GetAll().Count, "invalid AddItem calls leave the registry unchanged");

        var building = new ItemProto { ID = 1302 };
        Throws<ArgumentNullException>(
            () => FixedProtoExtensions.AddBuildingModel(null!, building, 302, "prefab", new[] { 1 }),
            "data");
        Throws<ArgumentNullException>(
            () => data.AddBuildingModel(null!, 302, "prefab", new[] { 1 }),
            "item");
        Throws<ArgumentException>(
            () => data.AddBuildingModel(building, 302, " ", new[] { 1 }),
            "prefabPath");
        Throws<ArgumentNullException>(
            () => data.AddBuildingModel(building, 302, "prefab", null!),
            "descFields");
        Equal(registryCount, DspCore.ProtoRegistration.GetAll().Count, "invalid AddBuildingModel calls leave the registry unchanged");
        Equal(0, building.ModelIndex, "invalid AddBuildingModel calls leave the target unchanged");

        Throws<ArgumentNullException>(
            () => FixedProtoExtensions.AddRecipe(null!, 1303, ERecipeType.Assemble, 60, new[] { 1 }, new[] { 1 }, new[] { 2 }, new[] { 1 }, "", 0, "name"),
            "data");
        Throws<ArgumentNullException>(
            () => data.AddRecipe(1303, ERecipeType.Assemble, 60, null!, new[] { 1 }, new[] { 2 }, new[] { 1 }, "", 0, "name"),
            "inputs");
        Throws<ArgumentNullException>(
            () => data.AddRecipe(1303, ERecipeType.Assemble, 60, new[] { 1 }, null!, new[] { 2 }, new[] { 1 }, "", 0, "name"),
            "counts");
        Throws<ArgumentNullException>(
            () => data.AddRecipe(1303, ERecipeType.Assemble, 60, new[] { 1 }, new[] { 1 }, null!, new[] { 1 }, "", 0, "name"),
            "outputs");
        Throws<ArgumentNullException>(
            () => data.AddRecipe(1303, ERecipeType.Assemble, 60, new[] { 1 }, new[] { 1 }, new[] { 2 }, null!, "", 0, "name"),
            "amounts");
        Throws<ArgumentException>(
            () => data.AddRecipe(1303, ERecipeType.Assemble, 60, Array.Empty<int>(), Array.Empty<int>(), new[] { 2 }, new[] { 1 }, "", 0, "name"));
        Throws<ArgumentException>(
            () => data.AddRecipe(1303, ERecipeType.Assemble, 60, new[] { 1 }, new[] { 1 }, Array.Empty<int>(), Array.Empty<int>(), "", 0, "name"));
        Throws<ArgumentException>(
            () => data.AddRecipe(1303, ERecipeType.Assemble, 60, new[] { 1 }, new[] { 1, 2 }, new[] { 2 }, new[] { 1 }, "", 0, "name"));
        Throws<ArgumentException>(
            () => data.AddRecipe(1303, ERecipeType.Assemble, 60, new[] { 1 }, new[] { 1 }, new[] { 2 }, new[] { 1, 2 }, "", 0, "name"));
        Throws<ArgumentException>(
            () => data.AddRecipe(1303, ERecipeType.Assemble, 0, new[] { 1 }, new[] { 1 }, new[] { 2 }, new[] { 1 }, "", 0, "name"));
        Throws<ArgumentOutOfRangeException>(
            () => data.AddRecipe(1303, ERecipeType.Assemble, 60, new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 1 }, "", 0, "name"),
            "inputs");
        Throws<ArgumentOutOfRangeException>(
            () => data.AddRecipe(1303, ERecipeType.Assemble, 60, new[] { 1 }, new[] { 0 }, new[] { 2 }, new[] { 1 }, "", 0, "name"),
            "counts");
        Throws<ArgumentOutOfRangeException>(
            () => data.AddRecipe(1303, ERecipeType.Assemble, 60, new[] { 1 }, new[] { 1 }, new[] { 0 }, new[] { 1 }, "", 0, "name"),
            "outputs");
        Throws<ArgumentOutOfRangeException>(
            () => data.AddRecipe(1303, ERecipeType.Assemble, 60, new[] { 1 }, new[] { 1 }, new[] { 2 }, new[] { 0 }, "", 0, "name"),
            "amounts");
        Equal(registryCount, DspCore.ProtoRegistration.GetAll().Count, "invalid AddRecipe calls leave the registry unchanged");

        var inputs = new[] { 1 };
        var counts = new[] { 2 };
        var outputs = new[] { 3 };
        var amounts = new[] { 4 };
        var recipe = data.AddRecipe(1304, ERecipeType.Assemble, 60, inputs, counts, outputs, amounts, "desc", 0, "name");
        inputs[0] = 90;
        counts[0] = 90;
        outputs[0] = 90;
        amounts[0] = 90;
        SequenceEqual(new[] { 1 }, recipe.Items, "AddRecipe copies the input array");
        SequenceEqual(new[] { 2 }, recipe.ItemCounts, "AddRecipe copies the counts array");
        SequenceEqual(new[] { 3 }, recipe.Results, "AddRecipe copies the output array");
        SequenceEqual(new[] { 4 }, recipe.ResultCounts, "AddRecipe copies the amounts array");

        registryCount = DspCore.ProtoRegistration.GetAll().Count;
        Throws<ArgumentNullException>(
            () => FixedProtoExtensions.AddTech(null!, 1305, "n", "d", "c", "i", Array.Empty<int>(), new[] { 6001 }, new[] { 1 }, 1, Array.Empty<int>(), default),
            "data");
        Throws<ArgumentNullException>(
            () => data.AddTech(1305, "n", "d", "c", "i", null!, new[] { 6001 }, new[] { 1 }, 1, Array.Empty<int>(), default),
            "prerequisites");
        Throws<ArgumentNullException>(
            () => data.AddTech(1305, "n", "d", "c", "i", Array.Empty<int>(), null!, new[] { 1 }, 1, Array.Empty<int>(), default),
            "items");
        Throws<ArgumentNullException>(
            () => data.AddTech(1305, "n", "d", "c", "i", Array.Empty<int>(), new[] { 6001 }, null!, 1, Array.Empty<int>(), default),
            "points");
        Throws<ArgumentNullException>(
            () => data.AddTech(1305, "n", "d", "c", "i", Array.Empty<int>(), new[] { 6001 }, new[] { 1 }, 1, null!, default),
            "recipes");
        Throws<ArgumentException>(
            () => data.AddTech(1305, "n", "d", "c", "i", Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), 1, Array.Empty<int>(), default));
        Throws<ArgumentException>(
            () => data.AddTech(1305, "n", "d", "c", "i", Array.Empty<int>(), new[] { 6001, 6002 }, new[] { 1 }, 1, Array.Empty<int>(), default));
        Throws<ArgumentOutOfRangeException>(
            () => data.AddTech(1305, "n", "d", "c", "i", Array.Empty<int>(), new[] { 6001 }, new[] { 1 }, -1, Array.Empty<int>(), default),
            "hashes");
        Throws<ArgumentOutOfRangeException>(
            () => data.AddTech(1305, "n", "d", "c", "i", Array.Empty<int>(), new[] { 0 }, new[] { 1 }, 1, Array.Empty<int>(), default),
            "items");
        Throws<ArgumentOutOfRangeException>(
            () => data.AddTech(1305, "n", "d", "c", "i", Array.Empty<int>(), new[] { 6001 }, new[] { 0 }, 1, Array.Empty<int>(), default),
            "points");
        Throws<ArgumentOutOfRangeException>(
            () => data.AddTech(1305, "n", "d", "c", "i", new[] { 0 }, new[] { 6001 }, new[] { 1 }, 1, Array.Empty<int>(), default),
            "prerequisites");
        Throws<ArgumentOutOfRangeException>(
            () => data.AddTech(1305, "n", "d", "c", "i", Array.Empty<int>(), new[] { 6001 }, new[] { 1 }, 1, new[] { 0 }, default),
            "recipes");
        Equal(registryCount, DspCore.ProtoRegistration.GetAll().Count, "invalid AddTech calls leave the registry unchanged");

        var prerequisites = new[] { 1101 };
        var items = new[] { 6001 };
        var points = new[] { 10 };
        var recipes = new[] { 1201 };
        var tech = data.AddTech(1306, "n", "d", "c", "i", prerequisites, items, points, 0, recipes, default);
        prerequisites[0] = 90;
        items[0] = 90;
        points[0] = 90;
        recipes[0] = 90;
        SequenceEqual(new[] { 1101 }, tech.PreTechs, "AddTech copies the prerequisite array");
        SequenceEqual(new[] { 6001 }, tech.Items, "AddTech copies the item array");
        SequenceEqual(new[] { 10 }, tech.ItemPoints, "AddTech copies the points array");
        SequenceEqual(new[] { 1201 }, tech.UnlockRecipes, "AddTech copies the recipe array");
        Equal(0L, tech.HashNeeded, "zero hash cost remains valid");
        True(tech.IsLabTech, "valid matrix item still marks the tech as a lab tech");
    }

    private static void ValidateStableBuildingValidationBeforeAllocation()
    {
        var data = new ProtoPhaseContext("mod.stable.boundaries", CoreDataPhase.Data, DspCore.ProtoRegistration);
        var registryCount = DspCore.ProtoRegistration.GetAll().Count;
        var target = new ItemProto { ID = 1401 };
        Throws<ArgumentNullException>(
            () => data.AddBuildingModel(null!, "blocked-model", "prefab", new[] { 1 }),
            "item");
        Throws<ArgumentException>(
            () => data.AddBuildingModel(target, "blocked-model-blank", " ", new[] { 1 }),
            "prefabPath");
        Throws<ArgumentNullException>(
            () => data.AddBuildingModel(target, "blocked-model-null-fields", "prefab", null!),
            "descFields");
        Equal(registryCount, DspCore.ProtoRegistration.GetAll().Count, "failed stable building validation allocates no model");
        Equal(0, target.ModelIndex, "failed stable building validation leaves the item unchanged");

        var model = data.AddBuildingModel(target, "blocked-model", "prefab", new[] { 1 }, 4);
        True(model.ID > 0, "stable model receives an ID after validation");
        Equal(model.ID, target.ModelIndex, "stable building still binds the allocated model");
        Equal(4, target.BuildIndex, "stable building still applies the build index");
    }

    private static void ValidatePendingVirtualIconPaths()
    {
        VirtualIconRegistry.ResetForTests();
        var root = Path.Combine(Path.GetTempPath(), "dspcore-builder-icon-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            const string owner = "mod.builder.icons";
            const string resourcePrefix = "Fixture.Icons.";
            const string firstPrefix = "Assets/pending-builder/";
            const string secondPrefix = "Assets/pending-builder-other/";
            var firstPath = firstPrefix + "sample";
            var secondPath = secondPrefix + "sample";
            var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "DSPCore.IconFixture.dll");
            var pack = ModResources.Pack(owner, root, typeof(BuilderDeclarationBoundaryTests).Assembly);
            pack.Root(owner, owner);

            var item = new ItemProto { ID = 1501 };
            var recipe = new RecipeProto { ID = 1502 };
            var tech = new TechProto { ID = 1503 };
            var otherItem = new ItemProto { ID = 1504 };
            new ItemProtoBuilder(owner, "pending-item", item).Icon(firstPath);
            new RecipeProtoBuilder(owner, "pending-recipe", recipe).Icon(firstPath);
            new TechProtoBuilder(owner, "pending-tech", tech).Icon(firstPath);
            new ItemProtoBuilder(owner, "pending-other-item", otherItem).Icon(secondPath);
            True(item.IconPath.Length == 0 && recipe.IconPath.Length == 0 && tech.IconPath.Length == 0 && otherItem.IconPath.Length == 0,
                "virtual icon paths stay pending before mount");

            pack.MountResourceAssembly(fixturePath, resourcePrefix, firstPrefix);
            Equal(firstPath, item.IconPath, "mounting the virtual icon writes the pending item icon path");
            Equal(firstPath, recipe.IconPath, "mounting the virtual icon writes the pending recipe icon path");
            Equal(firstPath, tech.IconPath, "mounting the virtual icon writes the pending tech icon path");
            Equal(0, otherItem.IconPath.Length, "unrelated pending icon paths remain untouched");

            pack.MountResourceAssembly(fixturePath, resourcePrefix, secondPrefix);
            Equal(secondPath, otherItem.IconPath, "later mount applies the remaining pending icon path");
        }
        finally
        {
            VirtualIconRegistry.ResetForTests();
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!Equals(expected, actual))
        {
            throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
        }
    }

    private static void True(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static void SequenceEqual<T>(System.Collections.Generic.IEnumerable<T> expected, System.Collections.Generic.IEnumerable<T>? actual, string message)
    {
        if (actual == null)
        {
            throw new InvalidOperationException($"{message}: expected values, got null");
        }

        var expectedList = new System.Collections.Generic.List<T>(expected);
        var actualList = new System.Collections.Generic.List<T>(actual);
        if (expectedList.Count != actualList.Count)
        {
            throw new InvalidOperationException($"{message}: expected {expectedList.Count} values, got {actualList.Count}");
        }

        for (var i = 0; i < expectedList.Count; i++)
        {
            if (!Equals(expectedList[i], actualList[i]))
            {
                throw new InvalidOperationException($"{message}: expected {expectedList[i]} at {i}, got {actualList[i]}");
            }
        }
    }

    private static T Throws<T>(Action action, string? paramName = null) where T : Exception
    {
        try
        {
            action();
        }
        catch (T ex)
        {
            if (paramName != null)
            {
                var actual = ex is ArgumentException argument ? argument.ParamName : null;
                if (actual != paramName)
                {
                    throw new InvalidOperationException($"Expected parameter '{paramName}' on {typeof(T).Name}, got '{actual}'.");
                }
            }

            return ex;
        }

        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }
}
