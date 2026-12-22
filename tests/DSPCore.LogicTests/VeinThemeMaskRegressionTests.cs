using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void VeinSlotOrderAndNormalizationRegression()
    {
        var a = DspCore.Bind(" A ", ModKind.Standard);
        var b = DspCore.Bind("B", ModKind.Standard);
        Reject<ArgumentException>(() => a.CreateVein(" ", 1, VeinCategory.Normal, default));
        Reject<ArgumentException>(() => a.CreateVein("B:ore", 1, VeinCategory.Normal, default));
        Reject<ArgumentException>(() => a.CreateVein("A: ", 1, VeinCategory.Normal, default));
        Reject<ArgumentException>(() => a.CreateVein("ore", 1, VeinCategory.Normal, default).Name(" "));
        Reject<ArgumentOutOfRangeException>(() => a.CreateVein("ore", 0, VeinCategory.Normal, default));
        Reject<ArgumentOutOfRangeException>(() => a.CreateVein("ore", 12000, VeinCategory.Normal, default));
        Reject<ArgumentOutOfRangeException>(() => a.CreateVein("ore", 1101, default, default));
        Reject<ArgumentOutOfRangeException>(() => a.CreateVein("ore", 1101, (VeinCategory)3, default));
        var draft = a.CreateVein(" ore ", 1101, VeinCategory.Normal, default).Name(" Ore ");
        Reject<ArgumentOutOfRangeException>(() => draft.Model(ModelProto.MAX_ARRAY_SIZE - 1, 2));
        Reject<ArgumentOutOfRangeException>(() => draft.Model(1, int.MaxValue));
        Reject<ArgumentOutOfRangeException>(() => draft.MiningTime(0));
        Reject<ArgumentOutOfRangeException>(() => draft.CircleRadius(float.NaN));
        Reject<ArgumentNullException>(() => draft.Configure(null!));
        Equal(0, Veins.GetAll().Count, "invalid declarations leave no allocation behind");
        int ore = draft.Register();
        Equal(15, ore, "first dynamic vein uses slot 15");
        var descriptor = Veins.GetAll().Single().Descriptor;
        Equal("ore", descriptor.Id, "descriptor id is trimmed");
        Equal("A", descriptor.OwnerModGuid, "descriptor owner is trimmed");
        Equal("Ore", descriptor.Name, "name key is trimmed");
        True(a.TryGetVeinId(" ore ", out int lookup) && lookup == ore, "lookup trims local key");
        True(ProtoIds.TryGetVeinId(" A : ore ", out int qualified) && qualified == ore, "qualified lookup normalizes fragments");
        True(ProtoIds.TryGetVeinId(" ore ", out int unique) && unique == ore, "unique short lookup");
        False(b.TryGetVeinId("A:ore", out _), "scoped lookup rejects a foreign prefix");
        var theme = new ThemeProto().SetVeinDistribution(ore, 2, 1, 1).SetRareVein(ore, 1, 0, 0, 1);
        Equal(16, b.CreateVein("ore", 1102, VeinCategory.Rare, default).Name("Other").Register(), "other owner has its own slot");
        Equal(ore, a.CreateVein("ore", 1103, VeinCategory.Normal, default).Name("Updated").Register(), "replacing a declaration preserves its ID");
        True(theme.VeinSpot[ore - 1] == 2 && theme.RareVeins[0] == ore, "theme keeps dynamic ID");
    }

    private static void VeinAnimationVanillaIsolationRegression()
    {
        VeinRuntime.ResetForTests();
        DspCore.Veins.ResetForTests();
        LDB.veins.dataArray = Enumerable.Range(1, 14).Select(id => new VeinProto { ID = id, Name = "V" + id }).ToArray();

        int customId = DspCore.Bind("mod.test", ModKind.Standard)
            .CreateVein("aluminum", 1101, VeinCategory.Normal, new Color32(140, 155, 170, 255)).Name("Aluminum").Description("Al").Model(1).Register();
        VeinRuntime.Apply();

        True(VeinRuntime.ShaderColor(1) == null, "untinted iron retains vanilla shading");
        Equal((byte)140, VeinRuntime.ShaderColor(customId)!.Value.r, "the shader palette is indexed by vein ID");
        DspCore.Bind("test.tint", ModKind.Standard).SetVeinColor(EVeinType.Copper, new Color32(1, 2, 3, 255));
        VeinRuntime.Apply();
        True(VeinRuntime.ShaderColor(1) == null, "copper override leaves iron alone");
        Equal((byte)3, VeinRuntime.ShaderColor(2)!.Value.b, "explicit copper override");
        True(VeinRuntime.ShaderColor(64) == null, "invalid slot cannot read beyond palette");
        Equal(0, VeinRuntime.GetMiningItem(null), "detail scan null-protects sparse vein slots");
    }

    private static void ThemeRareVeinProjectionRegression()
    {
        VeinRuntime.ResetForTests();
        DspCore.Veins.ResetForTests();
        DspCore.PlanetThemes.ResetForTests();
        LDB.veins.dataArray = Enumerable.Range(1, 14).Select(id => new VeinProto { ID = id, Name = "V" + id }).ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(MappingPath)!);
        File.WriteAllText(MappingPath, "Vein\tmod.test\trare63\t63\n");
        var mod = DspCore.Bind("mod.test", ModKind.Standard);
        int rareVein = mod.CreateVein("rare63", 1102, VeinCategory.Rare, new Color32(1, 2, 3, 255)).Name("Rare63").Register();
        Equal(VeinRegistry.MaxVeinId, rareVein, "saved rare vein reaches the maximum custom slot");
        VeinRuntime.Apply();

        Equal(63, VeinRuntime.NextDetailVeinId(14), "last rare slot follows vanilla rare veins despite gaps");
        Equal(64, VeinRuntime.NextDetailVeinId(63), "last rare slot terminates the list");
        Equal(rareVein, mod.CreateVein("rare63", 1102, VeinCategory.Normal, new Color32(1, 2, 3, 255)).Register(),
            "reclassification preserves the slot");
        True(VeinRuntime.IsRareDetailVein(63), "the new category takes effect with the next projection");
        VeinRuntime.Apply();
        Equal(62, VeinRuntime.NextPlanetNormalIndex(5), "the last slot is reachable as a zero-based normal index");
        Equal(63, VeinRuntime.NextPlanetNormalIndex(62), "normal iteration ends before indexing slot 64");
        Equal(7, VeinRuntime.NextDetailVeinId(63), "star order returns from the last normal slot to oil");
        Equal(64, VeinRuntime.NextDetailVeinId(14), "a reclassified vein leaves the rare section");

        var projected = new ThemeProto { ID = 1, VeinSpot = new int[14], VeinCount = new float[14], VeinOpacity = new float[14] };
        var unprojected = new ThemeProto { ID = 2, VeinSpot = new int[14], VeinCount = new float[14], VeinOpacity = new float[14] };
        var padded = new ThemeProto { ID = 3, VeinSpot = new int[14], VeinCount = new float[14], VeinOpacity = new float[14] };
        LDB.themes.dataArray = new[] { projected, unprojected, padded };

        mod.ModifyPlanetTheme(1, theme => theme.SetRareVein(63, 0.5f, 1f, 2f, 1.5f));
        mod.ModifyPlanetTheme(2, theme => theme.SetRareVein(62, 0.4f, 1f, 2f, 1f));
        mod.ModifyPlanetTheme(3, theme =>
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
        hidden.productionMask = 0x40000 | 64;
        hidden.consumptionMask = 0x80000 | 16 | 32 | 64 | 256;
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
        var mod = DspCore.Bind("mod.test", ModKind.Standard);
        mod.CreateVein("added", addedMine.ID, VeinCategory.Normal, new Color32(10, 20, 30, 255)).Name("Added").Register();
        mod.ModifyPlanetTheme(1, themeProto =>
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
        foreach (var (type, bit) in new[] { (ERecipeType.Fractionate, 8), (ERecipeType.Research, 2), ((ERecipeType)GameEnums.CustomRecipeTypeValue, 2) })
        {
            recipe.Type = type;
            ProtoRegistrationRuntime.RebuildDerivedCaches();
            Equal(bit, newResult.productionMask, "type change replaces output source, projected type retains research");
            Equal(bit, newMatrix.consumptionMask, "input demand follows the same recipe change");
            Equal(type, recipe.Type, "mask rebuild restores the displayed type");
        }

        // A gas giant and a recipe can supply the same item. Removing one source keeps the other.
        recipe.Results = [newGas.ID];
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        Equal(130, newGas.productionMask, "gas harvesting and research production coexist");
        Equal(0, newResult.productionMask, "former research output loses its last source");
        LDB.recipes.dataArray = [];
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        Equal(128, newGas.productionMask, "removing recipe preserves gas harvesting");
        Equal(0, newMatrix.consumptionMask, "removed recipe no longer consumes ingredients");
        Equal(4, addedMine.productionMask, "independent custom mine survives cleanup");
    }
}
