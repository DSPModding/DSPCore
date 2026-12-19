using System;
using System.Collections.Generic;
using System.IO;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void LoadCompletion()
    {
        var events = new List<string>();
        var loading = false;
        var post = new CounterHandler { Value = 42 };
        DspCore.Saves.Register("mod.a", post);
        Directory.CreateDirectory(GameConfig.gameSaveFolder);
        SaveRuntime.OnSave("slot");
        post.Value = 7;
        Lifecycle.OnBeforeLoad(name =>
        {
            events.Add("before");
            loading = true;
            if (name == "denied") Saves.ActivateLegacyProtoIds("mod.a", "unknown");
        });
        Lifecycle.OnAfterLoad(() => events.Add("refresh:" + post.Value));
        Lifecycle.OnLoadFinished(_ => throw new IOException("mod.a cleanup failed"));
        Lifecycle.OnLoadFinished(success =>
        {
            loading = false;
            events.Add("finished:" + success);
        });

        bool result = true;
        False(SaveRuntimePatches.PreLoadCurrentGame("denied", ref result, out var denied), "inspection blocks vanilla");
        False(loading, "preflight rejection releases loading flag immediately");
        SaveRuntimePatches.FinalizeLoadCurrentGame(denied, true, null);
        SequenceEqual(new[] { "before", "finished:False" }, events, "no success on rejected preflight");
        foreach (var exception in new Exception?[] { null, new IOException("vanilla or another patch failed") })
        {
            events.Clear();
            True(SaveRuntimePatches.PreLoadCurrentGame("slot", ref result, out var attempt), "preflight runs");
            True(loading, "before runs");
            False(SaveRuntimePatches.PreLoadCurrentGame("nested", ref result, out var nested), "nested load cannot steal context");
            SaveRuntimePatches.FinalizeLoadCurrentGame(nested, false, null);
            True(loading, "nested finalizer preserves active load");
            SaveRuntimePatches.FinalizeLoadCurrentGame(attempt, exception != null, exception);
            SaveRuntimePatches.FinalizeLoadCurrentGame(attempt, true, null);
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
            SaveRuntimePatches.PreLoadCurrentGame("slot", ref result, out next);
        });
        True(SaveRuntimePatches.PreLoadCurrentGame("slot", ref result, out var old), "load to cancel");
        SaveRuntimePatches.FinalizeLoadCurrentGame(old, false, null);
        SaveRuntimePatches.FinalizeLoadCurrentGame(old, false, null);
        True(next != null && loading, "cleanup can start another load without stale finalizer interference");
        SaveRuntimePatches.FinalizeLoadCurrentGame(next, true, null);
        SaveRuntimePatches.FinalizeLoadCurrentGame(next, true, null);
        SequenceEqual(new[] { "before", "finished:False", "before", "refresh:42", "finished:True" }, events, "success after postload then cleanup");
        Equal(1, post.Imports, "successful postload runs once");
        False(loading, "success releases loading flag");
    }

    private static void NewGameReset()
    {
        var old = GameMain.data = new GameData();
        var handler = new CounterHandler { Value = 99 };
        DspCore.Saves.Register("mod.a", handler);
        SaveRuntimePatches.GameDataDestroy(old);
        var game = new GameData { galaxy = new GalaxyData(), factories = [CreateFactory(31, 2, 101, 501)], factoryCount = 1 };
        var events = new List<string>();
        GalaxyLifecycleRuntime.Initialize();
        PlanetLifecycleRuntime.Initialize();
        GalaxySystems.RegisterGalaxy(new GalaxySystemDescriptor("galaxy", "mod.b", galaxy =>
        {
            events.Add(ReferenceEquals(galaxy, game.galaxy) ? "galaxy:" + handler.Value : "wrong galaxy");
            return new TestGalaxySystem();
        }));
        PlanetSystems.Register(new PlanetSystemDescriptor("planet", "mod.b", factory =>
        {
            events.Add(ReferenceEquals(factory, game.factories[0]) ? "planet:" + handler.Value : "wrong factory");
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
            Equal(99, handler.Value, "failed new game preserves previous value");
            Equal(0, events.Count, "failure skips both callbacks");
            SaveRuntimePatches.GameDataNewGame(game, true);
            SequenceEqual(new[] { "galaxy:0", "planet:0", "mod:0", "lifecycle:17" }, events, "author sees reset state before lifecycle");
            Equal(23, handler.Value, "author initialization survives reset");
        }
        finally { NewGameRuntime.ResetForTests(); }
    }

    private static void BirthFactory()
    {
        var factory = CreateFactory(31, 2, 101, 501);
        var game = GameMain.data = new GameData { factories = [factory], factoryCount = 1, galaxy = new GalaxyData() };
        PlanetLifecycleRuntime.Initialize();
        var created = new List<BirthSystem>();
        PlanetSystems.Register(new PlanetSystemDescriptor("birth", "mod.a", _ =>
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
        True(PlanetSystems.TryGet<BirthSystem>(factory, "birth", out var active) && active.Value == 42, "birth value survives");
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
