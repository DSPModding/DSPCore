using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using DSPCore;

namespace DSPCore.LogicTests;

internal static class NewGameBoundaryTests
{
    internal static void Run()
    {
        NewGameRuntime.ResetForTests();
        try
        {
            var owner = DspCore.Bind("start.a", ModKind.Standard);
            var options = owner.NewGameOptions;
            var difficulty = options.Choice("difficulty", "difficulty", DayOfWeek.Monday, tip: "tip");
            var count = options.IntRange("items", "items", 4, (1, 12), "tip");
            var rate = options.FloatRange("rate", "rate", 1.25f, (0.5f, 3f), "tip");
            var other = DspCore.Bind("start.b", ModKind.Standard).NewGameOptions.IntRange("items", "items", 8, (1, 12), "tip");
            var chosen = new List<DayOfWeek>();
            var counts = new List<int>();
            var rates = new List<float>();
            using var choiceListener = difficulty.OnChanged(chosen.Add);
            using var countListener = count.OnChanged(counts.Add);
            using var rateListener = rate.OnChanged(rates.Add);
            using var otherListener = other.OnChanged(counts.Add);
            var group = NewGameRuntime.GetModGroups()[0];
            group.Options[0].Control!.Select(5);
            group.Options[1].Control!.Select(11.7f);
            group.Options[2].Control!.Select(0.75f);
            group.Options[1].Control!.Select(12);
            group.Options[2].Control!.Select(float.NaN);
            SequenceEqual(new[] { DayOfWeek.Friday }, chosen, "choice notifies with the enum value");
            SequenceEqual(new[] { 12 }, counts, "rounded duplicate and unrelated owner do not notify");
            SequenceEqual(new[] { 0.75f }, rates, "invalid edits never notify");
            Equal(DayOfWeek.Friday, difficulty.Value, "enum choice");
            Equal(12, count.Value, "whole units");
            Equal(8, other.Value, "other owner unaffected");
            Equal(0.75f, rate.Value, "slider updates typed value");
            Throws<ArgumentOutOfRangeException>(() => options.FloatRange("rate", "rate", float.NaN, (0f, 1f), "tip"), "nonfinite selection");
            Throws<InvalidOperationException>(() => options.Toggle("items", "items", tip: "tip"), "conflicting control type");
            Throws<ArgumentOutOfRangeException>(() => options.IntRange("oversized", "items", 1, (0, 16777217), "tip"), "slider cannot represent adjacent integers");
            var reopened = options.IntRange("items", "items", 4, (1, 12), "tip");
            Equal(3, NewGameRuntime.GetModGroups()[0].Options.Length, "failed and repeated declarations add no rows");
            var starts = new List<(DayOfWeek, int, float, int)>();
            using var subscription = owner.OnNewGame(_ => starts.Add((difficulty, reopened, rate, other)));
            NewGameRuntime.RunNewGameCallbacks(new GameData(), false, false);
            Equal((DayOfWeek.Friday, 12, 0.75f, 8), starts[0], "creation consumes edits after rejected and repeated declarations");
            NewGameRuntime.ResetAllToDefaults();
            Equal(4, count.Value, "reset integer");
            Equal(1.25f, rate.Value, "reset float");
            Equal(DayOfWeek.Monday, difficulty.Value, "reset choice");
            Equal(4, reopened.Value, "both handles see reset");
            NewGameRuntime.GetModGroups()[0].Options[1].Control!.Select(9);
            Equal(9, count.Value, "old handle sees changes through rebuilt page");
            NewGameRuntime.ResetForNewGalaxySelect();
            NewGameRuntime.RunNewGameCallbacks(new GameData(), false, false);
            Equal(2, starts.Count, "one notification per galaxy");
            Equal((DayOfWeek.Monday, 4, 1.25f, 8), starts[1], "new galaxy starts with original defaults");
            SequenceEqual(new[] { DayOfWeek.Friday, DayOfWeek.Monday }, chosen, "manual reset notifies the choice");
            SequenceEqual(new[] { 12, 4, 9 }, counts, "reopening silently resets the slider after a manual reset and another edit");
            SequenceEqual(new[] { 0.75f, 1.25f }, rates, "manual reset notifies the float slider once");
            subscription.Dispose();
            NewGameRuntime.ResetForTests();
            CrossModPrefixOwnershipAndOrdering();
            NewGameRuntime.ResetForTests();
            ProviderEvaluatesOnceOutsideLock();
            NewGameRuntime.ResetForTests();
            ProviderFailureFallbackAndRecovery();
            NewGameRuntime.ResetForTests();
            ResetReevaluatesProviderOutsideLock();
            NewGameRuntime.ResetForTests();
            ResetFailureIsolationAndCallbackOrder();
            NewGameRuntime.ResetForTests();
            ResetCallbackReentrySkipsStaleNotification();
            NewGameRuntime.ResetForTests();
            SelectionSubscriptionsSurviveReentry();
        }
        finally
        {
            NewGameRuntime.ResetForTests();
        }
    }

