using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DSPCore.LogicTests;

internal static class RegistryBoundaryTests
{
    internal static void Run()
    {
        DspCore.ResetForTests();
        try
        {
            OptionRegistryValidationTrimAndEmptyQueries();
            SaveRegistryValidationTrimAndEmptyRemoval();
            GameEnumCollectionsAreSnapshots();
            LifecycleRegistryViewsAreReadOnly();
            NullFactoryRetriesWithoutErrors();
            GalaxyFactoryFailuresDoNotStorm();
        }
        finally
        {
            DspCore.ResetForTests();
        }
    }

    private static void OptionRegistryValidationTrimAndEmptyQueries()
    {
        OptionRuntime.BindForTests();
        var options = DspCore.Options;
        Throws<ArgumentNullException>(() => options.Register(null!));
        Throws<ArgumentException>(() => options.Register(new OptionDescriptor("", "key", "value", "desc")));
        Throws<ArgumentException>(() => options.Register(new OptionDescriptor("   ", "key", "value", "desc")));
        Throws<ArgumentException>(() => options.Register(new OptionDescriptor(null!, "key", "value", "desc")));
        Throws<ArgumentException>(() => options.Register(new OptionDescriptor("sec", "", "value", "desc")));
        Throws<ArgumentException>(() => options.Register(new OptionDescriptor("sec", "  ", "value", "desc")));
        Throws<ArgumentException>(() => options.Register(new OptionDescriptor("sec", null!, "value", "desc")));
        Equal(0, options.GetAll().Count, "invalid option registrations leave the registry empty");

        var scope = options.Scope(" mod.owner ");
        Equal("mod.owner", scope.OwnerModGuid, "scope owner is trimmed");
        scope.Register(new OptionDescriptor("sec", "key", "scoped-default", "desc") { OwnerModGuid = "ignored" });
        Equal("mod.owner", options.GetAll().Single().OwnerModGuid, "scoped registration uses the trimmed owner");
        Equal("scoped-default", options.Scope("mod.owner").GetString("sec", "key"), "trimmed scope reads its option");

        var neighbor = options.Scope("other.mod");
        neighbor.Register(new OptionDescriptor("sec", "key", "other", "desc"));
        True(scope.SetString("sec", "key", "saved"), "scoped write succeeds");
        Equal("other", neighbor.GetString("sec", "key"), "same section and key in the other mod are not overwritten");
        Equal("saved", options.Scope("mod.owner").GetString("sec", "key"), "second lookup sees committed value");
        Equal(string.Empty, options.GetString("", ""), "empty option query returns empty string");
        Equal(string.Empty, scope.GetString(null!, null!), "null option query returns empty string");
        Equal(string.Empty, options.GetString("missing", "key"), "missing option returns empty string");
        True(options.GetBool("missing", "key", true), "missing bool query uses fallback");
        Equal(7, options.GetInt(null!, "", 7), "empty int query uses fallback");
        Equal(1.5f, options.GetFloat("  ", "missing", 1.5f), "blank float query uses fallback");
        Equal(2.25d, options.GetDouble("missing", "key", 2.25d), "missing double query uses fallback");
        False(options.SetString("", "", "value"), "empty option write returns false");
        False(scope.SetString(null!, null!, "value"), "null option write returns false");
        False(options.SetString("missing", "key", "value"), "missing option write returns false");
    }

