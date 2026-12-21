using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void NewGameTests()
    {
        NewGameRuntime.ResetForTests();
        try
        {
            NewGameOptionsRegistryTests();
            NewGameCallbackTests();
            BirthResourcePointTests();
        }
        finally
        {
            NewGameRuntime.ResetForTests();
        }
    }

    private static void NewGameOptionsRegistryTests()
    {
        const string modA = "mod.alpha";
        const string modB = "mod.beta";

        var fastStart = NewGameRuntime.RegisterToggle(modA, "fastStart", "Fast Start", "Skip early tiers", true);
        var skipPrologue = NewGameRuntime.RegisterToggle(modA, "skipPrologue", "Skip Prologue", "Start after the prologue", false);
        var otherFastStart = NewGameRuntime.RegisterToggle(modB, "fastStart", "Beta Fast Start", "Beta variant", false);

        Equal("mod.alpha:fastStart", fastStart.Id, "toggle id is qualified with the owner mod GUID");
        Equal("mod.beta:fastStart", otherFastStart.Id, "same local id stays isolated across mods");
        True(fastStart.DefaultValue, "default value preserved on descriptor");
        True(NewGameRuntime.IsEnabled(fastStart.Id), "default value applies before any change");
        False(NewGameRuntime.IsEnabled(skipPrologue.Id), "false default applies before any change");

        Equal("mod.alpha:shared", NewGameRuntime.QualifyId(modA, "mod.alpha:shared"), "own qualified ids pass through");
        Expect<ArgumentException>(() => NewGameRuntime.QualifyId(modA, "custom:shared"), "foreign prefix rejected");
        True(NewGameRuntime.SetEnabled(fastStart.Id, false), "registered toggle accepts updates");
        True(NewGameRuntime.SetEnabled(otherFastStart.Id, true), "other mod toggle accepts updates");
        False(NewGameRuntime.IsEnabled(fastStart.Id), "mod A toggle updated independently");
        True(NewGameRuntime.IsEnabled(otherFastStart.Id), "mod B toggle updated independently");
        False(NewGameRuntime.SetEnabled("mod.alpha:missing", true), "unregistered toggle rejects updates");
        False(NewGameRuntime.IsEnabled("mod.alpha:missing"), "unregistered toggle reads false");

        // 玩家已改动的取值在重复注册时保留，未改动的取值跟随新默认值。
        NewGameRuntime.RegisterToggle(modA, "fastStart", "Fast Start Renamed", "Updated tip", true);
        NewGameRuntime.RegisterToggle(modA, "skipPrologue", "Skip Prologue", "Updated tip", true);
        False(NewGameRuntime.IsEnabled(fastStart.Id), "user-changed value survives re-registration");
        True(NewGameRuntime.IsEnabled(skipPrologue.Id), "untouched value follows the new default");
        var states = NewGameRuntime.GetToggleStates();
        Equal(3, states.Length, "duplicate registration does not add a second row");
        Equal("mod.alpha:fastStart", states[0].Id, "registration order is preserved");
        Equal("Fast Start Renamed", states[0].Title, "re-registration refreshes the display text");
        Equal("mod.alpha:skipPrologue", states[1].Id, "second row keeps its original position");
        Equal("mod.beta:fastStart", states[2].Id, "third row keeps its original position");

        NewGameRuntime.ResetForNewGalaxySelect();
        True(NewGameRuntime.IsEnabled(fastStart.Id), "galaxy select reset restores the default value");
        False(NewGameRuntime.IsEnabled(otherFastStart.Id), "galaxy select reset restores every mod default");

        // 模组统一显示名、子页专用标题覆盖、分组顺序、启用计数、动态默认值与恢复默认。
        ModDisplayNameRegistry.Register(modA, "Global Alpha Name");
        Equal("Global Alpha Name", NewGameRuntime.ResolveModTitle(modA), "mod display name is used when no new-game title override exists");
        NewGameRuntime.RegisterModTitle(modA, "Alpha Mod");
        Equal("Alpha Mod", NewGameRuntime.ResolveModTitle(modA), "explicit new-game mod title overrides mod display name");
        Equal(modB, NewGameRuntime.ResolveModTitle(modB), "unregistered mod title falls back to GUID");

        var groups = NewGameRuntime.GetModGroups();
        Equal(2, groups.Length, "options are grouped by owning mod");
        Equal(modA, groups[0].OwnerModGuid, "first mod group preserves first-registration order");
        Equal("Alpha Mod", groups[0].ModTitle, "first mod group carries resolved mod title");
        Equal(2, groups[0].Options.Length, "first mod group includes all its options in order");
        Equal("mod.alpha:fastStart", groups[0].Options[0].Id, "first option in group A keeps order");
        Equal("mod.alpha:skipPrologue", groups[0].Options[1].Id, "second option in group A keeps order");
        Equal(modB, groups[1].OwnerModGuid, "second mod group preserves registration order");
        Equal(1, groups[1].Options.Length, "second mod group contains its isolated option");
        Equal(2, NewGameRuntime.CountEnabled(), "enabled count reflects active defaults across mods");

        var backingConfig = true;
        var lastCallbackValue = false;
        var callbackCount = 0;
        var dynamicOption = NewGameRuntime.RegisterToggle(
            modB,
            "dynamicMode",
            "Dynamic Mode",
            "Backed by config",
            defaultValue: false,
            defaultValueProvider: () => backingConfig,
            onChanged: value =>
            {
                backingConfig = value;
                lastCallbackValue = value;
                callbackCount++;
            });
        True(NewGameRuntime.IsEnabled(dynamicOption.Id), "dynamic default provider supplies initial value");
        Equal(3, NewGameRuntime.CountEnabled(), "enabled count updates with dynamic option");

        True(NewGameRuntime.SetEnabled(dynamicOption.Id, false), "toggling dynamic option succeeds");
        False(backingConfig, "onChanged callback updates backing config");
        False(lastCallbackValue, "onChanged receives updated value");
        Equal(1, callbackCount, "onChanged runs once per toggle");

        backingConfig = true;
        NewGameRuntime.ResetForNewGalaxySelect();
        True(NewGameRuntime.IsEnabled(dynamicOption.Id), "galaxy select reset re-evaluates dynamic provider");

        NewGameRuntime.SetEnabled(otherFastStart.Id, true);
        NewGameRuntime.ResetAllToDefaults();
        False(NewGameRuntime.IsEnabled(otherFastStart.Id), "ResetAllToDefaults restores descriptor default");
        True(NewGameRuntime.IsEnabled(dynamicOption.Id), "reset uses the current provider value");
        True(backingConfig, "reset preserves the provider's latest setting");
        Equal(1, callbackCount, "unchanged dynamic value does not trigger writeback");

        Expect<ArgumentException>(() => NewGameRuntime.RegisterModTitle("", "Title"), "blank mod title owner GUID is rejected");
        Expect<ArgumentException>(() => NewGameRuntime.RegisterModTitle(modA, "  "), "blank mod title is rejected");
        Expect<ArgumentException>(() => NewGameRuntime.RegisterToggle("", "id", "Title", "Tip", false), "blank owner GUID is rejected");
        Expect<ArgumentException>(() => NewGameRuntime.RegisterToggle(modA, "  ", "Title", "Tip", false), "blank option id is rejected");
        Expect<ArgumentNullException>(() => NewGameRuntime.RegisterToggle(modA, "titleNull", null!, "Tip", false), "null title is rejected");
    }

    private static void NewGameCallbackTests()
    {
        NewGameRuntime.ResetForTests();
        try
        {
            var alpha = DspCore.Bind("mod.alpha", ModKind.Standard);
            var beta = DspCore.Bind("mod.beta", ModKind.Standard);
            var toggle = alpha.NewGameOptions.Toggle("fastStart", "Fast Start", true, "Tip");
            var order = new System.Collections.Generic.List<string>();
            var observed = new System.Collections.Generic.List<(GameData, bool)>();
            True(NewGameRuntime.SetEnabled(toggle.Id, false), "player opts out before creating galaxy");

            var subscription = alpha.OnNewGame(game =>
            {
                order.Add("alpha");
                observed.Add((game, toggle.Value));
            });
            using var betaSubscription = beta.OnNewGame(_ => order.Add("beta"));

            var data = new GameData();
            Equal(0, NewGameRuntime.RunNewGameCallbacks(data, isDemo: true, isLoading: false), "demo start skips new-game callbacks");
            Equal(0, NewGameRuntime.RunNewGameCallbacks(data, isDemo: false, isLoading: true), "save loading skips new-game callbacks");
            Equal(0, order.Count, "demo and load never invoke callbacks");

            Equal(2, NewGameRuntime.RunNewGameCallbacks(data, isDemo: false, isLoading: false), "new game invokes every callback");
            Equal("alpha,beta", string.Join(",", order), "callbacks run in registration order");
            Equal(1, observed.Count, "exactly one real start");
            Equal((data, false), observed[0], "callback receives selected galaxy and non-default choice");
            False(toggle.Value, "creation does not reset the choice");
            NewGameRuntime.ResetForNewGalaxySelect();
            data = new GameData();

            var errors = new System.Collections.Generic.List<string>();
            NewGameRuntime.RegisterCallback("mod.throwing", _ => throw new InvalidOperationException("boom"));
            NewGameRuntime.RegisterCallback("mod.gamma", _ => order.Add("gamma"));
            order.Clear();
            Equal(3, NewGameRuntime.RunNewGameCallbacks(data, isDemo: false, isLoading: false, (owner, _) => errors.Add(owner)),
                "callback failures are isolated from the remaining callbacks");
            Equal("mod.throwing", string.Join(",", errors), "failing callback is reported with its owner GUID");
            Equal("alpha,beta,gamma", string.Join(",", order), "later callbacks still run after a failure");
            Equal((data, true), observed[1], "next creation delivers new GameData and reset selection");

            subscription.Dispose();
            subscription.Dispose();
            order.Clear();
            Equal(2, NewGameRuntime.RunNewGameCallbacks(data, false, false), "only the disposed subscription is removed");
            Equal(2, observed.Count, "disposed callback cannot edit a future game");
            Equal("beta,gamma", string.Join(",", order), "other mod callbacks survive duplicate disposal");
            Expect<ArgumentNullException>(() => alpha.OnNewGame(null!), "null callback is rejected");
            Expect<ArgumentException>(() => NewGameRuntime.RegisterCallback("", _ => { }), "blank callback owner GUID is rejected");
            Expect<ArgumentNullException>(() => NewGameRuntime.RunNewGameCallbacks(null!, isDemo: false, isLoading: false), "null game data is rejected");
        }
        finally
        {
            NewGameRuntime.ResetForTests();
        }
    }

    private static void BirthResourcePointTests()
    {
        var fullFields = BirthResourcePointFields.Resolve(typeof(NewGameBirthProbeFull));
        Equal(5, BirthResourcePointFields.CountSupported(fullFields), "five contiguous slots are detected");
        True(BirthResourcePointFields.IsSupported(fullFields, 4), "slot 4 is supported when injected fields exist");
        False(BirthResourcePointFields.IsSupported(fullFields, 5), "slot 5 is out of range");
        False(BirthResourcePointFields.IsSupported(fullFields, -1), "negative slot is out of range");

        var full = new NewGameBirthProbeFull();
        var expected = new UnityEngine.Vector3(0.25f, 0.5f, 0.75f);
        full.birthResourcePoint1 = new UnityEngine.Vector3(1f, 0f, 0f);
        True(BirthResourcePointFields.TryWrite(fullFields, full, 2, expected), "slot 2 writes through the injected field");
        Equal(expected, full.birthResourcePoint2, "game reads injected slot directly");
        Equal(1f, full.birthResourcePoint1.x, "injected write preserves vanilla neighbor");
        True(BirthResourcePointFields.TryRead(fullFields, full, 2, out var readBack), "slot 2 reads through the injected field");
        Equal(expected, readBack, "slot 2 round-trips the position");
        True(BirthResourcePointFields.TryWrite(fullFields, full, 4, new UnityEngine.Vector3(0.1f, 0.2f, 0.3f)), "slot 4 writes through the injected field");
        Equal(0.1f, full.birthResourcePoint4.x, "slot 4 writes into the matching field");
        Equal(0f, full.birthResourcePoint3.x, "writing slot 4 leaves other slots untouched");
        False(BirthResourcePointFields.TryRead(fullFields, new object(), 2, out _), "unrelated target instances are rejected");
        False(BirthResourcePointFields.TryRead(fullFields, full, 5, out _), "out-of-range slots are rejected");

        var vanillaFields = BirthResourcePointFields.Resolve(typeof(NewGameBirthProbeVanilla));
        Equal(2, BirthResourcePointFields.CountSupported(vanillaFields), "vanilla fields expose slots 0..1 only");
        False(BirthResourcePointFields.IsSupported(vanillaFields, 2), "slot 2 is unsupported without preloader injection");
        var vanilla = new NewGameBirthProbeVanilla();
        True(BirthResourcePointFields.TryWrite(vanillaFields, vanilla, 1, new UnityEngine.Vector3(0f, 1f, 0f)), "vanilla slot 1 is writable");
        True(BirthResourcePointFields.TryRead(vanillaFields, vanilla, 1, out var vanillaRead), "vanilla slot 1 is readable");
        Equal(1f, vanillaRead.y, "vanilla slot 1 round-trips the position");
        False(BirthResourcePointFields.TryRead(vanillaFields, vanilla, 2, out _), "slot 2 read fails cleanly when the field is missing");
        False(BirthResourcePointFields.TryWrite(vanillaFields, vanilla, 2, expected), "slot 2 write fails cleanly when the field is missing");

        var gapFields = BirthResourcePointFields.Resolve(typeof(NewGameBirthProbeGap));
        Equal(2, BirthResourcePointFields.CountSupported(gapFields), "slot availability stays contiguous");
        False(BirthResourcePointFields.IsSupported(gapFields, 3), "a gap makes later slots unavailable");
        var gap = new NewGameBirthProbeGap();
        False(BirthResourcePointFields.TryWrite(gapFields, gap, 3, expected), "orphan field cannot be written through a gap");
        Equal(default(UnityEngine.Vector3), gap.birthResourcePoint3, "unsupported write has no side effects");

        var wrongTypeFields = BirthResourcePointFields.Resolve(typeof(NewGameBirthProbeWrongType));
        Equal(0, BirthResourcePointFields.CountSupported(wrongTypeFields), "fields with a non-Vector3 type are ignored");

        // 测试程序集的 PlanetData 桩没有出生资源点字段，用于核对未注入时的能力检测与失败路径。
        Equal(0, PlanetBirthResourcePoints.AvailableSlotCount, "missing fields report zero available slots");
        False(PlanetBirthResourcePoints.SupportsSlot(0), "missing fields report unsupported slots");
        False(PlanetBirthResourcePoints.HasInjectedSlots, "missing fields report no injected slots");

        var planet = new PlanetData();
        False(planet.TryGetBirthResourcePoint(0, out _), "TryGet returns false without backing fields");
        False(planet.TrySetBirthResourcePoint(0, expected), "TrySet returns false without backing fields");
        Expect<NotSupportedException>(() => planet.GetBirthResourcePoint(0), "Get throws NotSupportedException without backing fields");
        Expect<NotSupportedException>(() => planet.SetBirthResourcePoint(0, expected), "Set throws NotSupportedException without backing fields");
        Expect<ArgumentOutOfRangeException>(() => planet.GetBirthResourcePoint(-1), "negative slot throws ArgumentOutOfRangeException");
        Expect<ArgumentOutOfRangeException>(() => planet.SetBirthResourcePoint(5, expected), "slot above the maximum throws ArgumentOutOfRangeException");
        Expect<ArgumentNullException>(() => PlanetDataBirthResourcePointExtensions.GetBirthResourcePoint(null!, 0), "null planet is rejected on Get");
        Expect<ArgumentNullException>(() => PlanetDataBirthResourcePointExtensions.TryGetBirthResourcePoint(null!, 0, out _), "null planet is rejected on TryGet");
        Expect<ArgumentNullException>(() => PlanetDataBirthResourcePointExtensions.SetBirthResourcePoint(null!, 0, expected), "null planet is rejected on Set");
        Expect<ArgumentNullException>(() => PlanetDataBirthResourcePointExtensions.TrySetBirthResourcePoint(null!, 0, expected), "null planet is rejected on TrySet");
    }

    private static void Expect<TException>(Action action, string message)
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

        throw new Exception("Expected " + typeof(TException).Name + ": " + message);
    }

    private sealed class NewGameBirthProbeFull
    {
        public UnityEngine.Vector3 birthResourcePoint0 = default;
        public UnityEngine.Vector3 birthResourcePoint1 = default;
        public UnityEngine.Vector3 birthResourcePoint2 = default;
        public UnityEngine.Vector3 birthResourcePoint3 = default;
        public UnityEngine.Vector3 birthResourcePoint4 = default;
    }

    private sealed class NewGameBirthProbeVanilla
    {
        public UnityEngine.Vector3 birthResourcePoint0 = default;
        public UnityEngine.Vector3 birthResourcePoint1 = default;
    }

    private sealed class NewGameBirthProbeGap
    {
        public UnityEngine.Vector3 birthResourcePoint0 = default;
        public UnityEngine.Vector3 birthResourcePoint1 = default;
        public UnityEngine.Vector3 birthResourcePoint3 = default;
    }

    private sealed class NewGameBirthProbeWrongType
    {
        public int birthResourcePoint0 = default;
    }
}