    private static void CrossModPrefixOwnershipAndOrdering()
    {
        const string alpha = "mod.alpha";
        const string beta = "mod.beta";
        var alphaToggle = NewGameRuntime.RegisterToggle(alpha, "fastStart", "Alpha Fast Start", "Tip", true);
        var betaToggle = NewGameRuntime.RegisterToggle(beta, "fastStart", "Beta Fast Start", "Tip", false);

        Equal("mod.alpha:fastStart", alphaToggle.Id, "local ID gets the owner prefix");
        Equal("mod.beta:fastStart", betaToggle.Id, "same local ID stays isolated per mod");
        Equal("mod.alpha:fastStart", NewGameRuntime.QualifyId(alpha, "mod.alpha:fastStart"), "own qualified ID is accepted");
        Equal("mod.beta:flag", NewGameRuntime.QualifyId(beta, " mod.beta:flag "), "own qualified ID trims whitespace");
        Throws<ArgumentException>(() => NewGameRuntime.QualifyId(beta, "mod.alpha:fastStart"), "foreign prefix is rejected");
        Throws<ArgumentException>(() => NewGameRuntime.QualifyId(beta, "mod.alpha:late"), "foreign prefix is rejected before the owner registers");
        Throws<ArgumentException>(() => NewGameRuntime.QualifyId(beta, "MOD.BETA:flag"), "prefix ownership is ordinal");
        Throws<ArgumentException>(() => NewGameRuntime.QualifyId(beta, "mod.beta:"), "qualified ID needs a local key");

        Throws<ArgumentException>(() => NewGameRuntime.RegisterToggle(beta, "mod.alpha:fastStart", "Hijack", "Tip", false),
            "cross-mod registration cannot overwrite another mod's toggle");
        Equal("Alpha Fast Start", NewGameRuntime.GetToggleStates()[0].Title, "rejected hijack leaves the original title intact");
        True(NewGameRuntime.IsEnabled(alphaToggle.Id), "rejected hijack leaves the original value intact");
        Equal(2, NewGameRuntime.GetToggleStates().Length, "rejected hijack adds no row");

        var betaContext = new NewGameOptionContext(beta);
        Throws<ArgumentException>(() => betaContext.Toggle("mod.alpha:fastStart", "Hijack", tip: "Tip"),
            "context rejects a foreign prefix");
        Throws<ArgumentException>(() => betaContext.IsEnabled("mod.alpha:fastStart"),
            "context read rejects a foreign prefix");
        var alphaContext = new NewGameOptionContext(alpha);
        True(alphaContext.IsEnabled("mod.alpha:fastStart"), "context accepts its own qualified ID");
        True(alphaContext.IsEnabled("fastStart"), "context accepts a local ID");

        Throws<ArgumentException>(() => NewGameRuntime.RegisterToggle("mod.delta", "mod.gamma:late", "Hijack", "Tip", false),
            "out-of-order registration cannot squat on an unregistered mod prefix");
        var deltaToggle = NewGameRuntime.RegisterToggle("mod.delta", "late", "Delta Late", "Tip", false);
        var gammaToggle = NewGameRuntime.RegisterToggle("mod.gamma", "late", "Gamma Late", "Tip", false);
        Equal("mod.delta:late", deltaToggle.Id, "later mod gets its own qualified ID");
        Equal("mod.gamma:late", gammaToggle.Id, "earlier prefix is now owned by its mod");
        True(NewGameRuntime.SetEnabled(deltaToggle.Id, true), "later mod toggle updates");
        False(NewGameRuntime.IsEnabled(gammaToggle.Id), "cross-mod same local ID remains isolated");

        var updated = NewGameRuntime.RegisterToggle(alpha, "mod.alpha:fastStart", "Alpha Renamed", "Tip", true);
        Equal("mod.alpha:fastStart", updated.Id, "own qualified re-registration keeps the ID");
        Equal(4, NewGameRuntime.GetToggleStates().Length, "qualified re-registration does not add a row");
        Equal("Alpha Renamed", NewGameRuntime.GetToggleStates()[0].Title, "qualified re-registration updates the existing row");
    }