    private static void SaveRegistryValidationTrimAndEmptyRemoval()
    {
        var saves = new SaveRegistry();
        var first = new StubSaveHandler();
        var second = new StubSaveHandler();

        Throws<ArgumentNullException>(() => saves.Register("mod.save", null!));
        Throws<ArgumentException>(() => saves.Register(null!, first));
        Throws<ArgumentException>(() => saves.Register("   ", first));

        saves.Register(" mod.save ", first);
        var initial = saves.GetAll().Single();
        Equal("mod.save", initial.ModGuid, "save registration trims the mod GUID");
        True(ReferenceEquals(first, initial.Handler), "save registration keeps the handler");
        True(saves.IsCurrent(initial), "registered save is current");

        saves.Register("mod.save", second);
        var replaced = saves.GetAll().Single();
        Equal("mod.save", replaced.ModGuid, "duplicate save registration keeps the trimmed key");
        True(ReferenceEquals(second, replaced.Handler), "duplicate save registration replaces the handler");
        False(saves.IsCurrent(initial), "replaced save registration is no longer current");
        True(saves.IsCurrent(replaced), "replacement save registration is current");

        False(saves.Remove(null!), "removing a null save GUID returns false");
        False(saves.Remove(""), "removing an empty save GUID returns false");
        False(saves.Remove("   "), "removing a blank save GUID returns false");
        False(saves.Remove("missing"), "removing a missing save GUID returns false");
        True(saves.Remove(" mod.save "), "removing a trimmed save GUID succeeds");
        Equal(0, saves.GetAll().Count, "removed save registration is gone");
        False(saves.IsCurrent(replaced), "removed save registration is no longer current");
        False(saves.Remove("mod.save"), "removing an already removed save GUID returns false");
    }

    private static void GameEnumCollectionsAreSnapshots()
    {
        var registry = new GameEnumRegistry();
        var recipeIds = new List<int> { 101, 102 };
        var assemblerIds = new List<int> { 201 };
        registry.Register(new RecipeTypeDescriptor("stable.recipe", "mod.stable", "Stable", recipeIds, assemblerIds, 9));
        recipeIds.Add(999);
        assemblerIds.Add(999);

        var recipe = registry.GetRecipeTypes().Single();
        SequenceEqual(new[] { 101, 102 }, recipe.RecipeIds!, "direct recipe registration snapshots recipe ids");
        SequenceEqual(new[] { 201 }, recipe.AssemblerItemIds!, "direct recipe registration snapshots assembler ids");
        Throws<NotSupportedException>(() => ((IList<int>)recipe.RecipeIds!)[0] = 999);
        Throws<NotSupportedException>(() => ((IList<int>)recipe.AssemblerItemIds!)[0] = 999);

        var boundAssembler = new[] { 301 };
        registry.BindRecipe("stable.bound", "mod.stable", "Bound", 501, boundAssembler);
        boundAssembler[0] = 999;
        registry.BindRecipe("stable.bound", "mod.stable", "Bound", 502, new[] { 302 });
        var bound = registry.GetRecipeTypes().Single(type => type.Id == "stable.bound");
        SequenceEqual(new[] { 501, 502 }, bound.RecipeIds!, "builder recipe ids stay stable");
        SequenceEqual(new[] { 301, 302 }, bound.AssemblerItemIds!, "builder assembler ids keep the earlier snapshot");
        Throws<NotSupportedException>(() => ((IList<int>)bound.AssemblerItemIds!)[0] = 999);

        var itemIds = new List<int> { 601 };
        registry.Register(new ItemTypeDescriptor("stable.item", "mod.stable", "Stable", itemIds, 12));
        itemIds.Add(999);
        True(registry.TryGetItemType("stable.item", out var item), "registered item type can be looked up");
        SequenceEqual(new[] { 601 }, item.ItemIds!, "item registration snapshots item ids");
        Throws<NotSupportedException>(() => ((IList<int>)item.ItemIds!)[0] = 999);
        var listedItem = registry.GetItemTypes().Single(type => type.Id == "stable.item");
        SequenceEqual(new[] { 601 }, listedItem.ItemIds!, "item type listing keeps the snapshot");

        RuntimeCollectionsDriveMatching();
    }

