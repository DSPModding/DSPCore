using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void SystemBoundaryTests()
    {
        ComponentRegistryBoundaries();
        PlanetRegistryBoundaries();
        GalaxyRegistryBoundaries();
        CrossModuleFailureSideEffects();
    }

    private static void ComponentRegistryBoundaries()
    {
        DspCore.ResetForTests();
        ExpectSystemBoundary<ArgumentNullException>(
            () => DspCore.Components.Register(null!),
            "component registry rejects null descriptor");
        ExpectSystemBoundary<ArgumentNullException>(
            () => DspCore.Components.Register((ComponentDescriptor)null!),
            "short component entry rejects null descriptor");
        ExpectSystemBoundary<ArgumentException>(
            () => DspCore.Bind("mod.a", ModKind.Standard).RegisterComponent<BoundaryComponent>("id", _ => { }),
            "short component entry requires a match condition");
        False(DspCore.Components.TryGet(null!, out _), "component lookup rejects null id");
        False(DspCore.Components.TryGet(" ", out _), "component lookup rejects empty id");
        Equal(0, DspCore.Components.GetAll().Count, "invalid component calls do not register anything");

        ExpectSystemBoundary<ArgumentException>(
            () => { _ = new ComponentDescriptor(" ", "mod.a", (_, _, _, _) => new BoundaryComponent(), itemId: 1); },
            "component id is required");
        ExpectSystemBoundary<ArgumentException>(
            () => { _ = new ComponentDescriptor("id", " ", (_, _, _, _) => new BoundaryComponent(), itemId: 1); },
            "component owner is required");
        ExpectSystemBoundary<ArgumentException>(
            () => { _ = new ComponentDescriptor("id", "mod.a", null!, itemId: 1); },
            "component factory is required");
        ExpectSystemBoundary<ArgumentException>(
            () => { _ = new ComponentDescriptor("id", "mod.a", (_, _, _, _) => new BoundaryComponent()); },
            "component match condition is required");
        Equal(0, DspCore.Components.GetAll().Count, "rejected component descriptors leave registry empty");

        var created = new List<BoundaryComponent>();
        DspCore.Components.Register(new ComponentDescriptor(
            "shared.component",
            "mod.a",
            (_, _, _, _) =>
            {
                var component = new BoundaryComponent();
                created.Add(component);
                return component;
            },
            itemId: 1001));

        ExpectSystemBoundary<InvalidOperationException>(
            () => DspCore.Components.Register(new ComponentDescriptor(
                "shared.component",
                "mod.b",
                (_, _, _, _) => new BoundaryComponent(),
                itemId: 1002)),
            "another mod cannot overwrite a component id");
        True(
            DspCore.Components.TryGet("shared.component", out var stored) && stored.OwnerModGuid == "mod.a",
            "first component owner retained");
        Equal(1, DspCore.Components.GetAll().Count, "failed foreign component registration leaves snapshot unchanged");

        var desc = new PrefabDesc { modelIndex = 2001 };
        var factory = CreateFactory(planetId: 501, entityId: 2, protoId: 1001, modelIndex: 2001);
        EntityLifecycleRuntime.AttachComponents(factory, 2, desc, 0);
        True(factory.TryGetComponent<BoundaryComponent>(2, out var attached), "first owner component attaches");
        Equal(1, created.Count, "first owner component factory runs once");
        True(ReferenceEquals(created[0], attached), "attached component came from first owner factory");

        var foreignFactory = CreateFactory(planetId: 502, entityId: 2, protoId: 1002, modelIndex: 2001);
        EntityLifecycleRuntime.AttachComponents(foreignFactory, 2, desc, 0);
        False(foreignFactory.TryGetComponent<BoundaryComponent>(2, out _), "rejected foreign component never attaches");
        Equal(1, created.Count, "rejected foreign component factory never runs");

        var replacement = new BoundaryComponent();
        DspCore.Components.Register(new ComponentDescriptor("shared.component", "mod.a", (_, _, _, _) => replacement, itemId: 1002));
        var oldItemFactory = CreateFactory(planetId: 503, entityId: 2, protoId: 1001, modelIndex: 2001);
        EntityLifecycleRuntime.AttachComponents(oldItemFactory, 2, desc, 0);
        False(oldItemFactory.TryGetComponent<BoundaryComponent>(2, out _), "same owner replacement removes old item index");
        var newItemFactory = CreateFactory(planetId: 504, entityId: 2, protoId: 1002, modelIndex: 2001);
        EntityLifecycleRuntime.AttachComponents(newItemFactory, 2, desc, 0);
        True(
            newItemFactory.TryGetComponent<BoundaryComponent>(2, out var replaced) && ReferenceEquals(replacement, replaced),
            "same owner replacement uses the new factory");

        var predicateOnly = new ComponentDescriptor(
            "predicate.component",
            "mod.c",
            (_, _, _, _) => new BoundaryComponent(),
            predicate: _ => true);
        True(predicateOnly.Matches(factory, 2, desc), "explicit predicate match-all is legal");
        False(
            new ComponentDescriptor("model.component", "mod.c", (_, _, _, _) => new BoundaryComponent(), modelIndex: 2001)
                .Matches(factory, 2, new PrefabDesc { modelIndex = 2002 }),
            "model mismatch stays rejected");

        DspCore.ResetForTests();
        DspCore.Components.Register(new ComponentDescriptor(
            "predicate.component",
            "mod.c",
            (_, _, _, _) => new BoundaryComponent(),
            predicate: _ => true));
        var predicateFactory = CreateFactory(planetId: 505, entityId: 2, protoId: 9999, modelIndex: 3001);
        EntityLifecycleRuntime.AttachComponents(predicateFactory, 2, new PrefabDesc { modelIndex = 3001 }, 0);
        True(predicateFactory.TryGetComponent<BoundaryComponent>(2, out var original), "predicate-only component attaches to arbitrary entity");
        EntityLifecycleRuntime.RemoveComponents(predicateFactory, 2);
        False(predicateFactory.TryGetComponent<BoundaryComponent>(2, out _), "removed entity no longer resolves");
        EntityLifecycleRuntime.AttachComponents(predicateFactory, 2, new PrefabDesc { modelIndex = 3001 }, 0);
        True(predicateFactory.TryGetComponent<BoundaryComponent>(2, out var fresh) && !ReferenceEquals(original, fresh), "recycling the entity creates independent state");
    }

    private static void PlanetRegistryBoundaries()
    {
        DspCore.ResetForTests();
        ExpectSystemBoundary<ArgumentNullException>(
            () => DspCore.PlanetSystems.Register(null!),
            "planet registry rejects null descriptor");
        ExpectSystemBoundary<ArgumentNullException>(
            () => DspCore.PlanetSystems.Register((PlanetSystemDescriptor)null!),
            "short planet entry rejects null descriptor");
        False(DspCore.PlanetSystems.TryGet(null!, out _), "planet lookup rejects null id");
        False(DspCore.PlanetSystems.TryGet("", out _), "planet lookup rejects empty id");
        Equal(0, DspCore.PlanetSystems.GetAll().Count, "invalid planet calls do not register anything");

        ExpectSystemBoundary<ArgumentException>(
            () => { _ = new PlanetSystemDescriptor(" ", "mod.a", _ => new BoundaryPlanetSystem()); },
            "planet system id is required");
        ExpectSystemBoundary<ArgumentException>(
            () => { _ = new PlanetSystemDescriptor("id", " ", _ => new BoundaryPlanetSystem()); },
            "planet system owner is required");
        ExpectSystemBoundary<ArgumentException>(
            () => { _ = new PlanetSystemDescriptor("id", "mod.a", null!); },
            "planet system factory is required");
        Equal(0, DspCore.PlanetSystems.GetAll().Count, "rejected planet descriptors leave registry empty");

        var firstCreated = 0;
        DspCore.PlanetSystems.Register(new PlanetSystemDescriptor("shared.planet", "mod.a", _ =>
        {
            firstCreated++;
            return new BoundaryPlanetSystem();
        }));
        ExpectSystemBoundary<InvalidOperationException>(
            () => DspCore.PlanetSystems.Register(new PlanetSystemDescriptor("shared.planet", "mod.b", _ => new BoundaryPlanetSystem())),
            "another mod cannot overwrite a planet system id");
        True(
            DspCore.PlanetSystems.TryGet("shared.planet", out var stored) && stored.OwnerModGuid == "mod.a",
            "first planet system owner retained");
        Equal(1, DspCore.PlanetSystems.GetAll().Count, "failed foreign planet registration leaves snapshot unchanged");

        var factory = CreateFactory(planetId: 601, entityId: 2, protoId: 1001, modelIndex: 2001);
        PlanetLifecycleRuntime.EnsureFactory(factory);
        True(factory.TryGetPlanetSystem<BoundaryPlanetSystem>("shared.planet", out var original), "first owner planet system attaches");
        Equal(1, firstCreated, "first owner planet factory runs once");
        Equal(0, DspCore.Errors.Reports.Count, "valid planet registration reports no runtime errors");

        var replacementCreated = 0;
        var replacement = new BoundaryPlanetSystem();
        DspCore.PlanetSystems.Register(new PlanetSystemDescriptor("shared.planet", "mod.a", _ =>
        {
            replacementCreated++;
            return replacement;
        }));
        var otherFactory = CreateFactory(planetId: 602, entityId: 2, protoId: 1001, modelIndex: 2001);
        PlanetLifecycleRuntime.EnsureFactory(otherFactory);
        True(
            otherFactory.TryGetPlanetSystem<BoundaryPlanetSystem>("shared.planet", out var replaced) &&
            ReferenceEquals(replacement, replaced),
            "same owner planet replacement uses the new factory");
        PlanetLifecycleRuntime.EnsureFactory(otherFactory);
        Equal(1, replacementCreated, "replacement planet factory runs once");
        True(factory.TryGetPlanetSystem<BoundaryPlanetSystem>("shared.planet", out var existing) && ReferenceEquals(original, existing),
            "creating a new planet preserves the original planet's state");
    }

    private static void GalaxyRegistryBoundaries()
    {
        DspCore.ResetForTests();
        ExpectSystemBoundary<ArgumentNullException>(
            () => DspCore.GalaxySystems.Register(null!),
            "galaxy registry rejects null descriptor");
        ExpectSystemBoundary<ArgumentNullException>(
            () => DspCore.GalaxySystems.Register((GalaxySystemDescriptor)null!),
            "short galaxy entry rejects null descriptor");
        ExpectSystemBoundary<ArgumentNullException>(
            () => DspCore.StarSystems.Register(null!),
            "star registry rejects null descriptor");
        ExpectSystemBoundary<ArgumentNullException>(
            () => DspCore.StarSystems.Register((StarSystemDescriptor)null!),
            "short star entry rejects null descriptor");
        ExpectSystemBoundary<ArgumentException>(
            () => DspCore.GalaxySystems.Register(new GalaxySystemDescriptor(" ", "mod.a", _ => new BoundaryGalaxySystem())),
            "galaxy system id is required");
        ExpectSystemBoundary<ArgumentException>(
            () => DspCore.GalaxySystems.Register(new GalaxySystemDescriptor("id", " ", _ => new BoundaryGalaxySystem())),
            "galaxy system owner is required");
        ExpectSystemBoundary<ArgumentException>(
            () => DspCore.GalaxySystems.Register(new GalaxySystemDescriptor("id", "mod.a", null!)),
            "galaxy system factory is required");
        ExpectSystemBoundary<ArgumentException>(
            () => DspCore.StarSystems.Register(new StarSystemDescriptor(" ", "mod.a", _ => new BoundaryStarSystem())),
            "star system id is required");
        ExpectSystemBoundary<ArgumentException>(
            () => DspCore.StarSystems.Register(new StarSystemDescriptor("id", " ", _ => new BoundaryStarSystem())),
            "star system owner is required");
        ExpectSystemBoundary<ArgumentException>(
            () => DspCore.StarSystems.Register(new StarSystemDescriptor("id", "mod.a", null!)),
            "star system factory is required");
        Equal(0, DspCore.GalaxySystems.GetAll().Count, "invalid galaxy descriptors leave registry empty");
        Equal(0, DspCore.StarSystems.GetAll().Count, "invalid star descriptors leave registry empty");

        var galaxyCreated = 0;
        var starCreated = 0;
        DspCore.GalaxySystems.Register(new GalaxySystemDescriptor("shared.galaxy", "mod.a", _ =>
        {
            galaxyCreated++;
            return new BoundaryGalaxySystem();
        }));
        DspCore.StarSystems.Register(new StarSystemDescriptor("shared.star", "mod.a", _ =>
        {
            starCreated++;
            return new BoundaryStarSystem();
        }));
        ExpectSystemBoundary<InvalidOperationException>(
            () => DspCore.GalaxySystems.Register(new GalaxySystemDescriptor("shared.galaxy", "mod.b", _ => new BoundaryGalaxySystem())),
            "another mod cannot overwrite a galaxy system id");
        ExpectSystemBoundary<InvalidOperationException>(
            () => DspCore.StarSystems.Register(new StarSystemDescriptor("shared.star", "mod.b", _ => new BoundaryStarSystem())),
            "another mod cannot overwrite a star system id");
        True(DspCore.GalaxySystems.GetAll().Single().OwnerModGuid == "mod.a", "first galaxy owner retained");
        True(DspCore.StarSystems.GetAll().Single().OwnerModGuid == "mod.a", "first star owner retained");
        Equal(1, DspCore.GalaxySystems.GetAll().Count, "failed foreign galaxy registration leaves snapshot unchanged");
        Equal(1, DspCore.StarSystems.GetAll().Count, "failed foreign star registration leaves snapshot unchanged");

        var galaxy = new GalaxyData { stars = new[] { new StarData { id = 1 }, new StarData { id = 2 } } };
        GalaxyLifecycleRuntime.EnsureGalaxy(galaxy);
        Equal(1, galaxyCreated, "first owner galaxy factory runs once");
        Equal(2, starCreated, "first owner star factory runs for each star");
        Equal(0, DspCore.Errors.Reports.Count, "valid galaxy registration reports no runtime errors");

        True(galaxy.stars![0].TryGetStarSystem<BoundaryStarSystem>("shared.star", out var original), "old star resolves before switching");
        var replacementGalaxy = new BoundaryGalaxySystem();
        var replacementStar = new BoundaryStarSystem();
        DspCore.GalaxySystems.Register(new GalaxySystemDescriptor("shared.galaxy", "mod.a", _ => replacementGalaxy));
        DspCore.StarSystems.Register(new StarSystemDescriptor("shared.star", "mod.a", _ => replacementStar));
        var nextGalaxy = new GalaxyData { stars = new[] { new StarData { id = 1 } } };
        GalaxyLifecycleRuntime.EnsureGalaxy(nextGalaxy);
        False(galaxy.stars![0].TryGetStarSystem<BoundaryStarSystem>("shared.star", out _), "old star cannot resolve the same ID in the replacement world");
        GalaxyLifecycleRuntime.Update(nextGalaxy, 1);
        Equal(0, original!.Updates, "retired star no longer ticks");
        Equal(1, replacementGalaxy.Updates, "same owner galaxy replacement is used");
        Equal(1, replacementStar.Updates, "same owner star replacement is used");
    }

    private static void CrossModuleFailureSideEffects()
    {
        DspCore.ResetForTests();
        var componentCreations = 0;
        var planetCreations = 0;
        var galaxyCreations = 0;
        var starCreations = 0;
        DspCore.Components.Register(new ComponentDescriptor(
            "mod.a.component",
            "mod.a",
            (_, _, _, _) =>
            {
                componentCreations++;
                return new BoundaryComponent();
            },
            itemId: 1001));
        DspCore.PlanetSystems.Register(new PlanetSystemDescriptor("mod.a.planet", "mod.a", _ =>
        {
            planetCreations++;
            return new BoundaryPlanetSystem();
        }));
        DspCore.GalaxySystems.Register(new GalaxySystemDescriptor("mod.a.galaxy", "mod.a", _ =>
        {
            galaxyCreations++;
            return new BoundaryGalaxySystem();
        }));
        DspCore.StarSystems.Register(new StarSystemDescriptor("mod.a.star", "mod.a", _ =>
        {
            starCreations++;
            return new BoundaryStarSystem();
        }));

        ExpectSystemBoundary<InvalidOperationException>(
            () => DspCore.Components.Register(new ComponentDescriptor(
                "mod.a.component",
                "mod.b",
                (_, _, _, _) => new BoundaryComponent(),
                itemId: 1001)),
            "foreign component overwrite fails");
        ExpectSystemBoundary<InvalidOperationException>(
            () => DspCore.PlanetSystems.Register(new PlanetSystemDescriptor("mod.a.planet", "mod.b", _ => new BoundaryPlanetSystem())),
            "foreign planet overwrite fails");
        ExpectSystemBoundary<InvalidOperationException>(
            () => DspCore.GalaxySystems.Register(new GalaxySystemDescriptor("mod.a.galaxy", "mod.b", _ => new BoundaryGalaxySystem())),
            "foreign galaxy overwrite fails");
        ExpectSystemBoundary<InvalidOperationException>(
            () => DspCore.StarSystems.Register(new StarSystemDescriptor("mod.a.star", "mod.b", _ => new BoundaryStarSystem())),
            "foreign star overwrite fails");
        ExpectSystemBoundary<ArgumentException>(
            () => DspCore.GalaxySystems.Register(new GalaxySystemDescriptor("mod.b.invalid", " ", _ => new BoundaryGalaxySystem())),
            "invalid galaxy registration fails");
        ExpectSystemBoundary<ArgumentNullException>(
            () => DspCore.PlanetSystems.Register(null!),
            "null planet registration fails");

        var factory = CreateFactory(planetId: 701, entityId: 2, protoId: 1001, modelIndex: 2001);
        EntityLifecycleRuntime.AttachComponents(factory, 2, new PrefabDesc { modelIndex = 2001 }, 0);
        PlanetLifecycleRuntime.EnsureFactory(factory);
        var star = new StarData { id = 1 };
        var current = new GalaxyData { stars = [star] };
        GalaxyLifecycleRuntime.EnsureGalaxy(current);
        True(current.TryGetGalaxySystem<BoundaryGalaxySystem>("mod.a.galaxy", out var galaxySystem), "original galaxy remains addressable after rejected registrations");
        True(star.TryGetStarSystem<BoundaryStarSystem>("mod.a.star", out var starSystem), "original star remains addressable");
        PlanetLifecycleRuntime.EnsureFactory(factory);
        GalaxyLifecycleRuntime.EnsureGalaxy(current);

        Equal(1, componentCreations, "foreign failures do not replace component factory");
        Equal(1, planetCreations, "foreign failures do not replace planet factory");
        Equal(1, galaxyCreations, "foreign failures do not replace galaxy factory");
        Equal(1, starCreations, "foreign failures do not replace star factory");
        Equal(0, DspCore.Errors.Reports.Count, "failed registrations do not create runtime errors");
        True(factory.TryGetComponent<BoundaryComponent>(2, out _), "mod.a component remains active");
        True(factory.TryGetPlanetSystem<BoundaryPlanetSystem>("mod.a.planet", out _), "mod.a planet system remains active");
        Equal(1, DspCore.Components.GetAll().Count, "component registry retains only mod.a");
        Equal(1, DspCore.PlanetSystems.GetAll().Count, "planet registry retains only mod.a");
        Equal(1, DspCore.GalaxySystems.GetAll().Count, "galaxy registry retains only mod.a");
        Equal(1, DspCore.StarSystems.GetAll().Count, "star registry retains only mod.a");

        var peer = DspCore.Bind("mod.b", ModKind.Standard);
        peer.RegisterStarSystem("mod.b.star", _ => new BoundaryStarSystem());
        GalaxyLifecycleRuntime.EnsureGalaxy(current);
        True(star.TryGetStarSystem<BoundaryStarSystem>("mod.b.star", out var independent) && !ReferenceEquals(independent, starSystem),
            "a rejected owner can recover by choosing a distinct identity");
        True(star.TryGetStarSystem<BoundaryStarSystem>("mod.a.star", out var retained) && ReferenceEquals(starSystem, retained), "late peer preserves original state");
        True(current.TryGetGalaxySystem<BoundaryGalaxySystem>("mod.a.galaxy", out var existing) && ReferenceEquals(galaxySystem, existing), "peer registration preserves galaxy state");
        GalaxyLifecycleRuntime.ClearAllState();
        False(star.TryGetStarSystem<BoundaryStarSystem>("mod.b.star", out _), "cleanup releases the recovered owner");
        False(star.TryGetStarSystem<BoundaryStarSystem>("mod.a.star", out _), "cleanup releases the original owner");
    }

    private static void ExpectSystemBoundary<TException>(Action action, string message)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"{message}: expected {typeof(TException).Name}, got {ex.GetType().Name}: {ex.Message}");
        }

        throw new InvalidOperationException($"{message}: expected {typeof(TException).Name}, no exception thrown");
    }

    private sealed class BoundaryComponent : CoreFactoryComponent
    {
    }

    private sealed class BoundaryPlanetSystem : CorePlanetSystem
    {
    }

    private sealed class BoundaryGalaxySystem : CoreGalaxySystem
    {
        public int Updates;

        public override void Update(long time) => Updates++;
    }

    private sealed class BoundaryStarSystem : CoreStarSystem
    {
        public int Updates;

        public override void Update(long time) => Updates++;
    }
}