    private static void ProviderEvaluatesOnceOutsideLock()
    {
        var alpha = new NewGameOptionContext("mod.alpha");
        var beta = new NewGameOptionContext("mod.beta");
        var baseToggle = alpha.Toggle("base", "Base", false, "Tip");

        var calls = 0;
        var workerFinished = false;
        var dynamicToggle = beta.Toggle("dynamic", "Dynamic", () =>
        {
            calls++;
            workerFinished = Task.Run(() => NewGameRuntime.SetEnabled(baseToggle.Id, true)).Wait(2000);
            return true;
        }, tip: "Tip");

        Equal(1, calls, "provider is evaluated once during registration");
        True(workerFinished, "registration provider runs outside the runtime lock");
        True(NewGameRuntime.IsEnabled(baseToggle.Id), "reentrant update from the provider succeeds");
        True(NewGameRuntime.IsEnabled(dynamicToggle.Id), "dynamic default is applied");
        True(dynamicToggle.Value, "the selection exposes the provider default");

        NewGameRuntime.SetEnabled(dynamicToggle.Id, false);
        var reRegistrationCalls = 0;
        var reRegistered = beta.Toggle("dynamic", "Dynamic Renamed", () =>
        {
            reRegistrationCalls++;
            return true;
        }, tip: "Tip");
        Equal(1, reRegistrationCalls, "re-registration evaluates the provider once");
        False(NewGameRuntime.IsEnabled(dynamicToggle.Id), "user-changed value survives re-registration");
        False(reRegistered.Value, "new and old handles share the player edit");
        Equal("Dynamic Renamed", NewGameRuntime.GetToggleStates()[1].Title, "re-registration updates the visible title");
        Equal(2, NewGameRuntime.GetToggleStates().Length, "re-registration keeps a single row");

        var nestedToggle = beta.Toggle("nested", "Nested", () =>
        {
            NewGameRuntime.RegisterToggle("mod.gamma", "inside", "Inside", "Tip", true);
            return false;
        }, tip: "Tip");
        False(NewGameRuntime.IsEnabled(nestedToggle.Id), "provider result applies after reentrant registration");
        True(NewGameRuntime.IsEnabled("mod.gamma:inside"), "reentrant registration from the provider is retained");
        Equal(4, NewGameRuntime.GetToggleStates().Length, "reentrant registration adds its own row");
    }

