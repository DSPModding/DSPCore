using System;
using System.Linq;
using System.IO;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private sealed class StorageSystem : CorePlanetSystem
    {
        internal int Value;
        public override void Export(BinaryWriter writer) => writer.Write(Value);
        public override void Import(BinaryReader reader) => Value = reader.ReadInt32();
    }

    private static void LocalRegistrationIsolation()
    {
        var a = DspCore.Bind("first", ModKind.Standard);
        var b = DspCore.Bind("second", ModKind.Standard);
        foreach (var mod in new[] { a, b })
        {
            mod.RegisterItemType("part", "Part");
            mod.RegisterRecipeType("craft", "Craft");
            mod.RegisterPlanetSystem<StorageSystem>("storage");
            mod.RegisterGalaxySystem<LookupGalaxySystem>("storage");
            mod.RegisterStarSystem<LookupStarSystem>("storage");
            mod.RegisterComponent<CounterComponent>("storage", m => m.ItemId = 101);
            mod.RegisterBlueprint("storage", (_, _) => [mod == a ? 1 : 2], (_, _, _) => { });
        }
        True(a.GetOrAssignItemTypeRuntimeId("part") != b.GetOrAssignItemTypeRuntimeId("part"), "separate item types");
        True(a.GetOrAssignRecipeTypeRuntimeId("craft") != b.GetOrAssignRecipeTypeRuntimeId("craft"), "separate recipe types");
        var factory = CreateFactory(31, 2, 101, 501);
        PlanetLifecycleRuntime.EnsureFactory(factory);
        True(a.TryGetPlanetSystem<StorageSystem>(factory, "storage", out var first), "first planet instance");
        True(b.TryGetPlanetSystem<StorageSystem>(factory, "storage", out var second) && !ReferenceEquals(first, second), "independent planet instances");
        False(factory.TryGetPlanetSystem<StorageSystem>("storage", out _), "ambiguous unscoped lookup");
        first.Value = 42;
        second.Value = 87;
        PlanetLifecycleRuntime.Initialize();
        var handler = DspCore.Saves.GetAll().Single(r => r.ModGuid == "DSPCore.PlanetLifecycle").Handler;
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) handler.Export(writer);
        stream.Position = 0;
        using (var reader = new BinaryReader(stream)) handler.Import(reader);
        PlanetLifecycleRuntime.EnsureFactory(factory);
        True(a.TryGetPlanetSystem<StorageSystem>(factory, "storage", out var loadedA) && loadedA != first && loadedA.Value == 42, "first owner's saved storage");
        True(b.TryGetPlanetSystem<StorageSystem>(factory, "storage", out var loadedB) && loadedB != second && loadedB.Value == 87, "second owner's saved storage");
        var star = new StarData { id = 1 };
        var galaxy = new GalaxyData { stars = [star] };
        GalaxyLifecycleRuntime.EnsureGalaxy(galaxy);
        True(a.TryGetStarSystem<LookupStarSystem>(star, "storage", out var s1) && b.TryGetStarSystem<LookupStarSystem>(star, "storage", out var s2) && s1 != s2, "distinct stars");
        True(a.TryGetGalaxySystem<LookupGalaxySystem>(galaxy, "storage", out var g1) && b.TryGetGalaxySystem<LookupGalaxySystem>(galaxy, "storage", out var g2) && g1 != g2, "distinct galaxies");
        EntityLifecycleRuntime.AttachComponents(factory, 2, new PrefabDesc { modelIndex = 501 }, 0);
        True(a.TryGetComponent<CounterComponent>(factory, 2, "storage", out var ca) && b.TryGetComponent<CounterComponent>(factory, 2, "storage", out var cb) && ca != cb, "distinct components");
        var data = new BuildingParameters();
        BuildingParameterRuntime.AddCopiedBlocks(ref data, 2, factory);
        var blocks = BuildingParameterRuntime.ReadBlocks(data.parameters).ToDictionary(x => x.BlockId);
        Equal(1, blocks["first:storage"].Data.Single(), "first blueprint owner");
        Equal(2, blocks["second:storage"].Data.Single(), "second blueprint owner");
        False(DspCore.Blueprints.TryGet("storage", out _), "ambiguous legacy block");
    }

    private static void CompleteRecipeOrNothing()
    {
        LDB.items.dataArray = [new ItemProto { ID = 1101, Name = "iron" }];
        var original = new TechProto { ID = 1001, UnlockRecipes = [99] };
        LDB.techs.dataArray = [original];
        var mod = DspCore.Bind("workshop", ModKind.Standard);
        mod.CreateProtos(data =>
        {
            Reject<InvalidOperationException>(() => data.CloneBuilding("not-a-building", 1101));
            False(data.TryGetItem("not-a-building", out _), "invalid building leaves no item");
            Reject<InvalidOperationException>(() => data.GetTech("typo"));
            False(data.TryGetTech("typo", out _), "optional reference may be absent");
            data.CreateRecipe("bad-input", ERecipeType.Assemble, 1, [new(1101), new("typo")], [new("gear")]).UnlockByTech(1001).RecipeType("bad", "Bad");
            data.CreateRecipe("bad-output", ERecipeType.Assemble, 1, [new(1101)], [new("gear"), new(11999)]);
            data.CreateRecipe("rolling", ERecipeType.Assemble, 1, [new(1101)], [new("gear")]);
            var gear = data.CreateItem("gear", EItemType.Material, 50, "gear.png", "gear", 1801);
            data.CreateRecipe("casting", ERecipeType.Assemble, 1, [new(1101)], [new(gear)]);
            data.CreateRecipe("blocked", ERecipeType.Assemble, 1, [new(1101)], [new(gear)]).UnlockByTech("dependent");
            data.CreateTech("dependent", ResearchCost.Hash(60, new ItemAmount(1101))).PreTech("bad-tech");
            data.CreateTech("bad-tech", ResearchCost.Hash(60, new ItemAmount(1101), new ItemAmount("missing")));
        });
        foreach (var phase in new[] { CoreDataPhase.Data, CoreDataPhase.DataUpdates, CoreDataPhase.DataFinalFixes })
            ProtoRegistrationRuntime.ApplyPhase(phase);
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        SequenceEqual(new[] { 99 }, original.UnlockRecipes, "failed recipe leaves vanilla unlocks intact");
        False(ProtoIds.TryGetTechId("workshop:dependent", out _), "rejected prerequisite cascades");
        False(GameEnums.GetRecipeTypes().Any(), "no type binding to a rejected recipe");
        SequenceEqual(new[] { "casting", "rolling" }, LDB.recipes.dataArray.Select(r => r.Name).OrderBy(n => n), "only complete recipes with independent names");
        True(LDB.recipes.dataArray.All(r => r.GridIndex == 1801), "late products inherit layout");
        False(ProtoIds.TryGetRecipeId("workshop:bad-input", out _), "no rejected key");
        False(ProtoIds.TryGetTechId("workshop:bad-tech", out _), "missing matrix rejects research");
    }

    private static void TabOwnershipAndPosition()
    {
        var a = DspCore.Bind("first", ModKind.Standard);
        var first = a.RegisterTab("z", "ui/page");
        a.RegisterTab("a", "second");
        Equal("ui/page", DspCore.Tabs.GetAll().First().Title, "first registration, literal title");
        Reject<ArgumentException>(() => DspCore.Bind("second", ModKind.Standard).RegisterTab("first:z", "spoof"));
        True(TabSlot.TryGet("first:z", out var resolved) && resolved == first, "qualified lookup");
    }
}
