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
            mod.RegisterPlanetSystem<StorageSystem>("storage");
            mod.RegisterGalaxySystem<LookupGalaxySystem>("storage");
            mod.RegisterStarSystem<LookupStarSystem>("storage");
            mod.RegisterComponent<CounterComponent>("storage", m => m.ItemId = 101);
            mod.RegisterBlueprint("storage", (_, _) => [mod == a ? 1 : 2], (_, _, _) => { });
        }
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
}