    private static void ProviderFailureFallbackAndRecovery()
    {
        var alpha = new NewGameOptionContext("mod.alpha");
        var warnings = DspCore.Logger!.WarningCount;
        var calls = 0;
        var failing = alpha.Toggle("failing", "Failing", () =>
        {
            calls++;
            throw new InvalidOperationException("provider boom");
        }, tip: "Tip");
        Equal(1, calls, "throwing provider is evaluated once");
        Equal(warnings + 1, DspCore.Logger.WarningCount, "provider failure logs one warning");
        False(failing.Value, "failed provider registration falls back to false");
        False(NewGameRuntime.IsEnabled(failing.Id), "failed provider still registers the toggle");
        Equal(1, NewGameRuntime.GetToggleStates().Length, "failed provider leaves one row");

        var recovered = alpha.Toggle("failing", "Failing", () => true, tip: "Tip");
        True(recovered.Value, "re-registration resolves the recovered provider");
        True(NewGameRuntime.IsEnabled(failing.Id), "untouched value follows the recovered default");

        warnings = DspCore.Logger.WarningCount;
        var direct = NewGameRuntime.RegisterToggle("mod.beta", "direct", "Direct", "Tip", true,
            () => throw new InvalidOperationException("provider boom"));
        Equal(warnings + 1, DspCore.Logger.WarningCount, "direct provider failure logs one warning");
        True(direct.DefaultValue, "explicit default is the fallback for a failing provider");
        True(NewGameRuntime.IsEnabled(direct.Id), "explicit fallback is applied");
    }

    private static void ResetReevaluatesProviderOutsideLock()
    {
        var alpha = new NewGameOptionContext("mod.alpha");
        var beta = new NewGameOptionContext("mod.beta");
        var backing = false;
        var providerCalls = 0;
        var callbackCount = 0;
        var lastCallback = false;
        var dynamicToggle = alpha.Toggle("dynamic", "Dynamic",
            () =>
            {
                providerCalls++;
                return backing;
            }, "Tip");
        using var dynamicSubscription = dynamicToggle.OnChanged(value =>
        {
            callbackCount++;
            lastCallback = value;
            backing = value;
        });

        Equal(1, providerCalls, "registration evaluates the provider once");
        False(dynamicToggle.Value, "initial selection comes from the provider");

        backing = true;
        NewGameRuntime.ResetAllToDefaults();
        Equal(2, providerCalls, "ResetAllToDefaults re-evaluates the provider once");
        True(NewGameRuntime.IsEnabled(dynamicToggle.Id), "ResetAllToDefaults uses the re-evaluated provider value");
        Equal(1, callbackCount, "changed value notifies onChanged once");
        True(lastCallback, "onChanged receives the re-evaluated default");
        True(backing, "onChanged writes the reset value back to the backing config");

        NewGameRuntime.ResetAllToDefaults();
        Equal(3, providerCalls, "repeat reset re-evaluates the provider");
        Equal(1, callbackCount, "unchanged reset does not notify onChanged");

        backing = false;
        NewGameRuntime.ResetForNewGalaxySelect();
        Equal(4, providerCalls, "galaxy select reset re-evaluates the provider");
        False(NewGameRuntime.IsEnabled(dynamicToggle.Id), "galaxy select reset applies the provider value");
        Equal(1, callbackCount, "galaxy select reset does not notify onChanged");

        var resetProviderCalls = 0;
        var workerFinished = false;
        var reentrantToggle = beta.Toggle("reentrant", "Reentrant", () =>
        {
            resetProviderCalls++;
            if (resetProviderCalls == 2)
            {
                workerFinished = Task.Run(() =>
                {
                    NewGameRuntime.RegisterToggle("mod.gamma", "late", "Late", "Tip", true);
                    return NewGameRuntime.IsEnabled("mod.gamma:late");
                }).Wait(2000);
            }
            return false;
        }, tip: "Tip");
        Equal(1, resetProviderCalls, "reentrant toggle provider evaluated at registration");
        NewGameRuntime.ResetAllToDefaults();
        Equal(2, resetProviderCalls, "reset re-evaluates the reentrant provider");
        True(workerFinished, "reset provider runs outside the runtime lock");
        True(NewGameRuntime.IsEnabled("mod.gamma:late"), "registration from the reset provider is retained");
        Equal(3, NewGameRuntime.GetToggleStates().Length, "reset provider registration adds a third row");
        False(NewGameRuntime.IsEnabled(reentrantToggle.Id), "reentrant toggle resets to the provider value");

        var callbackTarget = beta.Toggle("callbackTarget", "Callback Target", false, "Tip");
        var callbackWorkerFinished = false;
        var callbackSource = alpha.Toggle("callbackSource", "Callback Source", () => false, "Tip");
        using var callbackSubscription = callbackSource.OnChanged(value =>
        {
            if (!value) return;
            callbackWorkerFinished = Task.Run(() => NewGameRuntime.SetEnabled(callbackTarget.Id, true)).Wait(2000);
        });
        NewGameRuntime.SetEnabled(callbackSource.Id, true);
        True(callbackWorkerFinished, "onChanged callback runs outside the runtime lock");
        True(NewGameRuntime.IsEnabled(callbackTarget.Id), "reentrant SetEnabled from the callback succeeds");
    }

