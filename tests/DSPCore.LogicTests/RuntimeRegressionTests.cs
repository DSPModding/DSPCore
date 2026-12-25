using System;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using System.Text;
using DSPCore;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ParallelFactoryTicks()
    {
        var factory = CreateFactory(31, 2, 101, 501);
        var other = CreateFactory(32, 2, 101, 501);
        var owner = DspCore.Bind("owner", ModKind.Standard);
        owner.RegisterComponent<CleanupProbe>("first", m => m.ItemId = 101);
        EntityLifecycleRuntime.AttachComponents(factory, 2, new PrefabDesc { modelIndex = 501 }, 0);
        True(factory.TryGetComponent<CleanupProbe>(2, out var component), "production participant attached");
        var sequence = new System.Collections.Generic.List<string>();
        using var before = owner.OnBeforeFactoryTick((f, t, active) => sequence.Add($"pre:{f.planet!.id}:{active}"));
        using var after = owner.OnFactoryTick((f, t, active) => sequence.Add($"after:{f.planet!.id}:{t}"));
        using var output = owner.OnAfterLabOutput((f, t) => sequence.Add($"output:{f.planet!.id}"));
        PlanetFactory[] factories = [factory, other];
        void Task(int phase, int ordinal, int count = 2) =>
            PlanetLifecycleRuntimePatches.MainThreadPhase(phase, ordinal, count, factories, 2, other, 11);
        var tasks = (int[])PlanetLifecycleRuntimePatches.TaskValues(typeof(EGameLogicTask));
        SequenceEqual(new[] { 1400, 1601, 1651, 1700, 1710, 1751, 1800, 1810, 2000 }, tasks, "native phases surround two dedicated barriers");
        True(PlanetLifecycleRuntimePatches.TaskValues(typeof(DayOfWeek)) is DayOfWeek[], "unrelated task enums unchanged");
        foreach (var phase in tasks)
        {
            Task(phase, 0);
            Task(phase, 1);
            if (phase == 1710) Equal(0, component.Updates, "workers cannot publish production");
            if (phase == 1810) Equal(4, sequence.Count, "lab output waits for the main dispatcher");
            Task(phase, -1);
            if (phase == 1710) Equal(1, component.Updates, "production published before transport starts");
            if (phase == 1810) Equal(6, sequence.Count, "lab output published before inserters start");
        }
        Equal(1, component.Updates, "one main-thread update per component");
        Equal("pre:31:False,pre:32:True,after:31:11,after:32:11,output:31,output:32", string.Join(",", sequence), "published order");
        foreach (int phase in new[] { 1400, 1710, 1810 }) { Task(phase, -1, 1); Task(phase, -1, 0); }
        Equal(6, sequence.Count, "serial factory hooks own serial frames");
        after.Dispose();
        PlanetLifecycleRuntime.Update(factory, 12, true);
        Equal(6, sequence.Count, "disposed callback stays silent");
        owner.RegisterPlanetSystem<ReleasableSystem>("replacement");
        PlanetLifecycleRuntime.EnsureFactory(factory);
        var replacement = CreateFactory(31, 2, 101, 501);
        PlanetLifecycleRuntime.EnsureFactory(replacement);
        EntityLifecycleRuntime.AttachComponents(replacement, 2, new PrefabDesc { modelIndex = 501 }, 0);
        EntityLifecycleRuntimePatches.FreeFactory(factory);
        True(replacement.TryGetComponent<CleanupProbe>(2, out var current) && current != component, "late release preserves replacement entity");
        True(replacement.TryGetPlanetSystem<ReleasableSystem>("replacement", out var system) && system.Factory == replacement,
            "late release preserves replacement planet");
        EntityLifecycleRuntimePatches.FreeFactory(replacement);
    }

    private static void SessionCleanup()
    {
        var factory = CreateFactory(31, 2, 101, 501);
        var desc = new PrefabDesc { modelIndex = 501 };
        LDB.models.dataArray = new[] { new ModelProto { ID = 501, prefabDesc = desc } };
        GameMain.data = new GameData { factories = new[] { factory }, factoryCount = 1, galaxy = new GalaxyData() };
        EntityLifecycleRuntime.Initialize();
        PlanetLifecycleRuntime.Initialize();
        GalaxyLifecycleRuntime.Initialize();
        var owner = DspCore.Bind("owner", ModKind.Standard);
        owner.RegisterPlanetSystem<ReleasableSystem>("planet");
        owner.RegisterGalaxySystem<TestGalaxySystem>("galaxy");
        SaveRuntime.OnPreLoad("no-sidecar");
        SaveRuntime.OnPostLoad();
        True(factory.TryGetPlanetSystem<ReleasableSystem>("planet", out var system), "missing sidecar initializes loaded planets");
        True(ExportGalaxyLifecycleSave().Length > 12, "galaxy system created");

        var entities = DspCore.Saves.GetAll().Single(item => item.ModGuid == "DSPCore.EntityLifecycle").Handler;
        using var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes, Encoding.UTF8, true))
        {
            writer.Write(1);
            writer.Write(1);
            writer.Write(31);
            writer.Write(2);
            writer.Write("saved");
            writer.Write(sizeof(int));
            writer.Write(74);
        }
        owner.RegisterComponent<CounterComponent>("saved", match => match.ItemId = 102);
        bytes.Position = 0;
        using (var reader = new BinaryReader(bytes, Encoding.UTF8, true)) entities.Import(reader);
        False(factory.TryGetComponent<CounterComponent>(2, out _), "wrong item never receives pending state");
        factory.entityPool[2].protoId = 102;
        EntityLifecycleRuntime.AttachComponents(factory, 2, desc, 0);
        True(factory.TryGetComponent<CounterComponent>(2, out var component), "matching attachment resolves pending state");
        Equal(74, component.Value, "component data restored");

        factory.entityPool[2].protoId = 101;
        bytes.Position = 0;
        using (var reader = new BinaryReader(bytes)) entities.Import(reader);
        EntityLifecycleRuntime.RemoveComponents(factory, 2);
        factory.entityPool[2].protoId = 102;
        DspCore.Bind("other", ModKind.Standard).RegisterComponent<TestComponent>("throws", match =>
        {
            match.ItemId = 102;
            match.Predicate = _ => throw new InvalidOperationException("predicate");
        });
        owner.RegisterComponent<SecondaryTestEntityComponent>("next", match => match.ItemId = 102);
        EntityLifecycleRuntime.AttachComponents(factory, 2, desc, 0);
        True(factory.TryGetComponent<CounterComponent>(2, out component), "recycled id can attach");
        Equal(0, component.Value, "recycled id has no stale data");
        True(factory.TryGetComponent<SecondaryTestEntityComponent>(2, out _), "throwing predicate isolated");
        Equal(1, DspCore.Errors.Reports.Count, "predicate reported once");

        DspCore.Bind("one", ModKind.Standard).RegisterComponent<CleanupProbe>("first", match => match.ItemId = 103);
        DspCore.Bind("two", ModKind.Standard).RegisterComponent<CleanupPeer>("second", match => match.ItemId = 103);
        var other = CreateFactory(32, 2, 103, 501);
        EntityLifecycleRuntime.AttachComponents(other, 2, desc, 0);
        True(other.TryGetComponent<CleanupProbe>(2, out var first), "first mod attached");
        True(other.TryGetComponent<CleanupPeer>(2, out var second), "second mod attached");
        first.DuringRemoval = () =>
        {
            first.Visible = other.TryGetComponent<CleanupPeer>(2, out _);
            EntityLifecycleRuntime.RemoveComponents(other, 2);
            throw new InvalidOperationException("mod cleanup failure");
        };
        SaveRuntimePatches.GameDataDestroy(new GameData());
        Equal(0, first.Removed, "unrelated destroy does not release components");
        True(factory.TryGetComponent<CounterComponent>(2, out _), "unrelated game teardown ignored");
        SaveRuntimePatches.GameDataDestroy(GameMain.data);
        SaveRuntimePatches.GameDataDestroy(GameMain.data);
        False(factory.TryGetComponent<CounterComponent>(2, out _), "entity table released");
        False(factory.TryGetPlanetSystem<ReleasableSystem>("planet", out _), "planet table released");
        Equal(1, first.Removed, "throwing component released exactly once");
        Equal(1, second.Removed, "other mod released exactly once despite exception");
        False(first.Visible, "all stale lookup slots detached before callbacks");
        Equal(1, system.FreeCount, "planet system released exactly once");
        EntityLifecycleRuntime.AttachComponents(factory, 2, desc, 0);
        True(factory.TryGetComponent<CounterComponent>(2, out _), "fresh component before factory release");
        EntityLifecycleRuntimePatches.FreeFactory(factory);
        False(factory.TryGetComponent<CounterComponent>(2, out _), "factory released independently");
        Equal(12, ExportGalaxyLifecycleSave().Length, "galaxy and star records cleared");

        EntityLifecycleRuntime.AttachComponents(other, 2, desc, 0);
        True(other.TryGetComponent<CleanupProbe>(2, out var leader), "reattach after teardown");
        True(other.TryGetComponent<CleanupPeer>(2, out var follower), "second tick participant");
        leader.DuringUpdate = EntityLifecycleRuntime.ClearAllState;
        leader.DuringRemoval = () => EntityLifecycleRuntime.AttachComponents(other, 2, desc, 0);
        EntityLifecycleRuntime.Update(other, 1, true);
        Equal(0, follower.Updates, "retired tick snapshot stops immediately");
        Equal(1, follower.Removed, "old peer released once");
        True(other.TryGetComponent<CleanupPeer>(2, out var replacement) && !ReferenceEquals(follower, replacement), "reentrant replacement survives old cleanup");
        EntityLifecycleRuntime.Update(other, 2, true);
        Equal(1, replacement.Updates, "new tick counters survive cleanup");
        EntityLifecycleRuntime.ClearAllState();
    }

    private class CleanupProbe : CoreFactoryComponent
    {
        public int Removed;
        public bool Visible;
        public Action? DuringRemoval;
        public Action? DuringUpdate;
        public int Updates;
        public override void Update(long time, bool isActive)
        {
            Updates++;
            DuringUpdate?.Invoke();
        }
        public override void OnRemoved()
        {
            Removed++;
            DuringRemoval?.Invoke();
        }
    }

    private sealed class CleanupPeer : CleanupProbe { }

    private sealed class ReleasableSystem : CorePlanetSystem
    {
        public int FreeCount;
        public override void Free() => FreeCount++;
    }

    private sealed class CounterComponent : CoreFactoryComponent
    {
        public int Value;
        public override void Import(BinaryReader reader) => Value = reader.ReadInt32();
    }

    private static void StableIdReservation()
    {
        var root = Directory.CreateDirectory(Path.Combine(BepInEx.Paths.ConfigPath, "DSPCore"));
        File.WriteAllText(Path.Combine(root.FullName, "StableProtoIds.tsv"),
            "Item\tlate\tore\t9000\nItem\tmoved\tplate\t9005\nItem\tinvalid\told\t12000\n");
        LDB.items.dataArray = new[] { new ItemProto { ID = 9005 } };
        var newcomer = new ItemProto();
        var ore = new ItemProto();
        var plate = new ItemProto();
        DspCore.ProtoRegistration.Data("early", data => data.RegisterItem(new ProtoStableId("new", 9000), newcomer));
        DspCore.ProtoRegistration.Data("late", data => data.RegisterItem("ore", ore));
        DspCore.ProtoRegistration.Data("moved", data => data.RegisterItem("plate", plate));
        ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
        Equal(9000, ore.ID, "earlier mod cannot claim a later mod's persisted identity");
        True(newcomer.ID != 9000 && plate.ID != 9005, "conflicting preferences are reallocated");
        Equal(4, LDB.items.dataArray.Select(p => p.ID).Distinct().Count(), "distinct batch IDs");
        True(LDB.items.dataArray.All(p => p.ID > 0 && p.ID < 12000), "IDs below vanilla table limit");
        False(DspCore.ProtoRegistration.TryGetStableKey(ProtoKind.Item, 9005, out _), "no stale reverse alias");
        False(DspCore.ProtoRegistration.TryGetStableKey(ProtoKind.Item, 12000, out _), "invalid persisted ID is not indexed");
        True(DspCore.ProtoRegistration.TryGetStableKey(ProtoKind.Item, plate.ID, out var qualified), "new ID resolves");
        Equal("moved:plate", qualified, "new owner/key");
        var reopened = File.ReadAllLines(Path.Combine(root.FullName, "StableProtoIds.tsv"));
        True(reopened.Any(line => line.StartsWith($"Item\tmoved\tplate\t{plate.ID}", StringComparison.Ordinal)), "fresh startup can recover the reallocated ID from disk");
        ProtoRegistrationRuntime.RebuildDerivedCaches();
        Equal(Array.IndexOf(LDB.items.dataArray, plate), plate.PreloadIndex, "preload uses the applied index");
    }

    private static void IconFallbackCycles()
    {
        var a = new IconDescriptor("a", "owner", "", "b");
        var b = new IconDescriptor("b", "owner", "", "a");
        Icons.Register(a);
        var snapshot = Icons.GetAll();
        Icons.Register(b);
        Equal(1, snapshot.Count, "icon snapshot does not change");
        True(IconRuntime.ResolveSprite(a) == null, "two-icon cycle stops");
        Icons.Register(a with { FallbackIconId = "a" });
        True(IconRuntime.ResolveSprite(Icons.GetAll().Single(icon => icon.Id == "a")) == null, "self fallback stops");
        var path = IconAssetPaths.Embedded(typeof(Program).Assembly, "DSPCore.LogicTests.Fixtures.embedded-icon.bytes");
        Icons.Register(new IconDescriptor("a", "owner", path));
        var recovered = IconRuntime.ResolveSprite(b);
        True(recovered != null, "replacement repairs fallback chain");
        Reject<InvalidOperationException>(() => Icons.Register(new IconDescriptor("a", "other", "")));
        var retained = Icons.GetAll().Single(icon => icon.Id == "a");
        True(retained.OwnerModGuid == "owner" && retained.AssetPath == path, "cross-mod icon overwrite keeps the original owner descriptor");
        True(ReferenceEquals(recovered, IconRuntime.ResolveSprite(b)), "rejected cross-mod overwrite keeps the resolved asset alive");
        Icons.Register(new IconDescriptor("a", "owner", ""));
        True(IconRuntime.ResolveSprite(b) == null, "same-owner replacement cannot reuse the previous sprite");
    }

    private static void KeyCapacityTargets()
    {
        var target = new CodeInstruction(OpCodes.Ldc_I4, 256);
        var other = new CodeInstruction(OpCodes.Ldc_I4, 256);
        var result = KeyBindCapacity.ReplaceFirstI4([target, other], 256).ToArray();
        True(ReferenceEquals(target, result[0]), "branch labels and exception blocks remain on their instruction");
        True(target.opcode == OpCodes.Ldsfld && target.operand is System.Reflection.FieldInfo { Name: nameof(KeyBindCapacity.Current) }, "capacity follows late key registrations");
        Equal(256, (int)other.operand!, "unrelated constant unchanged");
    }

    private static void LanguageValidation()
    {
        Localization.Languages = [new() { lcId = 2052 }, new() { lcId = 1033 }];
        Localization.namesIndexer.Add("base", 0);
        DspCore.Resources.RegisterLocalization(new LocalizationEntry("tower", "enUS", "Tower", "owner"));
        LocalizationRuntime.AddKeys();
        var code = LocalizationRuntimePatches.SeedTranslations([new(OpCodes.Newarr, typeof(string)),
            new(OpCodes.Newarr, typeof(float)), new(OpCodes.Newarr, typeof(string))]).ToArray();
        Equal(6, code.Length, "seed only the language table");
        True(code[1].opcode == OpCodes.Dup && code[2].opcode == OpCodes.Ldarg_0 && code[3].opcode == OpCodes.Call,
            "retain allocated array on evaluation stack");
        var seed = (System.Reflection.MethodInfo)code[3].operand!;
        foreach (int language in new[] { 0, 1 })
        {
            var table = new string[2];
            seed.Invoke(null, [table, language]);
            True(table[0] == null, "vanilla missing translations stay detectable");
            Equal("Tower", table[1], "default fallback chain resolves available language before missing slot count");
        }

        LocalizationFallbackPolicy.SetActiveOrder("key,mod,en-US,zh-CN");
        try
        {
            var keyFirstTable = new string[2];
            seed.Invoke(null, [keyFirstTable, 0]);
            Equal("tower", keyFirstTable[1], "key-first fallback order stops at raw key");
        }
        finally
        {
            LocalizationFallbackPolicy.ResetForTests();
        }
    }

    private static void LateLocalizationKeys()
    {
        var roots = DspCore.Resources.GetResources();
        DspCore.Resources.RegisterResource(new ResourceDescriptor("root", "owner", "assets", "assets"));
        Equal(0, roots.Count, "resource snapshot is immutable across registration");
        Localization.Languages = new[] { new Localization.Language { lcId = 2052 }, new Localization.Language { lcId = 1033 } };
        Localization.namesIndexer.Add("vanilla", 0);
        Localization.strings = new[] { new[] { "原版" }, new[] { "Vanilla" } };
        Localization.floats = new[] { new[] { 3f }, new[] { 2f } };
        Localization.currentStrings = Localization.strings[0];
        Localization.currentFloats = Localization.floats[0];
        DspCore.Resources.RegisterLocalization(new LocalizationEntry("new", "enUS", "New", "owner"));
        DspCore.Resources.RegisterLocalizationOverride(new LocalizationEntry("new", "enUS", "Player", "owner"));
        LocalizationRuntime.ApplyLanguage(0);
        Equal("Player", Localization.currentStrings[1], "default fallback chain resolves override through available language");
        Equal(2, Localization.currentFloats.Length, "active numeric lookup follows resize");
        DspCore.Resources.RegisterLocalization(new LocalizationEntry("later", "zhCN", "后加", "owner"));
        LocalizationRuntime.ApplyLanguage(1);
        Equal("Player", Localization.strings[1][1], "override wins");
        Equal("后加", Localization.strings[1][2], "default fallback chain resolves Chinese entry when English is missing");
        Equal("后加", Localization.currentStrings[2], "active language kept in sync when loading another language");
        Equal("原版", Localization.currentStrings[0], "vanilla text preserved");
        LocalizationRuntime.ApplyLanguage(0);
        Equal(3, Localization.namesIndexer.Count, "reloading the original language does not duplicate keys");
        Equal("后加", Localization.currentStrings[Localization.namesIndexer["later"]], "late key survives the return trip");
        Equal(3f, Localization.currentFloats[0], "vanilla number preserved");

        LocalizationFallbackPolicy.SetActiveOrder("key,mod,en-US,zh-CN");
        try
        {
            LocalizationRuntime.ReapplyAllLoadedLanguages();
            Equal("new", Localization.currentStrings[1], "key-first fallback returns raw key immediately on reapply");
            Equal("later", Localization.strings[1][2], "key-first fallback updates all loaded language tables");
        }
        finally
        {
            LocalizationFallbackPolicy.ResetForTests();
        }
    }

    private static void SharedContentDeclarations()
    {
        LDB.models.dataArray = new[] { new ModelProto { ID = 1, prefabDesc = new PrefabDesc { modelIndex = 1 } } };
        DspCore.Models.Register(new ModelDescriptor("owner", 1, 2, configurePrefab: prefab => prefab.customValue = 25));
        DspCore.Models.Register(new ModelDescriptor("owner", 2, 3));
        ModelRuntime.Apply();
        Equal(25, LDB.models.modelArray[3].prefabDesc!.customValue, "second clone sees earlier clone configuration");
        Equal(3, LDB.models.modelArray[3].prefabDesc!.modelIndex, "chained prefab has its own ID");
        var first = new RecipeProto { ID = 31 };
        var second = new RecipeProto { ID = 32 };
        LDB.recipes.dataArray = new[] { first, second };
        new RecipeProtoBuilder("owner", "first", first).RecipeType("forge", "Forge", 2305);
        new RecipeProtoBuilder("owner", "second", second).RecipeType("forge", "Forge", 2305).RecipeType("forge", "Forge", 2305);
        ProtoBuilderResolutionRuntime.ResolvePendingReferences();
        var types = GameEnums.GetRecipeTypes();
        Equal(2, types.Single().RecipeIds!.Count, "builders accumulate unique recipe IDs");
        RecipeTypeRuntime.Apply();
        var factory = CreateFactory(1, 1, 2303, 5);
        foreach (var recipe in LDB.recipes.dataArray)
        {
            Equal(GameEnums.CustomRecipeTypeValue, (int)recipe.Type, "recipe uses numeric preloader slot");
            False(RecipeTypeRuntime.CanAssemblerUseRecipe(1, recipe.ID, factory), "machine restriction applies to both recipes");
        }
        DspCore.Bind("owner", ModKind.Standard).RegisterRecipeType("forge", "Replacement", options =>
        {
            options.RecipeIds = [32];
            options.AssemblerItemIds = [2303];
        });
        var replacement = GameEnums.GetRecipeTypes().Single();
        SequenceEqual(new[] { 32 }, replacement.RecipeIds!, "direct declaration replaces the recipe list");
        SequenceEqual(new[] { 2303 }, replacement.AssemblerItemIds!, "direct declaration replaces the machine list");
        Equal(2, types.Single().RecipeIds!.Count, "previous declaration snapshot preserved");
    }

    private static void MultiplayerExports()
    {
        var snapshot = Multiplayer.GetAdapterSnapshot();
        Multiplayer.RegisterPlanetData("fail", "owner", _ => throw new InvalidOperationException("export"), (_, _) => { });
        Multiplayer.RegisterPlanetData("empty", "owner", _ => Array.Empty<byte>(), (_, _) => { });
        Multiplayer.RegisterPlanetData("valid", "owner", id => BitConverter.GetBytes(id), (_, _) => { });
        Equal(0, snapshot.PlanetDataRequests.Count, "old adapter snapshot stable");
        False(Multiplayer.TryExportPlanetData("missing", 41, out _), "missing declaration");
        False(Multiplayer.TryExportPlanetData("fail", 41, out var failed), "export failure suppresses response");
        Equal(0, failed.Length, "failure clears payload");
        Equal(1, DspCore.Errors.Reports.Count, "failure reported");
        True(Multiplayer.TryExportPlanetData("empty", 41, out var empty) && empty.Length == 0, "empty successful payload is valid");
        True(Multiplayer.TryExportPlanetData("valid", 41, out var data), "valid export");
        Equal(41, BitConverter.ToInt32(data), "planet ID reaches callback");
        var calls = 0;
        Multiplayer.RegisterClientIntoOtherSave("a", () => Multiplayer.RegisterClientIntoOtherSave("b", () => calls++));
        Multiplayer.ApplyClientIntoOtherSaveInitializers();
        Equal(0, calls, "new callbacks wait until next dispatch");
        Multiplayer.ApplyClientIntoOtherSaveInitializers();
        Equal(1, calls, "snapshot dispatch is reentrant");
    }

    private static void IncompleteCargoTables()
    {
        OptionRuntime.BindForTests();
        Cargo.incTableMilli = Array.Empty<double>();
        ProliferatorRuntime.Initialize();
        DspCore.Proliferators.Register("bonus", "owner", ProliferatorMetric.ExtraProduct, ProliferatorModifierKind.AddBonus, .1, 1);
        Proliferators.Refresh();
        Equal(125, Cargo.incTable[1], "incomplete baseline does not change any table");
        Cargo.Reset();
        var ratio = Cargo.powerTableRatio;
        Cargo.powerTableRatio = Array.Empty<double>();
        Proliferators.Refresh();
        Equal(125, Cargo.incTable[1], "missing output prevents partial update");
        Cargo.powerTableRatio = ratio;
        Proliferators.Refresh();
        Equal(225, Cargo.incTable[1], "refresh recovers from missing arrays");
        Equal(49, Cargo.incFastDivisionNumerator[1], "numerator stays synchronized");
    }
}