    private static void RuntimeCollectionsDriveMatching()
    {
        DspCore.ResetForTests();
        DspCore.Errors.Clear();
        LDB.items.dataArray = new[]
        {
            new ItemProto { ID = 2001, Name = "assembler", prefabDesc = new() { isAssembler = true, assemblerRecipeType = ERecipeType.Assemble } },
            new ItemProto { ID = 2002, Name = "item" },
            new ItemProto { ID = 2003, Name = "excluded" }
        };
        LDB.recipes.dataArray = new[] { new RecipeProto { ID = 5001 } };
        var recipeIds = new List<int> { 5001 };
        var assemblerIds = new List<int> { 2001 };
        DspCore.GameEnums.Register(new RecipeTypeDescriptor("runtime.recipe", "mod.stable", "Runtime", recipeIds, assemblerIds, 9));
        recipeIds.Add(5999);
        assemblerIds.Add(2999);
        RecipeTypeRuntime.Apply();
        True(RecipeTypeRuntime.TryGetRecipeType(5001, out var recipeType) && recipeType.Id == "runtime.recipe", "runtime recipe index follows the snapshot");
        False(RecipeTypeRuntime.TryGetRecipeType(5999, out _), "later source recipe id does not enter the runtime index");
        True(RecipeTypeRuntime.CanAssemblerUseRecipe(1, 5001, CreateAssemblerFactory(2001)), "allowed assembler matches from the snapshot");
        False(RecipeTypeRuntime.CanAssemblerUseRecipe(1, 5001, CreateAssemblerFactory(2999)), "later source assembler id does not widen matching");

        var itemIds = new List<int> { 2002 };
        DspCore.GameEnums.Register(new ItemTypeDescriptor("runtime.item", "mod.stable", "Runtime", itemIds, 12));
        itemIds.Add(2003);
        ItemTypeRuntime.Apply();
        True(ItemTypeRuntime.TryGetItemType(2002, out _), "runtime item index follows the snapshot");
        False(ItemTypeRuntime.TryGetItemType(2003, out _), "later source item id does not enter the runtime index");
    }

    private static PlanetFactory CreateAssemblerFactory(int protoId)
    {
        var factory = new PlanetFactory { entityPool = new EntityData[2] };
        factory.entityPool[1] = new EntityData { id = 1, protoId = protoId };
        return factory;
    }

    private static void LifecycleRegistryViewsAreReadOnly()
    {
        var components = new ComponentRegistry();
        var component = new ComponentDescriptor(
            "view.component",
            "mod.view",
            (_, _, _, _) => new StubComponent(),
            itemId: 1);
        components.Register(component);
        var componentView = components.GetAll();
        True(componentView is IList<ComponentDescriptor> { IsReadOnly: true }, "component GetAll returns a read-only view");
        Throws<NotSupportedException>(() => ((IList<ComponentDescriptor>)componentView)[0] = component);
        components.Register(new ComponentDescriptor(
            "view.component2",
            "mod.view",
            (_, _, _, _) => new StubComponent(),
            itemId: 2));
        Equal(1, componentView.Count, "component view is a snapshot");
        Equal(2, components.GetAll().Count, "new component view includes later registration");

        var planets = new PlanetSystemRegistry();
        var planet = new PlanetSystemDescriptor("view.planet", "mod.view", _ => new StubPlanetSystem());
        planets.Register(planet);
        var planetView = planets.GetAll();
        True(planetView is IList<PlanetSystemDescriptor> { IsReadOnly: true }, "planet GetAll returns a read-only view");
        Throws<NotSupportedException>(() => ((IList<PlanetSystemDescriptor>)planetView)[0] = planet);
        planets.Register(new PlanetSystemDescriptor("view.planet2", "mod.view", _ => new StubPlanetSystem()));
        Equal(1, planetView.Count, "planet view is a snapshot");
        Equal(2, planets.GetAll().Count, "new planet view includes later registration");

        var galaxies = new GalaxySystemRegistry();
        var galaxy = new GalaxySystemDescriptor("view.galaxy", "mod.view", _ => new StubGalaxySystem());
        galaxies.Register(galaxy);
        var galaxyView = galaxies.GetAll();
        Throws<NotSupportedException>(() => ((IList<GalaxySystemDescriptor>)galaxyView)[0] = galaxy);
        Equal(1, galaxies.GetAll().Count, "galaxy registry accepts one descriptor");

        var stars = new StarSystemRegistry();
        var star = new StarSystemDescriptor("view.star", "mod.view", _ => new StubStarSystem());
        stars.Register(star);
        var starView = stars.GetAll();
        Throws<NotSupportedException>(() => ((IList<StarSystemDescriptor>)starView)[0] = star);
        Equal(1, stars.GetAll().Count, "star registry accepts one descriptor");
    }

