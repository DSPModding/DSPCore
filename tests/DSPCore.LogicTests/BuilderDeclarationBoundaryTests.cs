using System;
using System.IO;
using System.Linq;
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
        ValidateBuilderConversions();
        ValidateHiddenItems();
        ValidateSignalAndTutorialIdentity();
        ValidateEmbeddedIcons();
        ValidateStableClones();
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
        Equal(-2, builder.UnlockByEnemyDrop().Proto.UnlockKey, "enemy drop unlock");
        Equal(43, builder.UnlockKey(43).Proto.UnlockKey, "raw unlock key");
        Equal(5, builder.PreTechOverride(5).Proto.PreTechOverride, "tech override");
        Throws<ArgumentOutOfRangeException>(() => builder.PreTechOverride(-1), "techId");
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

        True(builder.Productive(false).Proto.NonProductive, "disabling productivity sets the vanilla flag");
        True(!recipe.SetProductive().NonProductive, "default productivity clears the vanilla flag");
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
        Throws<ArgumentOutOfRangeException>(() => builder.Matrix(1, 0), "points");
        Throws<ArgumentException>(() => builder.Matrix(" ", 1), "itemKeyOrQualifiedKey");
        Throws<ArgumentOutOfRangeException>(() => builder.Matrix(0, 1), "itemId");
        Throws<ArgumentOutOfRangeException>(() => builder.Matrix(1, -3), "points");
        Throws<ArgumentOutOfRangeException>(() => builder.PreTech(0), "techId");
        Throws<ArgumentException>(() => builder.PreTech(""), "techKeyOrQualifiedKey");
        Throws<ArgumentOutOfRangeException>(() => builder.PreTechImplicit(0), "techId");
        Throws<ArgumentOutOfRangeException>(() => builder.PreItem(0), "itemId");
        Throws<ArgumentOutOfRangeException>(() => builder.UnlockRecipe(0), "recipeId");
        True(tech.Items.Length == 0 && tech.ItemPoints.Length == 0 && tech.PreTechs.Length == 0, "invalid tech references and costs do not mutate the proto");

        int[] rewards = { 1 }, counts = { 3 };
        builder.GrantItems(rewards, counts).PropertyOverrideItems(rewards, counts);
        rewards[0] = counts[0] = 99;
        Equal(1, tech.AddItems[0], "reward IDs are copied");
        Equal(3, tech.PropertyItemCounts[0], "override counts are copied");
        Throws<ArgumentException>(() => builder.GrantItems(rewards, Array.Empty<int>()), "counts");
        Equal(3, tech.AddItemCounts[0], "invalid rewards preserve previous values");
        builder.Matrix(10, 30).Matrix(11, 5).PreTech(100).UnlockRecipe(200);
        SequenceEqual(new[] { 10, 11 }, tech.Items, "valid tech costs still apply");
        SequenceEqual(new[] { 30, 5 }, tech.ItemPoints, "valid tech points still apply");
        SequenceEqual(new[] { 100 }, tech.PreTechs, "valid tech prerequisite still applies");
        SequenceEqual(new[] { 200 }, tech.UnlockRecipes, "valid unlocked recipe still applies");
    }

    private static void ValidateBuilderConversions()
    {
        var data = DspCore.Bind("builder.conversion", ModKind.Standard).TestPhase();
        var part = data.CreateHiddenItem("part", EItemType.Material, 20);
        var make = data.CreateRecipe("make", ERecipeType.Assemble, 1, [new(1101)], [new(part)]);
        var research = data.CreateTech("research", ResearchCost.Hash(7200, new ItemAmount(6001, 10)));
        var count = DspCore.ProtoRegistration.GetAll().Count;
        ItemProto item = part;
        RecipeProto recipe = make;
        TechProto tech = research;
        True(ReferenceEquals(item, data.GetItem("part")), "converted item is the registered instance");
        True(ReferenceEquals(recipe, data.GetRecipe("make")), "converted recipe is the registered instance");
        True(ReferenceEquals(tech, data.GetTech("research")), "converted tech is the registered instance");
        Equal(count, DspCore.ProtoRegistration.GetAll().Count, "conversion never registers another proto");
        Equal(7200L, tech.HashNeeded, "research cost supplies total hashes");
        Equal(10, tech.ItemPoints.Single(), "research cost supplies points per hash");
        ItemProtoBuilder? missingItem = null;
        RecipeProtoBuilder? missingRecipe = null;
        TechProtoBuilder? missingTech = null;
        ItemProto? noItem = missingItem!;
        RecipeProto? noRecipe = missingRecipe!;
        TechProto? noTech = missingTech!;
        True(noItem == null && noRecipe == null && noTech == null, "null builders convert to null");
        foreach (var type in new[] { typeof(ItemProtoBuilder), typeof(RecipeProtoBuilder), typeof(TechProtoBuilder) })
        {
            True(type.GetMethods().Single(m => m.Name == "op_Implicit").ReturnType == type.GetProperty("Proto")!.PropertyType,
                $"{type.Name} only converts to its own proto");
            True(type.GetMethod("Build", Type.EmptyTypes) == null, $"{type.Name} exposes its result through Proto");
        }
        True(!typeof(TechProtoBuilder).GetMethods().Any(m => m.Name is "Matrix" or "HashNeeded"), "public costs use ResearchCost");
    }

    private static void ValidateHiddenItems()
    {
        var data = DspCore.Bind("builder.hidden", ModKind.Standard).TestPhase();
        var count = DspCore.ProtoRegistration.GetAll().Count;
        Throws<ArgumentOutOfRangeException>(() => data.CreateHiddenItem("part", EItemType.Unknown, 5), "type");
        Throws<ArgumentOutOfRangeException>(() => data.CreateHiddenItem("part", EItemType.Material, 0), "stackSize");
        Throws<ArgumentException>(() => data.CreateItem("part", EItemType.Material, 5, "", "part", 0), "iconPath");
        Throws<ArgumentException>(() => data.CreateBuilding("press", "prefab", 5, "press.png", "", 0));
        Equal(count, DspCore.ProtoRegistration.GetAll().Count, "invalid declarations reserve neither items nor models");
        var part = data.CreateHiddenItem("part", EItemType.Material, 5);
        Equal(0, part.Proto.GridIndex, "hidden item occupies no cell");
        Equal("", part.Proto.IconTag, "hidden item has no text mapping by default");
        Equal("", part.Proto.IconPath, "hidden item has a non-null empty icon path");
        True(!Icons.GetAll().Any(i => i.OwnerModGuid == "builder.hidden"), "omitted icon registers no load request");
        Throws<ArgumentException>(() => part.IconTag("bad-tag"));
        Throws<ArgumentException>(() => part.Icon(" "));
        part.Icon("part.png").IconTag("part");
        Equal("part", part.Proto.IconTag, "optional tag applied");
        Equal(part.Id, Icons.GetAll().Single(i => i.OwnerModGuid == "builder.hidden").ResolveTargetProtoId(), "optional icon targets the hidden item");
    }

    private static void ValidateSignalAndTutorialIdentity()
    {
        var data = DspCore.Bind("builder.identity", ModKind.Standard).TestPhase();
        Throws<ArgumentNullException>(() => data.CreateSignal(null!, "ready.png", 1101), "stableId");
        Throws<ArgumentNullException>(() => data.CreateTutorial(null!, "layout", "ready"), "stableId");
        var signal = data.CreateSignal(new ProtoStableId("ready", 913, ["old-ready"]), "ready.png", 1101);
        var guide = data.CreateTutorial(new ProtoStableId("guide", 9113, ["old-guide"]), "layout", "ready", 5L);
        Equal("ready", signal.Name, "signal name uses the current key");
        Equal("guide", guide.Name, "tutorial name uses the current key");
        True(data.TryGetSignalId("old-ready", out int signalId) && signalId == signal.ID, "signal keeps its alias");
        True(data.TryGetId(ProtoKind.Tutorial, "old-guide", out int guideId) && guideId == guide.ID, "tutorial keeps its alias");
        Equal(5L, guide.DeterminatorParams.Single(), "tutorial trigger arguments survive registration");
    }

    private static void ValidateEmbeddedIcons()
    {
        True(!typeof(ModResourcePack).GetMethods().Any(m => m.Name.StartsWith("Bind", StringComparison.Ordinal) &&
            m.Name.EndsWith("IconToProto", StringComparison.Ordinal)), "generic icon binding stays internal");
        var mod = DspCore.Bind("builder.embedded", ModKind.Standard);
        var data = mod.TestPhase();
        var item = data.CreateHiddenItem("part", EItemType.Material, 20);
        var recipe = data.CreateRecipe("make", ERecipeType.Assemble, 1, [new(1101)], [new(item)]);
        var tech = data.CreateTech("research", ResearchCost.Hash(3600, new ItemAmount(6001)));
        var other = typeof(string).Assembly;
        item.IconFromEmbedded("item.png", null);
        recipe.IconFromEmbedded("recipe.png");
        tech.IconFromEmbedded("tech.png", "backup");
        Check(mod.Assembly);
        item.IconFromEmbedded("item.png", assembly: other);
        recipe.IconFromEmbedded("recipe.png", null, other);
        tech.IconFromEmbedded("tech.png", "backup", other);
        Check(other);
        mod.Resources.ItemIcon("typed-item", "typed.png", item.Id);
        True(Icons.TryGet("typed-item", out var typed) && typed.TargetKind == ProtoKind.Item && typed.ResolveTargetProtoId() == item.Id,
            "typed item binding retains the target without a kind argument");

        void Check(System.Reflection.Assembly expected)
        {
            var icons = Icons.GetAll().Where(i => i.OwnerModGuid == "builder.embedded").ToArray();
            Equal(3, icons.Length, "one icon per builder even after rebinding");
            foreach (var icon in icons)
            {
                True(IconAssetPaths.TryParseEmbedded(icon.AssetPath, out string assembly, out string resource), "embedded icon source");
                Equal(expected.GetName().Name, assembly, "embedded icon uses the selected assembly");
                Equal(icon.TargetKind.ToString().ToLowerInvariant() + ".png", resource, "resource stays attached to its target kind");
            }
            Equal("backup", icons.Single(i => i.TargetKind == ProtoKind.Tech).FallbackIconId, "second argument stays the fallback");
        }
    }

    private static void ValidateStableClones()
    {
        var a = DspCore.Bind("clone.a", ModKind.Standard).TestPhase();
        var b = DspCore.Bind("clone.b", ModKind.Standard).TestPhase();
        var source = a.CreateItem("part").StackSize(17).IconTag("part1").Proto;
        b.CreateItem("part").StackSize(31);
        var local = b.CloneItem("local", "part");
        var other = b.CloneItem("other", "clone.a:part").Name("other-name");
        Equal(31, local.Proto.StackSize, "local clone uses its own mod");
        Equal(17, other.Proto.StackSize, "qualified clone uses the specified mod");
        Equal("part1", other.Proto.IconTag, "clone preserves icon tag");
        Equal("other-name", other.Proto.Name, "clone can override the name");
        True(other.Id != source.ID && other.Id != local.Id, "clone has an independent ID");
        Equal("clone.b:other", other.QualifiedKey, "clone belongs to the calling mod");
        int count = DspCore.ProtoRegistration.GetAll().Count;
        Throws<InvalidOperationException>(() => b.CloneItem("bad", "clone.a:missing"));
        Equal(count, DspCore.ProtoRegistration.GetAll().Count, "missing clone source does not register a proto");
        var retry = b.CloneItem("bad", "clone.a:part").StackSize(42);
        source.StackSize = 19;
        Equal(17, other.Proto.StackSize, "earlier clone is a snapshot of A's original part");
        Equal(42, b.GetItem("bad")!.StackSize, "same key can be retried and configured after lookup failure");
        Equal(31, b.GetItem("part")!.StackSize, "retry leaves B's own source intact");
        True(ReferenceEquals(retry.Proto, b.GetItem(retry.Id)), "numeric and scoped lookups select the retried object");
        Equal(count + 1, DspCore.ProtoRegistration.GetAll().Count, "retry publishes exactly one clone");
    }

    private static void ValidateStableBuildingValidationBeforeAllocation()
    {
        var data = DspCore.Bind("mod.stable.boundaries", ModKind.Standard).TestPhase();
        var registryCount = DspCore.ProtoRegistration.GetAll().Count;
        var target = new ItemProto { ID = 1401 };
        Throws<ArgumentNullException>(
            () => data.AddBuildingModel("blocked-model", null!, "prefab"),
            "item");
        Throws<ArgumentException>(
            () => data.AddBuildingModel("blocked-model-blank", target, " "),
            "prefabPath");
        Throws<ArgumentNullException>(
            () => data.AddBuildingModel(null!, target, "prefab"),
            "stableId");
        Throws<ArgumentNullException>(
            () => ProtoPhaseContext.BindBuilding(target, new ModelProto { ID = 1001 }, null!, 4),
            "descFields");
        Equal(registryCount, DspCore.ProtoRegistration.GetAll().Count, "failed stable building validation allocates no model");
        Equal(0, target.ModelIndex, "failed stable building validation leaves the item unchanged");

        target.DescFields = [1];
        target.BuildIndex = 4;
        var model = data.AddBuildingModel("blocked-model", target, "prefab");
        True(model.ID > 0, "stable model receives an ID after validation");
        Equal(model.ID, target.ModelIndex, "stable building still binds the allocated model");
        Equal(4, target.BuildIndex, "stable building preserves the build index");
        SequenceEqual(new[] { 1 }, target.DescFields, "stable building preserves description fields");

        var withoutFields = new ItemProto { ID = 1402, DescFields = null! };
        var fallback = data.AddBuildingModel("blocked-model-null-fields", withoutFields, "prefab");
        Equal(fallback.ID, withoutFields.ModelIndex, "missing item fields still allow model binding");
        SequenceEqual(Array.Empty<int>(), withoutFields.DescFields, "missing item fields become an empty array");
    }

    private static void ValidatePendingVirtualIconPaths()
    {
        VirtualIconRegistry.ResetForTests();
        var root = Path.Combine(Path.GetTempPath(), "dspcore-builder-icon-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            const string owner = "mod.builder.icons";
            const string resourcePrefix = "Example.Icons.icons.";
            const string firstPrefix = "Assets/pending-builder/";
            const string secondPrefix = "Assets/pending-builder-other/";
            var firstPath = firstPrefix + "sample";
            var secondPath = secondPrefix + "sample";
            var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "DSPCore.IconFixture.dll");
            var pack = new ModContext(owner, ModKind.Standard, root, typeof(BuilderDeclarationBoundaryTests).Assembly, null).Resources;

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
