using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void SaveContextRegistrations()
    {
        Directory.CreateDirectory(GameConfig.gameSaveFolder);
        GlobalSaveRuntime.Initialize();
        var first = DspCore.Bind("mod.a", ModKind.Standard);
        var second = DspCore.Bind("mod.b", ModKind.Standard);
        int staleExports = 0;
        first.Save.Register(_ => staleExports++, _ => { });
        first.GlobalSave.Register(_ => staleExports++, _ => { });
        int local = 11;
        first.Save.Register(w => w.Write(local), r => local = r.ReadInt32(), () => local = -1);
        var global = first.GlobalSave.RegisterAuto<TestState>();
        var neighbor = new TestState { Count = 22 };
        True(ReferenceEquals(neighbor, second.Save.RegisterAuto(neighbor)), "prepared state keeps its identity");
        var shared = new CounterHandler();
        second.GlobalSave.Register(shared.Export, shared.Import, shared.IntoOtherSave);
        var replacements = DspCore.Diagnostics.GetIssues().Where(i => i.Code == "Save.HandlerReplaced");
        SequenceEqual(new[] { "mod.a/Save", "mod.a/GlobalSave" }, replacements.Select(i => i.OwnerModGuid + "/" + i.Subject),
            "only replacements warn and identify their owner and scope");

        neighbor.Count = 23;
        global.Count = 33;
        shared.Value = 44;
        True(SaveRuntime.OnSave("both"), "both owners export their per-save state");
        LoadSlot("missing");
        Equal((-1, 22, 33, 44), (local, neighbor.Count, global.Count, shared.Value), "missing slot resets only local state");
        LoadSlot("both");
        Equal((11, 23), (local, neighbor.Count), "each owner imports its own saved data");
        True(first.Save.Remove() && !first.Save.Remove(), "only the first removal succeeds");
        DspCore.SaveGlobal();
        global.Count = shared.Value = 0;
        GlobalSaveRuntime.Initialize();
        Equal((33, 44), (global.Count, shared.Value), "one write persists both owners even after per-save removal");
        Equal(0, staleExports, "replaced handlers never export");
    }

    private static void SaveRemapSubscriptions()
    {
        var first = DspCore.Bind("mod.a", ModKind.Standard).Save;
        var second = DspCore.Bind("mod.b", ModKind.Standard).Save;
        var map = new ProtoIdRemapTable(new ProtoIdSnapshot([new(ProtoKind.Item, "mod.a", "ore", 9001)]),
            new ProtoIdSnapshot([new(ProtoKind.Item, "mod.a", "ore", 9002)]));
        var events = new List<string>();
        IDisposable? removed = null, late = null;
        using var editor = first.OnProtoIdsRemapped(_ =>
        {
            events.Add("edit");
            removed!.Dispose();
            late ??= first.OnProtoIdsRemapped(_ => events.Add("late"));
            if (events.Count == 1) ProtoIdLoadContext.Notify();
            throw new IOException("one subscriber failed");
        });
        Action<ProtoIdRemapTable> same = table => events.Add("ore:" + table.MapItem(9001));
        using var retained = first.OnProtoIdsRemapped(same);
        using var other = second.OnProtoIdsRemapped(_ => events.Add("neighbor"));
        removed = first.OnProtoIdsRemapped(same);
        first.Register(_ => { }, _ => { });
        True(first.Remove(), "removing the handler leaves subscriptions active");
        var unavailable = ProtoIdLoadContext.Unavailable;
        try
        {
            ProtoIdLoadContext.Unavailable = null;
            ProtoIdLoadContext.Begin(map);
            ProtoIdLoadContext.Notify();
            SequenceEqual(new[] { "edit", "ore:9002", "neighbor", "ore:9002" }, events,
                "one snapshot survives reentry, disposal, registration and an exception");
            events.Clear();
            removed.Dispose();
            editor.Dispose();
            ProtoIdLoadContext.Begin(map);
            ProtoIdLoadContext.Notify();
            SequenceEqual(new[] { "ore:9002", "neighbor", "late" }, events,
                "disposing the second identical delegate preserves the first in its original position");
        }
        finally
        {
            removed.Dispose();
            late?.Dispose();
            ProtoIdLoadContext.Clear();
            ProtoIdLoadContext.Unavailable = unavailable;
        }
    }

    private static void LoadCompletion()
    {
        var events = new List<string>();
        var loading = false;
        var post = new CounterHandler { Value = 42 };
        post.AfterImport = () => events.Add("import:" + post.Value);
        var pre = new CounterHandler { Value = 19 };
        var save = DspCore.Bind("mod.a", ModKind.Standard).Save;
        DspCore.Bind("mod.b", ModKind.Standard).Save.Register(pre.Export, pre.Import, options =>
        {
            options.LoadOrder = CoreLoadOrder.Preload;
            options.IntoOtherSave = pre.IntoOtherSave;
        });
        save.Register(post.Export, post.Import, post.IntoOtherSave);
        Directory.CreateDirectory(GameConfig.gameSaveFolder);
        SaveRuntime.OnSave("slot");
        pre.Value = 27;
        post.Value = 53;
        True(SaveRuntime.OnSave("retry"), "independent retry slot written");
        post.Value = 7;
        pre.Value = -1;
        Lifecycle.OnBeforeLoad(name =>
        {
            events.Add("before");
            loading = true;
            if (name == "denied") save.ActivateLegacyProtoIds("unknown");
        });
        Lifecycle.OnAfterLoad(() => events.Add("refresh:" + post.Value));
        Lifecycle.OnLoadFinished(_ => throw new IOException("mod.a cleanup failed"));
        Lifecycle.OnLoadFinished(success =>
        {
            loading = false;
            events.Add("finished:" + success);
        });

        static void FinalizeAttempt(object? attempt, bool result, Exception? error = null) =>
            SaveRuntimePatches.FinalizeLoadCurrentGame(attempt, ref result, error);

        bool result = true;
        False(SaveRuntimePatches.PreLoadCurrentGame("denied", ref result, out var denied), "inspection blocks vanilla");
        Equal((-1, 0), (pre.Value, pre.Imports), "preflight denial cannot enter either phase");
        False(loading, "preflight rejection releases loading flag immediately");
        FinalizeAttempt(denied, true);
        SequenceEqual(new[] { "before", "finished:False" }, events, "no success on rejected preflight");
        foreach (var exception in new Exception?[] { null, new IOException("vanilla or another patch failed") })
        {
            events.Clear();
            True(SaveRuntimePatches.PreLoadCurrentGame("slot", ref result, out var attempt), "preflight runs");
            True(loading, "before runs");
            Equal((19, 7), (pre.Value, post.Value), "vanilla sees new preload data and untouched postload data");
            False(SaveRuntimePatches.PreLoadCurrentGame("nested", ref result, out var nested), "nested load cannot steal context");
            FinalizeAttempt(nested, false);
            True(loading, "nested finalizer preserves active load");
            FinalizeAttempt(attempt, exception != null, exception);
            FinalizeAttempt(attempt, true);
            False(loading, "false return or exception releases loading flag");
            SequenceEqual(new[] { "before", "finished:False" }, events, "failure cleanup exactly once without success refresh");
            Equal(0, post.Imports, "failure skips postload import");
            Equal(7, post.Value, "failed load preserves previous postload state");
        }

        events.Clear();
        object? next = null;
        Lifecycle.OnLoadFinished(success =>
        {
            if (success) return;
            using (File.Open(Path.ChangeExtension(GameSave.SavePath("slot"), ".dspcore"), FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            SaveRuntimePatches.PreLoadCurrentGame("retry", ref result, out next);
        });
        True(SaveRuntimePatches.PreLoadCurrentGame("slot", ref result, out var old), "load to cancel");
        FinalizeAttempt(old, false);
        FinalizeAttempt(old, false);
        True(next != null && loading, "cleanup can start another load without stale finalizer interference");
        Equal((27, 7), (pre.Value, post.Value), "old finalizer cannot replace retry preload state or publish canceled postload data");
        FinalizeAttempt(next, true);
        FinalizeAttempt(next, true);
        SequenceEqual(new[] { "before", "finished:False", "before", "import:53", "refresh:53", "finished:True" }, events, "success after postload then cleanup");
        Equal((4, 1), (pre.Imports, post.Imports), "four accepted attempts, only the retry reaches postload");
        False(loading, "success releases loading flag");
    }

    private static void NewGameReset()
    {
        var old = GameMain.data = new GameData();
        var handler = new CounterHandler { Value = 99 };
        var neighbor = new CounterHandler { Value = 81 };
        DspCore.Bind("mod.b", ModKind.Standard).Save.Register(neighbor.Export, neighbor.Import, options =>
        {
            options.LoadOrder = CoreLoadOrder.Preload;
            options.IntoOtherSave = neighbor.IntoOtherSave;
        });
        DspCore.Bind("mod.a", ModKind.Standard).Save.Register(handler.Export, handler.Import, handler.IntoOtherSave);
        SaveRuntimePatches.GameDataDestroy(old);
        var game = new GameData { galaxy = new GalaxyData(), factories = [CreateFactory(31, 2, 101, 501)], factoryCount = 1 };
        var events = new List<string>();
        GalaxyLifecycleRuntime.Initialize();
        PlanetLifecycleRuntime.Initialize();
        DspCore.GalaxySystems.Register(new GalaxySystemDescriptor("galaxy", "mod.b", galaxy =>
        {
            events.Add(ReferenceEquals(galaxy, game.galaxy) ? $"galaxy:{handler.Value}:{neighbor.Value}" : "wrong galaxy");
            return new TestGalaxySystem();
        }));
        DspCore.PlanetSystems.Register(new PlanetSystemDescriptor("planet", "mod.b", factory =>
        {
            events.Add(ReferenceEquals(factory, game.factories[0]) ? $"planet:{handler.Value}:{neighbor.Value}" : "wrong factory");
            return new BirthSystem();
        }));
        NewGameRuntime.RegisterCallback("mod.a", data =>
        {
            events.Add(ReferenceEquals(data, game) ? "mod:" + handler.Value : "wrong game");
            handler.Value = 17;
        });
        Lifecycle.OnNewGame(() => { events.Add("lifecycle:" + handler.Value); handler.Value = 23; });
        try
        {
            SaveRuntimePatches.GameDataNewGame(game, false);
            Equal((99, 81), (handler.Value, neighbor.Value), "failed new game preserves both owners");
            Equal(0, events.Count, "failure skips both callbacks");
            SaveRuntimePatches.GameDataNewGame(game, true);
            SequenceEqual(new[] { "galaxy:0:0", "planet:0:0", "mod:0", "lifecycle:17" }, events, "author sees reset state before lifecycle");
            Equal((23, 0), (handler.Value, neighbor.Value), "author initialization survives while the other owner starts clean");
        }
        finally { NewGameRuntime.ResetForTests(); }
    }

    private static void BirthFactory()
    {
        var factory = CreateFactory(31, 2, 101, 501);
        var game = GameMain.data = new GameData { factories = [factory], factoryCount = 1, galaxy = new GalaxyData() };
        PlanetLifecycleRuntime.Initialize();
        var created = new List<BirthSystem>();
        DspCore.PlanetSystems.Register(new PlanetSystemDescriptor("birth", "mod.a", _ =>
        {
            var system = new BirthSystem();
            created.Add(system);
            return system;
        }));
        PlanetLifecycleRuntime.EnsureFactory(factory);
        created[0].Value = 42;
        SaveRuntimePatches.GameDataNewGame(game, true);
        PlanetLifecycleRuntime.EnsureFactory(factory);
        Equal(1, created.Count, "early factory initializes once");
        Equal(1, created[0].InitCount, "no repeated Init");
        Equal(0, created[0].FreeCount, "early system remains active");
        True(factory.TryGetPlanetSystem<BirthSystem>("birth", out var active) && active.Value == 42, "birth value survives");
        PlanetLifecycleRuntime.Update(factory, 1, true);
        Equal(43, active.Value, "retained factory still ticks");
        SaveRuntimePatches.GameDataDestroy(game);
        SaveRuntimePatches.GameDataDestroy(game);
        Equal(1, created[0].FreeCount, "destroy frees once");

        game = GameMain.data = new GameData { galaxy = new GalaxyData() };
        SaveRuntimePatches.GameDataNewGame(game, true);
        Equal(1, created.Count, "vanilla delayed birth factory waits");
        var delayed = CreateFactory(31, 2, 101, 501);
        game.factories = [delayed];
        game.factoryCount = 1;
        PlanetLifecycleRuntime.EnsureFactory(delayed);
        PlanetLifecycleRuntime.EnsureFactory(delayed);
        Equal(2, created.Count, "late factory initializes once");
        Equal(1, created[1].InitCount, "late system Init once");
        Equal(10, created[1].Value, "reused planet ID gets clean initial state");
        var replacement = CreateFactory(31, 2, 101, 501);
        game = GameMain.data = new GameData { factories = [replacement], factoryCount = 1 };
        SaveRuntimePatches.GameDataNewGame(game, true);
        Equal(1, created[1].FreeCount, "different factory with the same ID releases stale system");
        Equal(3, created.Count, "replacement receives a fresh system");
        PlanetLifecycleRuntime.Update(replacement, 2, true);
        Equal((10, 11), (created[1].Value, created[2].Value), "replacement ticks only its own system");
        SaveRuntimePatches.GameDataDestroy(game);
        Equal(1, created[2].FreeCount, "replacement freed once");
    }

    private sealed class BirthSystem : CorePlanetSystem
    {
        public int Value;
        public int InitCount;
        public int FreeCount;
        public override void Init() { InitCount++; Value = 10; }
        public override void Update(long time, bool isActive) => Value++;
        public override void Free() => FreeCount++;
    }
}