    private static void NullFactoryRetriesWithoutErrors()
    {
        DspCore.ResetForTests();
        DspCore.Errors.Clear();
        var factory = CreateFactory(protoId: 77, modelIndex: 3);
        var prefab = new PrefabDesc { modelIndex = 3 };

        var componentAttempts = 0;
        DspCore.Components.Register(new ComponentDescriptor(
            "retry.component",
            "mod.retry",
            (_, _, _, _) =>
            {
                componentAttempts++;
                return componentAttempts == 1 ? null! : new StubComponent();
            },
            itemId: 77));
        EntityLifecycleRuntime.AttachComponents(factory, 1, prefab, 4);
        Equal(1, componentAttempts, "null component factory is attempted once");
        Equal(0, DspCore.Errors.Reports.Count, "null component factory reports no error");
        False(EntityLifecycleRuntime.TryGet<StubComponent>(factory, 1, out _), "null component factory attaches nothing");
        EntityLifecycleRuntime.AttachComponents(factory, 1, prefab, 4);
        Equal(2, componentAttempts, "null component factory is retried");
        Equal(0, DspCore.Errors.Reports.Count, "retried null component factory reports no error");
        True(EntityLifecycleRuntime.TryGet<StubComponent>(factory, 1, out _), "retried component factory attaches the component");
        EntityLifecycleRuntime.AttachComponents(factory, 1, prefab, 4);
        Equal(2, componentAttempts, "attached component is not created again");

        var planetAttempts = 0;
        DspCore.PlanetSystems.Register(new PlanetSystemDescriptor(
            "retry.planet",
            "mod.retry",
            _ =>
            {
                planetAttempts++;
                return planetAttempts == 1 ? null! : new StubPlanetSystem();
            }));
        PlanetLifecycleRuntime.EnsureFactory(factory);
        Equal(1, planetAttempts, "null planet system factory is attempted once");
        Equal(0, DspCore.Errors.Reports.Count, "null planet system factory reports no error");
        False(PlanetLifecycleRuntime.TryGet<StubPlanetSystem>(factory, "retry.planet", out _), "null planet system factory attaches nothing");
        PlanetLifecycleRuntime.EnsureFactory(factory);
        Equal(2, planetAttempts, "null planet system factory is retried");
        Equal(0, DspCore.Errors.Reports.Count, "retried null planet system factory reports no error");
        True(PlanetLifecycleRuntime.TryGet<StubPlanetSystem>(factory, "retry.planet", out _), "retried planet system factory attaches the system");
        PlanetLifecycleRuntime.EnsureFactory(factory);
        Equal(2, planetAttempts, "attached planet system is not created again");

        DspCore.ResetForTests();
        DspCore.Errors.Clear();
        var galaxyAttempts = 0;
        var starAttempts = 0;
        StubGalaxySystem? createdGalaxy = null;
        StubStarSystem? createdStar = null;
        DspCore.GalaxySystems.Register(new GalaxySystemDescriptor(
            "retry.galaxy",
            "mod.retry",
            _ =>
            {
                galaxyAttempts++;
                if (galaxyAttempts == 1) return null!;
                createdGalaxy = new StubGalaxySystem();
                return createdGalaxy;
            }));
        DspCore.StarSystems.Register(new StarSystemDescriptor(
            "retry.star",
            "mod.retry",
            _ =>
            {
                starAttempts++;
                if (starAttempts == 1) return null!;
                createdStar = new StubStarSystem();
                return createdStar;
            }));
        var galaxyData = new GalaxyData { stars = new[] { new StarData { id = 1 } } };
        GalaxyLifecycleRuntime.EnsureGalaxy(galaxyData);
        Equal(1, galaxyAttempts, "null galaxy system factory is attempted once");
        Equal(1, starAttempts, "null star system factory is attempted once");
        Equal(0, DspCore.Errors.Reports.Count, "null galaxy and star factories report no error");
        True(createdGalaxy == null && createdStar == null, "null factories attach nothing");

        GalaxyLifecycleRuntime.EnsureGalaxy(galaxyData);
        Equal(2, galaxyAttempts, "null galaxy system factory is retried");
        Equal(2, starAttempts, "null star system factory is retried");
        Equal(0, DspCore.Errors.Reports.Count, "retried null galaxy and star factories report no error");
        True(createdGalaxy != null && createdGalaxy.SystemId == "retry.galaxy", "retried galaxy factory initializes context");
        True(createdStar != null && createdStar.SystemId == "retry.star", "retried star factory initializes context");
        GalaxyLifecycleRuntime.EnsureGalaxy(galaxyData);
        Equal(2, galaxyAttempts, "attached galaxy system is not created again");
        Equal(2, starAttempts, "attached star system is not created again");
    }

