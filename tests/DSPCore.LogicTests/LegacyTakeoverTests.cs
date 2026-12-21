using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Bootstrap;
using CommonAPI.Systems.ModLocalization;
using HarmonyLib;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void CommonApiTranslationRouting()
    {
        Localization.Languages = [new() { lcId = 2052 }, new() { lcId = 1033 }, new() { lcId = 1036 }];
        Localization.namesIndexer.Add("vanilla", 0);
        Localization.strings = [["原版"], ["Vanilla"], ["Base"]];
        var harmony = new Harmony(DSPCorePlugin.PluginGuid);
        Harmony.ResetPatchesForTests();
        LocalizationModule.OriginalCalls = 0;
        try
        {
            LegacyTakeoverPatches.Install(harmony);
            Equal(0, Harmony.GetAllPatchedMethods().Count(), "core alone installs no legacy hooks");
            Chainloader.PluginInfos[LegacyPluginGuids.CommonApi] = new PluginInfo
            {
                Instance = new BaseUnityPlugin(),
                Metadata = new PluginMetadata { GUID = LegacyPluginGuids.CommonApi, Version = new Version(1, 6, 7) }
            };
            LegacyTakeoverPatches.Install(harmony);
            LocalizationModule.RegisterTranslation("unwired", "Original");
            Equal(1, LocalizationModule.OriginalCalls, "missing native projection keeps old writer");
            harmony.Patch(AccessTools.Method(typeof(Localization), nameof(Localization.LoadLanguage))!,
                postfix: new HarmonyMethod(typeof(LocalizationRuntimePatches), "LoadLanguage"));
            LegacyTakeoverPatches.Install(harmony);
            LegacyTakeoverPatches.Install(harmony);
            LocalizationModule.extraDataEntires[1033] = new ExtraLanguageData();
            LocalizationModule.extraDataEntires[1033]._modStrings.Add("early", "Earlier");
            LocalizationModule.RegisterTranslation("early", "Later");
            Equal(2, LocalizationModule.OriginalCalls, "already queued translations stay with legacy writer");
            LocalizationModule.RegisterTranslation("legacy.item", "Item", "物品", "Objet");
            LocalizationModule.RegisterTranslation("legacy.english", "English");
            LocalizationModule.RegisterTranslation("legacy.item", "Item", "物品", "Objet");
            Equal(2, LocalizationModule.OriginalCalls, "accepted calls bypass the old writer");
            Equal("物品", ModResources.Translate("legacy.item", "zh"), "core lookup");
            LocalizationRuntime.ApplyLanguage(0);
            LocalizationRuntime.ApplyLanguage(1);
            Equal(3, Localization.namesIndexer.Count, "one native slot per registered key across refreshes");
            int slot = Localization.namesIndexer["legacy.item"];
            Equal("物品", Localization.strings[0][slot], "Chinese survives switching away");
            Equal("Item", Localization.strings[1][slot], "the English row uses the same slot");
            Equal("Objet", Localization.strings[2][Localization.namesIndexer["legacy.item"]], "French projected");
            Equal("Vanilla", Localization.strings[1][0], "vanilla untouched");
            True(LegacyTranslations.RegisterEnglish(" ", "bad"), "invalid registration falls back");
            True(LegacyTranslations.RegisterEnglish("vanilla", "replacement"), "existing native key falls back");
            Equal(4, DspCore.Resources.GetLocalizations().Count, "no partial registration on fallback");
            var report = TakeoverRegistry.Default.GetDiagnostics([LegacyPluginGuids.CommonApi]).Single(d => d.IsPresent);
            Equal(TakeoverStatus.Partial, report.Status, "successful and rejected calls distinguished");
            True(report.Detail!.Contains("native"), "fallback reason retained");
        }
        finally
        {
            LegacyTakeoverPatches.Dispose();
            Harmony.ResetPatchesForTests();
            LocalizationModule.extraDataEntires.Clear();
            Chainloader.PluginInfos.Clear();
        }
    }

    private static void LegacyBuildBarRouting()
    {
        ResetBuildBarTestState(false);
        var vanilla = UIBuildMenu.protos[9, 1];
        try
        {
            var pending = new Dictionary<int, Dictionary<int, int>> { [3] = new() { [1] = 1001, [2] = 9999 } };
            True(LegacyBuildBar.SetBuildBar(3, 1, 1001, false), "early calls still queue in LDBTool");
            LegacyBuildBar.Flush(pending);
            Equal(1, pending[3].Count, "only the unresolvable entry still reaches the original writer");
            Equal(9999, pending[3][2], "original fallback value");
            Equal(1001, BuildBar.GetAll()[new BuildBarSlot(3, 1, 1)], "queued default is visible");
            Equal(1001, UIBuildMenu.protos[3, 1].ID, "queued default projected");
            False(LegacyBuildBar.SetBuildBar(3, 2, 1002, true), "immediate call bypasses original after projection");
            Equal(1002, UIBuildMenu.protos[3, 2].ID, "immediate native effect");
            True(LegacyBuildBar.SetBuildBar(13, 1, 1001, true), "LDBTool category bounds retained");
            var untouched = UIBuildMenu.protos[3, 5];
            var conflict = new Dictionary<int, Dictionary<int, int>> { [3] = new() { [5] = 2001, [1] = 1002 } };
            LegacyBuildBar.Flush(conflict);
            True(ReferenceEquals(untouched, UIBuildMenu.protos[3, 5]), "rejected batch cannot leave a phantom button");
            Equal(1001, UIBuildMenu.protos[3, 1].ID, "failed replacement cannot change the displayed item");
            Equal(2, conflict[3].Count, "failed batch stays in the original queue");
            False(BuildBar.GetAll().ContainsKey(new BuildBarSlot(3, 1, 5)), "failed batch rolls back its own additions");
            Equal(1001, BuildBar.GetAll()[new BuildBarSlot(3, 1, 1)], "existing default survives failure");
            var ids = new int[16, 13];
            ids[3, 1] = 2001;
            ids[4, 1] = 1001;
            ids[4, 2] = 9999;
            LegacyBuildBar.BeforePostLoad(ref ids, new ItemProto[16, 13], new bool[16], false, false, out var original);
            Equal(0, ids[3, 1], "old tier-two projector cannot see accepted category");
            Equal(1001, ids[4, 1], "a partially unsupported category remains wholly legacy");
            Equal(2001, BuildBar.GetAll()[new BuildBarSlot(3, 2, 1)], "upper row shares core registry");
            Equal(3, BuildBar.GetAll().Count, "no stray defaults");
            GameMain.history!.unlockedItems.Add(2001);
            True(BuildBarRuntime.ExtraUnlocked(3), "projected item unlocks the core category");
            False(BuildBarRuntime.ExtraUnlocked(4), "unsupported category absent from core projection");
            ids[7, 2] = 1001;
            LegacyBuildBar.AfterPostLoad(ref ids, original);
            Equal(2001, ids[3, 1], "legacy duplicate check still sees its original declaration");
            Equal(1001, ids[7, 2], "new registration during legacy callback survives cleanup");
            var replacement = new int[16, 13];
            ids = replacement;
            LegacyBuildBar.AfterPostLoad(ref ids, original);
            True(ReferenceEquals(replacement, ids), "stale finalizer leaves a replacement table untouched");
            True(ReferenceEquals(vanilla, UIBuildMenu.protos[9, 1]), "unrelated vanilla slot unchanged");
        }
        finally { TakeoverRegistry.Default.Reset(); }
    }

    private interface ILegacyHandler
    {
        void Import(BinaryReader reader);
        void Export(BinaryWriter writer);
        void IntoOtherSave();
    }

    private sealed class DualHandler : ICoreSaveHandler, ILegacyHandler
    {
        public int Exports, Resets;
        public readonly List<int> Values = new();
        public void Import(BinaryReader reader) { Values.Add(reader.ReadInt32()); }
        public void Export(BinaryWriter writer) { writer.Write(7); Exports++; }
        public void IntoOtherSave() => Resets++;
    }

    private sealed class LegacySettings(ILegacyHandler handler)
    {
        public ILegacyHandler mod = handler;
        public CoreLoadOrder loadOrder = CoreLoadOrder.Postload;
    }

    private static void LegacySaveRouting()
    {
        var shared = new DualHandler();
        var other = new DualHandler();
        var entries = new Dictionary<string, LegacySettings> { ["a"] = new(shared), ["b"] = new(other) };
        try
        {
            LegacySaveHandlers.Attach(entries, typeof(LegacySettings), typeof(ILegacyHandler));
            DspCore.Saves.Register("a", shared);
            True(entries.ContainsKey("a"), "no implicit migration without import opt-in");
            DspCore.Saves.Register("a", shared, CoreLoadOrder.Preload, new(shared.Import));
            True(entries.ContainsKey("a"), "different import phase remains legacy");
            DspCore.Saves.Register("a", shared, legacyDspModSaveImport: new(shared.Import) { FileKey = "other" });
            True(entries.ContainsKey("a"), "different source key remains legacy");
            DspCore.Saves.Register("a", shared, legacyDspModSaveImport: new(shared.Import));
            False(entries.ContainsKey("a"), "exact callback already owned by DSPCore");
            True(ReferenceEquals(entries["b"].mod, other), "unrelated legacy handler retained");
            WriteLegacy("shared", ("a", 6), ("b", 8));
            LoadSlot("shared");
            SequenceEqual(new[] { 6 }, shared.Values, "first load imports the opted-in file key exactly once");
            SaveRuntime.OnSave("shared");
            using var writer = new BinaryWriter(new MemoryStream());
            foreach (var entry in entries.Values) entry.mod.Export(writer);
            Equal(1, shared.Exports, "one export across both registries");
            Equal(1, other.Exports, "legacy owner still exports");
            LoadSlot("shared");
            SequenceEqual(new[] { 6, 7 }, shared.Values, "the native export supersedes the still-present legacy payload");
            Equal(0, other.Values.Count, "the core loader never consumes another legacy handler's block");
            LoadSlot("empty");
            foreach (var entry in entries.Values) entry.mod.IntoOtherSave();
            Equal(1, shared.Resets, "missing block resets the shared handler once");
            Equal(1, other.Resets, "unrelated legacy handler resets once");
            DspCore.Saves.Remove("a");
            True(ReferenceEquals(entries["a"].mod, shared), "unregistration restores the old writer");
            DspCore.Saves.Register("a", other, legacyDspModSaveImport: new(other.Import));
            True(ReferenceEquals(entries["a"].mod, shared), "unrelated replacement restores legacy ownership");
            DspCore.Saves.Register("a", shared, legacyDspModSaveImport: new(shared.Import));
            LegacySaveHandlers.Detach();
            True(ReferenceEquals(entries["a"].mod, shared), "teardown restores handler");
        }
        finally
        {
            LegacySaveHandlers.Detach();
            TakeoverRegistry.Default.Reset();
        }
    }
}