    private static void ResetFailureIsolationAndCallbackOrder()
    {
        var alpha = new NewGameOptionContext("mod.alpha");
        var beta = new NewGameOptionContext("mod.beta");
        var shouldThrow = false;
        var stateful = alpha.Toggle("stateful", "Stateful", () =>
        {
            if (shouldThrow) throw new InvalidOperationException("provider boom");
            return true;
        }, tip: "Tip");
        True(NewGameRuntime.IsEnabled(stateful.Id), "stateful default starts true");
        NewGameRuntime.SetEnabled(stateful.Id, false);

        var normalBacking = false;
        var normalNotified = 0;
        var order = new List<string>();
        var normal = beta.Toggle("normal", "Normal", () => normalBacking, "Tip");
        using var normalSubscription = normal.OnChanged(value =>
        {
            normalNotified++;
            order.Add("normal:" + value);
        });
        NewGameRuntime.SetEnabled(normal.Id, true);

        var throwingNotified = 0;
        var throwingCallback = alpha.Toggle("throwingCallback", "Throwing Callback", () => false, "Tip");
        using var throwingSubscription = throwingCallback.OnChanged(value =>
        {
            throwingNotified++;
            if (!value) throw new InvalidOperationException("callback boom");
        });
        NewGameRuntime.SetEnabled(throwingCallback.Id, true);

        var after = beta.Toggle("after", "After", () => false, "Tip");
        using var afterSubscription = after.OnChanged(value => order.Add("after:" + value));
        NewGameRuntime.SetEnabled(after.Id, true);
        order.Clear();

        var warnings = DspCore.Logger!.WarningCount;
        shouldThrow = true;
        NewGameRuntime.ResetAllToDefaults();
        Equal(warnings + 2, DspCore.Logger.WarningCount, "provider and callback failures each log one warning");
        True(NewGameRuntime.IsEnabled(stateful.Id), "throwing provider falls back to the descriptor default");
        False(NewGameRuntime.IsEnabled(normal.Id), "other toggles still reset after a provider failure");
        Equal(2, normalNotified, "normal reset callback runs once for the reset");
        False(NewGameRuntime.IsEnabled(throwingCallback.Id), "state resets despite a callback exception");
        Equal(2, throwingNotified, "throwing callback is invoked once for the reset");
        False(NewGameRuntime.IsEnabled(after.Id), "later toggles still reset after a callback failure");
        SequenceEqual(new[] { "normal:False", "after:False" }, order, "reset callbacks follow registration order across mods");

        shouldThrow = false;
        normalBacking = true;
        NewGameRuntime.ResetAllToDefaults();
        True(NewGameRuntime.IsEnabled(normal.Id), "provider recovery applies on the next reset");
        True(NewGameRuntime.IsEnabled(stateful.Id), "stateful toggle stays at its default");
    }

