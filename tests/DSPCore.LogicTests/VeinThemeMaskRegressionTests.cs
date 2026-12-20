using System;
using System.Linq;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void VeinSlotOrderAndNormalizationRegression()
    {
        var slots = new VeinRegistry();
        var descriptor = new VeinDescriptor(" ore ", " A ", null!, null!, 1101);
        Equal("ore", descriptor.Id, "descriptor id is trimmed");
        Equal("A", descriptor.OwnerModGuid, "descriptor owner is trimmed");
        Equal("ore", descriptor.Name, "name falls back to the trimmed id");
        int ore = slots.Register(descriptor);
        Equal(VeinRegistry.VanillaVeinTypeCount, ore, "first dynamic vein uses slot 15");

        NamedSaveExpect<ArgumentException>(() => slots.Register(new VeinDescriptor(" ", "A", "x", "", 1)), "blank id rejected");
        NamedSaveExpect<ArgumentException>(() => slots.Register(new VeinDescriptor("B: ore ", "A", "x", "", 1)), "foreign owner prefix rejected");
        NamedSaveExpect<ArgumentException>(() => slots.Register(new VeinDescriptor("A:   ", "A", "x", "", 1)), "empty local key rejected");
        True(slots.TryGetVeinId(" A ", " ore ", out int lookup) && lookup == ore, "lookup trims owner and key");
        True(slots.TryGetVeinId("A", "A: ore ", out int qualified) && qualified == ore, "qualified lookup normalizes fragments");
        True(slots.TryGetVeinId(null!, " ore ", out int unique) && unique == ore, "unique unqualified lookup after trim");
        False(slots.TryGetVeinId("B", "A:ore", out int foreignOwner) && foreignOwner != 0, "owner-qualified lookup rejects foreign prefix");

        slots.Register(new VeinDescriptor("ore", "B", "Other", "", 1102));
        False(slots.TryGetVeinId("", "ore", out int ambiguous), "ambiguous short lookup fails");
        Equal(0, ambiguous, "ambiguous lookup clears id");
        True(slots.TryGetVeinId("A", "ore", out int ownerA) && ownerA == ore, "explicit owner resolves ambiguity");

        var fixedFirst = new VeinRegistry();
        Equal(15, fixedFirst.Register(new VeinDescriptor("early", "M", "Early", "", 1103) { FixedVeinId = 15 }), "fixed declaration claims requested slot");
        Equal(16, fixedFirst.Register(new VeinDescriptor("dynamic", "M", "Dynamic", "", 1104)), "dynamic allocation skips prior fixed slot");

        var returned = new VeinRegistry();
        returned.Register(new VeinDescriptor("fixed", "M", "Fixed", "", 1105) { FixedVeinId = 20 });
        Equal(15, returned.Register(new VeinDescriptor("dynamic", "M", "Dynamic", "", 1106)), "dynamic allocation starts at 15 before a higher fixed slot");
        Equal(15, returned.Register(new VeinDescriptor("dynamic", "M", "Dynamic", "", 1106) { PreferredVeinId = 20 }),
            "re-registration keeps the already returned dynamic id");
        bool rejected = false;
        try
        {
            returned.Register(new VeinDescriptor("late", "N", "Late", "", 1107) { FixedVeinId = 15 });
        }
        catch (InvalidOperationException ex)
        {
            rejected = true;
            Contains(ex.Message, "M:dynamic", "fixed conflict names the earlier dynamic owner");
            Contains(ex.Message, "N:late", "fixed conflict names the late claimant");
        }
        True(rejected, "fixed claim cannot take an already returned dynamic slot");
        True(returned.TryGetVeinId("M", "dynamic", out int kept) && kept == 15, "returned dynamic id remains stable");
        True(returned.TryGetVeinId("M", "fixed", out int fixedId) && fixedId == 20, "unrelated fixed slot remains stable");
        False(returned.TryGetVeinId("N", "late", out _), "rejected fixed declaration leaves no mapping behind");
    }

    private static void VeinAnimationVanillaIsolationRegression()
    {
        VeinRuntime.ResetForTests();
        DspCore.Veins.ResetForTests();
        LDB.veins.dataArray = Enumerable.Range(1, 14).Select(id => new VeinProto { ID = id, Name = "V" + id }).ToArray();

        int customId = Veins.AddVein("aluminum", "mod.test", "Aluminum", "Al", 1101,
            new Color32(140, 155, 170, 255), modelIndex: 1);
        VeinRuntime.Apply();

        var iron = new VeinData { type = EVeinType.Iron, modelIndex = 1 };
        var copper = new VeinData { type = EVeinType.Copper, modelIndex = 2 };
        var crystal = new VeinData { type = EVeinType.Fractal, modelIndex = 4 };
        var custom = new VeinData { type = (EVeinType)customId, modelIndex = 1 };

        Equal((uint)EVeinType.Iron, VeinRuntime.VeinDataToAnimDataState(iron), "vanilla iron keeps its type animation state");
        Equal((uint)EVeinType.Copper, VeinRuntime.VeinDataToAnimDataState(copper), "vanilla copper keeps its type animation state");
        Equal((uint)EVeinType.Fractal, VeinRuntime.VeinDataToAnimDataState(crystal), "vanilla crystal keeps its type state");
        Equal((255u << 24) | (170u << 16) | (155u << 8) | 140u, VeinRuntime.VeinDataToAnimDataState(custom),
            "custom vein still packs its own color");

        DspCore.Bind("test.tint", ModKind.Standard).SetVeinColor(EVeinType.Copper, new Color32(1, 2, 3, 255));
        VeinRuntime.Apply();
        Equal((uint)EVeinType.Iron, VeinRuntime.VeinDataToAnimDataState(iron), "tinting one vanilla ore does not affect others");
        Equal(0xff030201u, VeinRuntime.VeinDataToAnimDataState(copper), "explicitly tinted vanilla ore uses its override color");
        Equal((uint)EVeinType.Fractal, VeinRuntime.VeinDataToAnimDataState(crystal), "crystal color slots stay on type state");
        Equal(0, VeinRuntime.GetMiningItem(null), "detail scan null-protects sparse vein slots");
    }

    private static void ThemeRareVeinProjectionRegression()
    {
        VeinRuntime.ResetForTests();
        DspCore.Veins.ResetForTests();
        DspCore.PlanetThemes.ResetForTests();
        LDB.veins.dataArray = Enumerable.Range(1, 14).Select(id => new VeinProto { ID = id, Name = "V" + id }).ToArray();
        int fixedVein = Veins.AddVein("rare63", "mod.test", "Rare63", "", 1102,
            new Color32(1, 2, 3, 255), fixedVeinId: VeinRegistry.MaxVeinId);
        Equal(VeinRegistry.MaxVeinId, fixedVein, "fixed rare vein reaches the maximum custom slot");
        VeinRuntime.Apply();

        var projected = new ThemeProto { ID = 1, VeinSpot = new int[14], VeinCount = new float[14], VeinOpacity = new float[14] };
        var unprojected = new ThemeProto { ID = 2, VeinSpot = new int[14], VeinCount = new float[14], VeinOpacity = new float[14] };
        var padded = new ThemeProto { ID = 3, VeinSpot = new int[14], VeinCount = new float[14], VeinOpacity = new float[14] };
        LDB.themes.dataArray = new[] { projected, unprojected, padded };

        PlanetThemes.ModifyTheme(1, "mod.test", theme => theme.SetRareVein(63, 0.5f, 1f, 2f, 1.5f));
        PlanetThemes.ModifyTheme(2, "mod.test", theme => theme.SetRareVein(62, 0.4f, 1f, 2f, 1f));
        PlanetThemes.ModifyTheme(3, "mod.test", theme =>
        {
            theme.RareVeins = new[] { 1, 62, 2 };
            theme.RareSettings = new[] { 0.1f, 0.2f, 0.3f, 0.4f };
        });

        PlanetThemeRuntime.Apply();

        Equal(63, projected.VeinSpot.Length, "rare vein 63 expands theme distribution arrays beyond vanilla 15");
        Equal(0, projected.VeinSpot[62], "expanded distribution slot is zero initialized");
        SequenceEqual(new[] { 63 }, projected.RareVeins, "projected rare vein 63 is preserved");
        SequenceEqual(new[] { 0.5f, 1f, 2f, 1.5f }, projected.RareSettings, "projected rare vein settings stay aligned");

        Equal(0, unprojected.RareVeins.Length, "unprojected rare vein 62 is removed");
        Equal(0, unprojected.RareSettings.Length, "unprojected rare settings are removed");
        Equal(63, unprojected.VeinSpot.Length, "modified theme still covers the projected custom vein bound");

        SequenceEqual(new[] { 1, 2 }, padded.RareVeins, "unprojected rare entry is removed from the middle of the table");
        SequenceEqual(new[] { 0.1f, 0.2f, 0.3f, 0.4f, 0f, 0f, 0f, 0f }, padded.RareSettings,
            "surviving rare settings stay aligned and missing tuples are padded");
        Equal(63, padded.VeinSpot.Length, "padded rare theme expands distribution arrays for projected veins");
    }

    private static void ProductionMaskRebuildRegression()
    {
        var oldResult = new ItemProto { ID = 1001, Name = "old-result", prefabDesc = new PrefabDesc() };
        var newResult = new ItemProto { ID = 1002, Name = "new-result", prefabDesc = new PrefabDesc() };
        var oldMine = new ItemProto { ID = 1003, Name = "old-mine", prefabDesc = new PrefabDesc() };
        var newMine = new ItemProto { ID = 1004, Name = "new-mine", prefabDesc = new PrefabDesc() };
        var addedMine = new ItemProto { ID = 1005, Name = "added-mine", prefabDesc = new PrefabDesc() };
        var oldWater = new ItemProto { ID = 1006, Name = "old-water", prefabDesc = new PrefabDesc() };
        var newWater = new ItemProto { ID = 1007, Name = "new-water", prefabDesc = new PrefabDesc() };
        var oldGas = new ItemProto { ID = 1008, Name = "old-gas", prefabDesc = new PrefabDesc() };
        var newGas = new ItemProto { ID = 1009, Name = "new-gas", prefabDesc = new PrefabDesc() };
        var oldMatrix = new ItemProto { ID = 1010, Name = "old-matrix", prefabDesc = new PrefabDesc() };
        var newMatrix = new ItemProto { ID = 1011, Name = "new-matrix", prefabDesc = new PrefabDesc() };
        var hidden = new ItemProto { ID = 1012, Name = "hidden", prefabDesc = new PrefabDesc() };
        hidden.productionMask = 0x40000;
        hidden.consumptionMask = 0x80000;
        LDB.items.dataArray = new[]
        {
            oldResult, newResult, oldMine, newMine, addedMine, oldWater, newWater,
            oldGas, newGas, oldMatrix, newMatrix, hidden
        };

        var recipe = new RecipeProto
        {
            ID = 2001,
            Name = "recipe",
            Type = ERecipeType.Assemble,
            Items = new[] { oldMatrix.ID },
            ItemCounts = new[] { 1 },
            Results = new[] { oldResult.ID },
            ResultCounts = new[] { 1 },
            TimeSpend = 60
        };
        LDB.recipes.dataArray = new[] { recipe };
        var vein = new VeinProto { ID = 1, Name = "vanilla-vein", MiningItem = oldMine.ID };
        LDB.veins.dataArray = new[] { vein };
        var theme = new ThemeProto
        {
            ID = 1,
            PlanetType = EPlanetType.Gas,
            GasItems = new[] { oldGas.ID },
            GasSpeeds = new[] { 1f },
            WaterItemId = oldWater.ID
        };
        LDB.themes.dataArray = new[] { theme };
        var tech = new TechProto { ID = 3001, Name = "tech", Items = new[] { oldMatrix.ID }, ItemPoints = new[] { 1 } };
        LDB.techs.dataArray = new[] { tech };

        ProtoRegistrationRuntime.RebuildDerivedCaches();
        Equal(1, oldResult.productionMask, "first rebuild sets recipe production bit");
        Equal(1, oldMatrix.consumptionMask, "tech ingredients alone are not lab matrices");
        Equal(4, oldMine.productionMask, "first rebuild sets vein mining bit");
        Equal(4, oldWater.productionMask, "first rebuild sets water production bit");
        Equal(128, oldGas.productionMask, "first rebuild sets gas production bit");
        Equal(0x40000, hidden.productionMask, "third-party production bits survive");
        Equal(0x80000, hidden.consumptionMask, "third-party consumption bits survive");

        recipe.Items = new[] { newMatrix.ID };
        recipe.Results = new[] { newResult.ID };
        tech.Items = new[] { newMatrix.ID };
        vein.MiningItem = newMine.ID;
        Veins.AddVein("added", "mod.test", "Added", "", addedMine.ID, new Color32(10, 20, 30, 255), fixedVeinId: 20);
        PlanetThemes.ModifyTheme(1, "mod.test", themeProto =>
        {
            themeProto.SetGasGiantResources(new[] { newGas.ID }, new[] { 1f });
            themeProto.WaterItemId = newWater.ID;
        });

        ProtoRegistrationRuntime.RebuildDerivedCaches();
        Equal(2, ItemProto.InitProductionMaskCalls, "production mask rebuild runs after vein and theme projection");
        Equal(0, oldResult.productionMask, "replaced recipe result loses stale production bit");
        Equal(1, newResult.productionMask, "new recipe result gains production bit");
        Equal(0, oldMatrix.consumptionMask, "replaced ingredient loses stale recipe and matrix bits");
        Equal(1, newMatrix.consumptionMask, "new ingredient gains recipe consumption bit");
        Equal(0, oldMine.productionMask, "replaced vein mining item loses stale bit");
        Equal(4, newMine.productionMask, "replacement vanilla vein item gains mining bit");
        Equal(4, addedMine.productionMask, "new custom vein mining item gets mining bit after vein projection");
        Equal(0, oldWater.productionMask, "replaced water item loses stale bit");
        Equal(4, newWater.productionMask, "theme-modified water item gets water bit after theme projection");
        Equal(0, oldGas.productionMask, "replaced gas item loses stale bit");
        Equal(128, newGas.productionMask, "theme-modified gas item gets gas bit after theme projection");
        Equal(0x40000, hidden.productionMask, "third-party production bits survive mask rebuild");
        Equal(0x80000, hidden.consumptionMask, "third-party consumption bits survive mask rebuild");
        recipe.Type = ERecipeType.Fractionate;
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        Equal(8, newResult.productionMask, "fractionation replaces ordinary production");
        recipe.Type = ERecipeType.Research;
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        Equal(2, newResult.productionMask, "research replaces fractionation production");
        Equal(2, newMatrix.consumptionMask, "research replaces fractionation consumption");
        recipe.Type = (ERecipeType)GameEnums.CustomRecipeTypeValue;
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        Equal(2, newResult.productionMask, "projected recipe keeps base production bit");
        Equal(GameEnums.CustomRecipeTypeValue, (int)recipe.Type, "custom projection survives mask rebuild");
    }
}