    private static void GalaxyFactoryFailuresDoNotStorm()
    {
        DspCore.ResetForTests();
        DspCore.Errors.Clear();
        var throwingAttempts = 0;
        var nullAttempts = 0;
        DspCore.GalaxySystems.Register(new GalaxySystemDescriptor(
            "storm.throw",
            "mod.storm",
            _ =>
            {
                throwingAttempts++;
                throw new InvalidOperationException("factory failed");
            }));
        DspCore.GalaxySystems.Register(new GalaxySystemDescriptor(
            "storm.null",
            "mod.storm",
            _ =>
            {
                nullAttempts++;
                return null!;
            }));
        var galaxyData = new GalaxyData();

        GalaxyLifecycleRuntime.EnsureGalaxy(galaxyData);
        Equal(1, throwingAttempts, "throwing galaxy factory is attempted once");
        Equal(1, nullAttempts, "retryable null factory is attempted once");
        Equal(1, DspCore.Errors.Reports.Count, "throwing galaxy factory is reported once");

        GalaxyLifecycleRuntime.EnsureGalaxy(galaxyData);
        GalaxyLifecycleRuntime.EnsureGalaxy(galaxyData);
        Equal(1, throwingAttempts, "throwing galaxy factory is suppressed for the same snapshot");
        Equal(3, nullAttempts, "retryable null factory keeps retrying");
        Equal(1, DspCore.Errors.Reports.Count, "null factory retry does not repeat the factory error");
    }

    private static PlanetFactory CreateFactory(int protoId, int modelIndex)
    {
        var factory = new PlanetFactory
        {
            planet = new PlanetData { id = 7 },
            entityPool = new EntityData[4]
        };
        factory.planet.factory = factory;
        factory.entityPool[1] = new EntityData { id = 1, protoId = protoId, modelIndex = modelIndex };
        return factory;
    }

    private static void True(bool condition, string? message = null)
    {
        if (!condition) throw new InvalidOperationException(message ?? "Assertion failed.");
    }

    private static void False(bool condition, string? message = null) => True(!condition, message);

    private static void Equal<T>(T expected, T actual, string? message = null)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{message ?? "Values differ"}: expected {expected}, got {actual}.");
    }

    private static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string? message = null)
    {
        if (!expected.SequenceEqual(actual))
            throw new InvalidOperationException($"{message ?? "Sequences differ"}: expected [{string.Join(", ", expected)}], got [{string.Join(", ", actual)}].");
    }

    private static T Throws<T>(Action action, string? message = null) where T : Exception
    {
        try
        {
            action();
        }
        catch (T ex)
        {
            return ex;
        }

        throw new InvalidOperationException(message ?? $"Expected {typeof(T).Name}.");
    }

    private sealed class StubSaveHandler : ICoreSaveHandler
    {
        public void Export(BinaryWriter writer) { }
        public void Import(BinaryReader reader) { }
        public void IntoOtherSave() { }
    }

    private sealed class StubComponent : CoreFactoryComponent
    {
    }

    private sealed class StubPlanetSystem : CorePlanetSystem
    {
    }

    private sealed class StubGalaxySystem : CoreGalaxySystem
    {
    }

    private sealed class StubStarSystem : CoreStarSystem
    {
    }
}