    private static void ResetCallbackReentrySkipsStaleNotification()
    {
        var alpha = new NewGameOptionContext("mod.alpha");
        var beta = new NewGameOptionContext("mod.beta");
        var betaNotified = new List<bool>();
        var alphaToggle = alpha.Toggle("alpha", "Alpha", () => false, "Tip");
        using var alphaToggleSubscription = alphaToggle.OnChanged(_ => NewGameRuntime.SetEnabled("mod.beta:beta", true));
        var betaToggle = beta.Toggle("beta", "Beta", () => false, "Tip");
        using var betaToggleSubscription = betaToggle.OnChanged(value => betaNotified.Add(value));

        NewGameRuntime.SetEnabled(alphaToggle.Id, true);
        NewGameRuntime.SetEnabled(betaToggle.Id, true);
        betaNotified.Clear();
        NewGameRuntime.ResetAllToDefaults();

        False(NewGameRuntime.IsEnabled(alphaToggle.Id), "source toggle resets to its default");
        True(NewGameRuntime.IsEnabled(betaToggle.Id), "reentrant SetEnabled wins over the reset apply");
        SequenceEqual(new[] { true }, betaNotified, "stale reset notification is skipped after a reentrant change");
        NewGameRuntime.ResetAllToDefaults();
        False(betaToggle.Value, "next independent reset clears the reentrant choice");
        SequenceEqual(new[] { true, false }, betaNotified, "stale notification suppression ends with its dispatch");
    }

    private static void SelectionSubscriptionsSurviveReentry()
    {
        var options = DspCore.Bind("selection.listeners", ModKind.Standard).NewGameOptions;
        var toggle = options.Toggle("on", "On");
        Throws<ArgumentNullException>(() => toggle.OnChanged(null!), "null handler rejected");
        var seen = new List<bool>();
        using var failing = toggle.OnChanged(_ => throw new InvalidOperationException("handler failure"));
        using var first = toggle.OnChanged(seen.Add);
        var second = options.Toggle("on", "On").OnChanged(seen.Add);
        NewGameRuntime.SetEnabled(toggle.Id, true);
        second.Dispose();
        second.Dispose();
        NewGameRuntime.SetEnabled(toggle.Id, true);
        NewGameRuntime.SetEnabled(toggle.Id, false);
        SequenceEqual(new[] { true, true, false }, seen, "duplicate subscriptions are independent across handles and failures");

        var count = options.IntRange("count", "Count", 1, (1, 5));
        var slider = NewGameRuntime.GetModGroups()[0].Options[1].Control!;
        var edits = new List<int>();
        using var redirect = count.OnChanged(value => { if (value == 2) slider.Select(3); });
        using var observer = count.OnChanged(edits.Add);
        slider.Select(2);
        Equal(3, count.Value, "a listener can replace a slider edit");
        SequenceEqual(new[] { 3 }, edits, "later listeners skip a superseded edit");
        using var changeOnReset = toggle.OnChanged(value => { if (!value) slider.Select(4); });
        NewGameRuntime.SetEnabled(toggle.Id, true);
        NewGameRuntime.ResetAllToDefaults();
        SequenceEqual(new[] { 3, 4 }, edits, "a toggle callback supersedes the queued slider reset");
        NewGameRuntime.ResetAllToDefaults();
        SequenceEqual(new[] { 3, 4, 1 }, edits, "future independent slider resets still notify");
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
        }
    }

    private static void True(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static void False(bool value, string message)
    {
        if (value) throw new InvalidOperationException(message);
    }

    private static void Throws<TException>(Action action, string message)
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

        throw new InvalidOperationException(message + ": expected " + typeof(TException).Name);
    }

    private static void SequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string message)
    {
        using var expectedEnumerator = expected.GetEnumerator();
        using var actualEnumerator = actual.GetEnumerator();
        while (true)
        {
            var hasExpected = expectedEnumerator.MoveNext();
            var hasActual = actualEnumerator.MoveNext();
            if (hasExpected != hasActual)
            {
                throw new InvalidOperationException(message + ": sequence lengths differ");
            }
            if (!hasExpected) return;
            if (!EqualityComparer<T>.Default.Equals(expectedEnumerator.Current, actualEnumerator.Current))
            {
                throw new InvalidOperationException($"{message}: expected {expectedEnumerator.Current}, got {actualEnumerator.Current}");
            }
        }
    }
}
