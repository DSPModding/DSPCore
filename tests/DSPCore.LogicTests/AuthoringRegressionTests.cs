using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void InventoryDisplayLifecycle()
    {
        const string owner = "warehouse";
        int warnings = DspCore.Logger!.WarningCount;
        bool ready = false;
        try
        {
            True(InventoryDisplay.Register(owner, id => ready ? id : throw new InvalidOperationException(),
                id => ready ? id == 7 : throw new InvalidOperationException()), "register provider");
            False(InventoryDisplay.Register("other", _ => 1, _ => true), "second total would double count");
            False(InventoryDisplay.Unregister("other"), "foreign owner cannot release provider");
            for (int i = 0; i < 8; i++)
            {
                False(InventoryDisplay.HasItem(i), "ownership failure falls back");
                Equal<int?>(null, InventoryDisplay.Count(i), "count failure uses vanilla fallback");
            }
            Equal(warnings + 2, DspCore.Logger.WarningCount, "one warning per failing callback");
            ready = true;
            True(InventoryDisplay.HasItem(7), "transient failure recovers");
            Equal<int?>(7, InventoryDisplay.Count(7), "count recovers");
            True(InventoryDisplay.Register(owner, _ => 0, _ => false), "owner can replace queries");
            Equal<int?>(0, InventoryDisplay.Count(7), "zero is a valid override");
            True(InventoryDisplay.Unregister(owner), "owner releases queries");
            False(InventoryDisplay.Unregister(owner), "duplicate removal");
            False(InventoryDisplay.HasItem(7), "no owner");
            Equal<int?>(null, InventoryDisplay.Count(7), "no count override");
            True(InventoryDisplay.Register("other", _ => 1, _ => true), "next provider can register");
        }
        finally
        {
            InventoryDisplay.Unregister(owner);
            InventoryDisplay.Unregister("other");
        }
    }

    private static void FixedProtoDeclarations()
    {
        var data = new ProtoPhaseContext("mod", CoreDataPhase.Data, DspCore.ProtoRegistration);
        int id = 10;
        foreach (var type in new[] { EItemType.Unknown, EItemType.Logistics, EItemType.Defense, EItemType.Production })
        {
            var item = data.AddItem(id, "item" + id, "desc", "icon", 1101, 10, type, default, default);
            var model = data.AddBuildingModel(item, id, "prefab", [1], 302);
            Equal(type == EItemType.Unknown ? EItemType.Production : type, item.Type, "preserve explicit type");
            Equal(model.ID, item.ModelIndex, "model binding");
            True(item.CanBuild && item.IsEntity && item.BuildMode == 1 && item.ModelCount == 1 && item.BuildIndex == 302, "building fields");
            id++;
        }
        static void Invalid(Action action)
        {
            try { action(); }
            catch (ArgumentOutOfRangeException ex) when (ex.ParamName == "id") { return; }
            throw new InvalidOperationException("Expected invalid ID rejection");
        }
        var count = DspCore.ProtoRegistration.GetAll().Count;
        foreach (int bad in new[] { -1, 0, 12000 })
        {
            Invalid(() => data.AddItem(bad, "x", "", "", 0, 1, EItemType.Material, default, default));
            Invalid(() => data.AddRecipe(bad, ERecipeType.Assemble, 60, [1], [1], [2], [1], "", 0, "x"));
            Invalid(() => data.AddTech(bad, "x", "", "", "", [], [], [], 1, [], default));
        }
        var target = new ItemProto();
        foreach (int bad in new[] { -1, 0, 2048 }) Invalid(() => data.AddBuildingModel(target, bad, "x", []));
        Equal(count, DspCore.ProtoRegistration.GetAll().Count, "failed declarations leave registry unchanged");
        Equal(EItemType.Unknown, target.Type, "failed binding leaves target unchanged");
        Equal(2047, data.AddBuildingModel(target, 2047, "prefab", []).ID, "maximum valid model");
        Equal(11999, data.AddRecipe(11999, ERecipeType.Assemble, 60, [1], [1], [2], [1], "", 0, "x").ID, "maximum recipe");
        True(data.AddTech(11999, "x", "", "", "", [], [6001], [1], 1, [], default).IsLabTech, "matrix cost selects lab");
        Matrices.Register("mod", 8801, 0);
        True(data.AddTech(11998, "x", "", "", "", [], [8801], [1], 1, [], default).IsLabTech, "matrix before lab projection");
        Matrices.ResetForTests();
    }

    private static void CargoColorProjection()
    {
        var data = new ProtoPhaseContext("mod", CoreDataPhase.Data, DspCore.ProtoRegistration);
        var face = new Color(0.1f, 0.2f, 0.3f, 0.4f);
        var side = new Color(0.5f, 0.6f, 0.7f, 0.8f);
        var fixedItem = data.AddItem(11999, "fixed", "", "", 0, 1, EItemType.Material, face, side);
        var builder = data.CreateItem("stable");
        True(ReferenceEquals(builder, builder.CargoColors(side, face)), "fluent return");
        var direct = new ItemProto();
        True(ReferenceEquals(direct, direct.SetCargoColors(default, default).SetCargoColors(face, side)), "latest colors win");
        direct.ID = 88;
        LDB.items.dataArray = [fixedItem, builder.Proto, direct];
        var atlas = new IconSet();
        atlas.itemIconIndex[fixedItem.ID] = 1;
        atlas.itemIconIndex[builder.Id] = 2;
        atlas.itemIconIndex[direct.ID] = 3;
        CargoIconColors.Apply(atlas);
        var values = atlas.itemIconDescBuffer.Uploaded!;
        for (int i = 0; i < 4; i++)
        {
            Equal(face[i], values[40 + i], "fixed face");
            Equal(side[i], values[44 + i], "fixed side");
            Equal(side[i], values[80 + i], "builder face");
            Equal(face[i], values[84 + i], "builder side");
            Equal(face[i], values[120 + i], "deferred ID face");
            Equal(side[i], values[124 + i], "deferred ID side");
        }
    }

    private static void LocalizationTables()
    {
        var labels = new Dictionary<string, string> { ["zhCN"] = "机器", ["1031"] = "Maschine", ["frFR"] = " ", ["invalid"] = "?" };
        Equal(2, LocalizationTable.Register("machine", labels, "mod"), "valid languages");
        Equal(0, LocalizationTable.Register(" ", labels, "mod"), "blank key");
        Equal(1, LocalizationTable.RegisterAll(new Dictionary<string, Dictionary<string, string>>
        {
            ["second"] = labels, ["empty"] = new(), ["unknown"] = new() { ["xx"] = "?" }
        }, "mod"), "count keys with at least one translation");
        Equal("Maschine", DspCore.Resources.Translate("machine", "deDE"), "numeric LCID");
        Equal("机器", DspCore.Resources.Translate("second", "2052"), "language code");
        Equal(4, DspCore.Resources.GetLocalizations().Count, "ignored entries never registered");

        foreach (var (id, codes) in new[]
        {
            (2052, "zh-CN zh_CN zhCN zh"), (1033, "en-US en_US enUS en"),
            (1036, "fr-FR fr_FR frFR fr"), (1031, "de-DE de_DE deDE de"),
            (3082, "es-ES es_ES esES es"), (1041, "ja-JP ja-JA ja_JP jaJA ja"),
            (1042, "ko-KR ko-KO ko_KR koKO ko"), (1049, "ru-RU ru_RU ruRU ru")
        })
            foreach (var code in codes.Split(' ')) Equal(id, LocalizationLanguages.ResolveId(" " + code.ToUpperInvariant() + " "), code);

        var texts = new Dictionary<string, string> { ["a"] = "А", ["b"] = "Б", [" "] = "?", ["blank"] = "\t" };
        Equal(0, LocalizationTable.RegisterLanguage("r-uRU", texts, "mod"), "invalid separator");
        Equal(0, LocalizationTable.RegisterLanguage("xx", texts, "mod"), "unknown language");
        Equal(2, LocalizationTable.RegisterLanguage("ru-RU", texts, "mod"), "valid single-language entries");
        Equal("А", ModResources.Translate("a", "1049"), "Russian numeric lookup");
        var pack = ModResources.Pack("pack", "", typeof(Program).Assembly);
        Equal(2, pack.Text("zh_CN", texts), "scoped registration");
        Equal("pack", DspCore.Resources.GetLocalizations()[7].OwnerModGuid, "scoped owner");
        var directory = Directory.CreateDirectory(Path.Combine(BepInEx.Paths.ConfigPath, "DSPCore", "Locales"));
        File.WriteAllText(Path.Combine(directory.FullName, "locale-zh-CN.tsv"), "a\t甲");
        File.WriteAllText(Path.Combine(directory.FullName, "locale-ru-RU.tsv"), "a\tИгрок");
        LocalizationRuntime.Initialize();
        Equal("甲", pack.Translate("a", "zh"), "Chinese override");
        Equal("Игрок", pack.Translate("a", "ruRU"), "Russian override");
        Localization.Languages = [new() { lcId = 1049 }];
        Localization.strings = [[]];
        LocalizationRuntime.ApplyLanguage(0);
        Equal("Игрок", Localization.strings[0][Localization.namesIndexer["a"]], "Russian override injected");

        LocalizationTable.Register("bilingual-lcid", new Dictionary<string, string> { ["2052"] = "中", ["1033"] = "En" }, "diag-mod");
        LocalizationTable.Register("bilingual-alias", new Dictionary<string, string> { ["zh_CN"] = "中", ["en-US"] = "En" }, "diag-mod");
        LocalizationTable.Register("only-zh", new Dictionary<string, string> { ["zhCN"] = "仅中" }, "diag-mod");
        var incompleteSubjects = new List<string>();
        foreach (var issue in DspCore.Diagnostics.RunBuiltInChecks())
            if (issue.Code == "localization.language.incomplete" && issue.OwnerModGuid == "diag-mod")
                incompleteSubjects.Add(issue.Subject ?? string.Empty);
        Equal(1, incompleteSubjects.Count, "bilingual normalized LCID keys must not trigger incomplete warning");
        True(incompleteSubjects[0].StartsWith("only-zh ", StringComparison.Ordinal), "incomplete key still warned");
    }
}
