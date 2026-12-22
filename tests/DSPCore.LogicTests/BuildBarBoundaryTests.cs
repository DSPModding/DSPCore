using System;
using System.Collections.Generic;
using System.Linq;
using DSPCore;

namespace DSPCore.LogicTests;

internal static class BuildBarBoundaryTests
{
    internal static void Run()
    {
        SupportedSlotBounds();
        RejectsOutOfRangeWithoutSideEffects();
        IsolatesDeferredResolverExceptions();
        PermanentlyFailingResolverRequiresExplicitRetry();
        DeferredResolverReentryIsSafe();
        DeferredAndImmediateConflictOrdering();
        AuthorBindFacadeReportsConflicts();
    }

    private static void AuthorBindFacadeReportsConflicts()
    {
        var mod = new ModContext("buildbar.facade", ModKind.Standard, AppContext.BaseDirectory, typeof(BuildBarBoundaryTests).Assembly, null);
        var slot = new BuildBarSlot(3, 2, 1);
        True(mod.BindBuildBar(slot, 1001), "first facade bind accepted");
        True(mod.BindBuildBar(slot, 1001), "same-item facade bind accepted");
        Equal(0, DspCore.Diagnostics.GetIssues().Count(issue => issue.Code == "buildbar.bind.failed"),
            "accepted facade binds do not record diagnostics");

        False(mod.BindBuildBar(slot, 1002), "occupied facade bind rejected by default policy");
        var conflict = DspCore.Diagnostics.GetIssues().LastOrDefault(issue => issue.Code == "buildbar.bind.failed");
        True(conflict != null && conflict.OwnerModGuid == mod.Guid && conflict.Message.Contains("Occupied") &&
            conflict.Message.Contains("1001") && conflict.Message.Contains("1002"),
            "conflict diagnostic includes status and both item ids");
        True(mod.BindBuildBar(slot, 1002, BuildBarConflictPolicy.ReplaceExisting), "explicit replacement accepted");
        Equal(1002, DspCore.BuildBar.GetEffectiveBindings()[slot], "replacement becomes effective binding");
        Equal(1, DspCore.Diagnostics.GetIssues().Count(issue => issue.Code == "buildbar.bind.failed"),
            "replacement does not record another diagnostic");

        False(mod.BindBuildBar(new BuildBarSlot(3, 1, 0), 1003), "invalid facade bind rejected");
        var invalid = DspCore.Diagnostics.GetIssues().LastOrDefault(issue => issue.Code == "buildbar.bind.failed");
        True(invalid != null && invalid.Message.Contains("Invalid"), "invalid facade bind records diagnostic");
    }

    private static void SupportedSlotBounds()
    {
        var registry = new BuildBarRegistry();
        var row1Defense = new BuildBarSlot(9, 1, 1);
        var row1Max = new BuildBarSlot(15, 1, 12);
        var extendedDefense = new BuildBarSlot(9, 2, 12);
        var extendedMax = new BuildBarSlot(9, 64, 12);
        var defaults = new[] { (extendedMax, 1004), (row1Defense, 1001), (extendedDefense, 1003), (row1Max, 1002) };
        foreach (var (slot, item) in defaults)
        {
            Equal(BuildBarBindStatus.Applied, registry.BindQuickBarWithResult(slot, item).Status, "supported slot " + slot);
            Equal(64, registry.GetMaxRow(), "adding a lower row cannot shrink the menu");
        }
        var original = registry.GetEffectiveBindings();
        True(registry.SetPlayerOverride(extendedMax, 0), "player clear accepted at maximum extended row");
        True(registry.SetPlayerOverride(new BuildBarSlot(15, 1, 12), 1005), "player override accepted at row-1 maximum");
        True(registry.SetPlayerOverride(new BuildBarSlot(9, 1, 1), 0), "player clear accepted on row-1 defense bar");
        var customized = registry.GetEffectiveBindings();
        Equal(2, customized.Count, "two clears hide only their own slots");
        Equal(1005, customized[row1Max], "player replacement visible");
        Equal(1003, customized[extendedDefense], "defense row remains reachable");
        Equal(2, registry.GetMaxRow(), "hidden last row no longer expands menu");
        Equal(1004, original[extendedMax], "player edits preserve published snapshot");
        True(registry.ClearPlayerOverride(extendedMax), "restore highest slot");
        Equal(64, registry.GetMaxRow(), "restoring highest slot expands menu again");
        False(registry.GetEffectiveBindings().ContainsKey(row1Defense), "other clear survives");
        registry.ClearPlayerOverrides();
        var restored = registry.GetEffectiveBindings();
        foreach (var (slot, item) in defaults) Equal(item, restored[slot], "reset restores author defaults");
    }

    private static void RejectsOutOfRangeWithoutSideEffects()
    {
        var registry = new BuildBarRegistry();
        var existing = new BuildBarSlot(3, 1, 1);
        Equal(BuildBarBindStatus.Applied, registry.BindQuickBarWithResult(existing, 1001).Status, "baseline binding");
        var version = registry.Version;
        var invalidSlots = new[]
        {
            new BuildBarSlot(0, 1, 1),
            new BuildBarSlot(16, 1, 1),
            new BuildBarSlot(3, 0, 1),
            new BuildBarSlot(3, 1, 0),
            new BuildBarSlot(3, 1, 13),
            new BuildBarSlot(10, 2, 1),
            new BuildBarSlot(3, 65, 1),
            new BuildBarSlot(int.MaxValue, 1, 1),
            new BuildBarSlot(3, 1, int.MaxValue)
        };
        foreach (var slot in invalidSlots)
        {
            var result = registry.BindQuickBarWithResult(slot, 2002);
            Equal(BuildBarBindStatus.Invalid, result.Status, "out-of-range bind rejected: " + slot);
            False(registry.BindQuickBar(slot, 2002), "bool bind rejected: " + slot);
            False(registry.SetPlayerOverride(slot, 2002), "override rejected: " + slot);
            var resolverCalls = 0;
            False(registry.BindQuickBarDeferred(slot, () => { resolverCalls++; return 2002; }), "deferred bind rejected: " + slot);
            Equal(0, resolverCalls, "invalid deferred slot does not invoke resolver: " + slot);
        }

        Equal(BuildBarBindStatus.Invalid, registry.BindQuickBarWithResult(new BuildBarSlot(3, 1, 2), 0).Status, "zero item id rejected");
        False(registry.SetPlayerOverride(existing, -1), "negative override item id rejected");
        Equal(version, registry.Version, "rejected requests do not bump version");
        Equal(1, registry.GetAll().Count, "rejected requests do not write author bindings");
        Equal(0, registry.GetPlayerOverrides().Count, "rejected requests do not write player overrides");
        Equal(1, registry.GetEffectiveBindings().Count, "rejected requests do not change effective bindings");
        Equal(1001, registry.GetEffectiveBindings()[existing], "baseline binding intact");

        var pendingCalls = 0;
        True(registry.BindQuickBarDeferred(new BuildBarSlot(2, 2, 1), () =>
        {
            pendingCalls++;
            return pendingCalls == 1 ? 0 : 3003;
        }), "pending deferred accepted");
        Equal(1, pendingCalls, "registration probes resolver once");
        Equal(BuildBarBindStatus.Invalid, registry.BindQuickBarWithResult(new BuildBarSlot(16, 1, 1), 2002).Status, "invalid bind rejected while deferred pending");
        Equal(1, pendingCalls, "invalid bind does not materialize deferred bindings");
        Equal(3003, registry.GetEffectiveBindings()[new BuildBarSlot(2, 2, 1)], "later valid read materializes deferred binding");
        Equal(2, pendingCalls, "valid read resolves pending binding");
    }

    private static void IsolatesDeferredResolverExceptions()
    {
        var warnings = DspCore.Logger!.WarningCount;
        var registry = new BuildBarRegistry();
        var first = new BuildBarSlot(2, 2, 1);
        var middle = new BuildBarSlot(2, 2, 2);
        var last = new BuildBarSlot(2, 2, 3);
        var phase = 0;
        var firstCalls = 0;
        var middleCalls = 0;
        var lastCalls = 0;
        True(registry.BindQuickBarDeferred(first, () =>
        {
            firstCalls++;
            if (phase == 0) return 0;
            if (phase == 1) throw new InvalidOperationException("first failed");
            return 1001;
        }), "first deferred accepted");
        True(registry.BindQuickBarDeferred(middle, () =>
        {
            middleCalls++;
            if (phase == 0) return 0;
            if (phase == 1) throw new InvalidOperationException("middle failed");
            return 1002;
        }), "middle deferred accepted");
        True(registry.BindQuickBarDeferred(last, () =>
        {
            lastCalls++;
            return phase == 0 ? 0 : 1003;
        }), "last deferred accepted");

        phase = 1;
        var effective = registry.GetEffectiveBindings();
        Equal(1003, effective[last], "entry after throwing resolvers materialized");
        False(effective.ContainsKey(first), "throwing first resolver not applied");
        False(effective.ContainsKey(middle), "throwing middle resolver not applied");
        Equal(warnings + 2, DspCore.Logger.WarningCount, "each throwing resolver warns once");
        Equal(2, firstCalls, "first resolver probed once at registration and failed once on read");
        Equal(2, middleCalls, "middle resolver probed once at registration and failed once on read");
        Equal(2, lastCalls, "last resolver probed at registration and resolved on read");

        var cached = registry.GetEffectiveBindingsReadOnly();
        var version = registry.Version;
        for (var i = 0; i < 5; i++)
        {
            _ = registry.Version;
            _ = registry.GetEffectiveBindingsReadOnly();
            _ = registry.GetAll();
            _ = registry.GetMaxRow();
        }
        Equal(2, firstCalls, "quarantined first resolver is not retried by hot reads");
        Equal(2, middleCalls, "quarantined middle resolver is not retried by hot reads");
        Equal(warnings + 2, DspCore.Logger.WarningCount, "quarantined retries do not repeat warnings");
        True(ReferenceEquals(cached, registry.GetEffectiveBindingsReadOnly()), "failed retries keep cached snapshot valid");
        Equal(version, registry.Version, "failed retries do not bump version");

        phase = 2;
        registry.RetryFailedDeferredBindings();
        Equal(3, firstCalls, "explicit retry re-enables first resolver once");
        Equal(3, middleCalls, "explicit retry re-enables middle resolver once");
        registry.RetryFailedDeferredBindings();
        Equal((3, 3, 2), (firstCalls, middleCalls, lastCalls), "repeat retry skips recovered and never-failed entries");
        False(cached.ContainsKey(first), "recovery preserves previous menu snapshot");
        var recovered = registry.GetEffectiveBindings();
        Equal(1001, recovered[first], "failed first binding recovers");
        Equal(1002, recovered[middle], "failed middle binding recovers");
        Equal(1003, recovered[last], "materialized binding survives recovery");
        Equal(warnings + 2, DspCore.Logger.WarningCount, "recovery does not add warnings");
        True(registry.Version > version, "recovery invalidates version");

        var immediateWarnings = DspCore.Logger.WarningCount;
        var immediateRegistry = new BuildBarRegistry();
        var probeSlot = new BuildBarSlot(4, 2, 1);
        var probeCalls = 0;
        True(immediateRegistry.BindQuickBarDeferred(probeSlot, () =>
        {
            probeCalls++;
            if (probeCalls == 1) throw new InvalidOperationException("probe failed");
            return probeCalls == 2 ? 0 : 2001;
        }), "throwing registration probe is deferred");
        Equal(1, probeCalls, "registration probe called once");
        Equal(immediateWarnings + 1, DspCore.Logger.WarningCount, "registration probe exception warns once");
        False(immediateRegistry.GetAll().ContainsKey(probeSlot), "failed registration probe does not bind");
        Equal(1, probeCalls, "quarantined registration probe is not retried by reads");
        Equal(immediateWarnings + 1, DspCore.Logger.WarningCount, "quarantined registration probe keeps one warning");

        immediateRegistry.RetryFailedDeferredBindings();
        Equal(2, probeCalls, "explicit retry probes failed registration once");
        Equal(2001, immediateRegistry.GetAll()[probeSlot], "retry that returns zero stays pending until resolved on read");
        Equal(3, probeCalls, "pending retry resolves on next valid read");
        Equal(immediateWarnings + 1, DspCore.Logger.WarningCount, "retry does not repeat warning");

        var existingWarnings = DspCore.Logger.WarningCount;
        var existingRegistry = new BuildBarRegistry();
        var existingSlot = new BuildBarSlot(5, 1, 1);
        Equal(BuildBarBindStatus.Applied, existingRegistry.BindQuickBarWithResult(existingSlot, 1001).Status, "existing binding before failing deferred");
        var existingVersion = existingRegistry.Version;
        var existingCached = existingRegistry.GetEffectiveBindingsReadOnly();
        True(existingRegistry.BindQuickBarDeferred(existingSlot, () => throw new InvalidOperationException("existing slot failed")), "failing deferred on occupied slot accepted");
        Equal(existingWarnings + 1, DspCore.Logger.WarningCount, "failing deferred on occupied slot warns once");
        Equal(1001, existingRegistry.GetEffectiveBindings()[existingSlot], "failed deferred does not alter existing binding");
        Equal(existingVersion, existingRegistry.Version, "failed deferred on occupied slot does not bump version");
        True(ReferenceEquals(existingCached, existingRegistry.GetEffectiveBindingsReadOnly()), "failed deferred on occupied slot keeps cached snapshot");
        Equal(existingWarnings + 1, DspCore.Logger.WarningCount, "failed deferred retry on occupied slot does not repeat warning");
    }

    private static void PermanentlyFailingResolverRequiresExplicitRetry()
    {
        var warnings = DspCore.Logger!.WarningCount;
        var registry = new BuildBarRegistry();
        var slot = new BuildBarSlot(7, 3, 4);
        var calls = 0;
        var succeed = false;
        True(registry.BindQuickBarDeferred(slot, () =>
        {
            calls++;
            if (!succeed) throw new InvalidOperationException("permanent resolver failure");
            return 7001;
        }), "permanently failing deferred accepted");
        Equal(1, calls, "registration probes the failing resolver once");
        Equal(warnings + 1, DspCore.Logger.WarningCount, "registration failure warns once");

        var version = registry.Version;
        Equal(1, calls, "Version read does not retry quarantined resolver");
        var cached = registry.GetEffectiveBindingsReadOnly();
        for (var i = 0; i < 100; i++)
        {
            _ = registry.Version;
            _ = registry.GetEffectiveBindingsReadOnly();
            _ = registry.GetMaxRow();
        }
        Equal(1, calls, "hot reads keep quarantined resolver out of retry loop");
        Equal(warnings + 1, DspCore.Logger.WarningCount, "hot reads keep single warning");
        Equal(version, registry.Version, "quarantined resolver does not bump version");
        True(ReferenceEquals(cached, registry.GetEffectiveBindingsReadOnly()), "quarantined resolver keeps cached effective bindings");

        registry.RetryFailedDeferredBindings();
        Equal(2, calls, "explicit retry probes quarantined resolver once and fails again");
        Equal(warnings + 1, DspCore.Logger.WarningCount, "repeated failure does not warn again");
        Equal(version, registry.Version, "repeated failure does not bump version");
        True(ReferenceEquals(cached, registry.GetEffectiveBindingsReadOnly()), "repeated failure keeps cached effective bindings");

        _ = registry.Version;
        _ = registry.GetAll();
        Equal(2, calls, "repeated failure is quarantined again after explicit retry");

        succeed = true;
        registry.RetryFailedDeferredBindings();
        Equal(3, calls, "explicit retry resolves recovered binding once");
        Equal(7001, registry.GetEffectiveBindings()[slot], "recovered binding is projected");
        True(registry.Version > version, "recovery invalidates version");
        Equal(warnings + 1, DspCore.Logger.WarningCount, "recovery does not add warnings");
    }

    private static void DeferredResolverReentryIsSafe()
    {
        var registry = new BuildBarRegistry();
        var pending = new BuildBarSlot(2, 2, 1);
        var immediate = new BuildBarSlot(2, 2, 2);
        var cleared = new BuildBarSlot(2, 2, 3);
        var added = new BuildBarSlot(2, 2, 4);
        var phase = 0;
        var addedCalls = 0;
        var reentered = 0;
        True(registry.BindQuickBarDeferred(pending, () =>
        {
            if (phase == 0) return 0;
            reentered++;
            _ = registry.GetEffectiveBindings();
            _ = registry.Version;
            _ = registry.GetAll();
            registry.BindQuickBarWithResult(immediate, 1002);
            registry.BindQuickBarDeferred(added, () => ++addedCalls == 1 ? 0 : 1004);
            registry.SetPlayerOverride(cleared, 0);
            return 1001;
        }), "reentrant deferred binding accepted");

        phase = 1;
        var effective = registry.GetEffectiveBindings();
        Equal(1, reentered, "resolver reentered once without recursive materialization");
        Equal(1001, effective[pending], "reentrant deferred binding applied");
        Equal(1002, effective[immediate], "immediate binding created by reentrant resolver preserved");
        True(registry.GetPlayerOverrides().ContainsKey(cleared) && registry.GetPlayerOverrides()[cleared] == 0, "override created by reentrant resolver preserved");
        Equal(1, addedCalls, "deferred binding queued during materialization probes once");
        False(effective.ContainsKey(added), "deferred binding queued during materialization waits for next pass");
        var next = registry.GetEffectiveBindings();
        Equal(1004, next[added], "deferred binding queued during materialization resolves on next pass");
        Equal(2, addedCalls, "queued deferred binding resolved once");

        var sameRegistry = new BuildBarRegistry();
        var sameSlot = new BuildBarSlot(3, 2, 1);
        var samePhase = 0;
        True(sameRegistry.BindQuickBarDeferred(sameSlot, () =>
        {
            if (samePhase == 0) return 0;
            sameRegistry.BindQuickBarWithResult(sameSlot, 9999, BuildBarConflictPolicy.ReplaceExisting);
            return 1001;
        }, BuildBarConflictPolicy.KeepExisting), "same-slot reentrant deferred accepted");
        samePhase = 1;
        Equal(9999, sameRegistry.GetEffectiveBindings()[sameSlot], "reentrant immediate binding wins under KeepExisting");

        var replaceRegistry = new BuildBarRegistry();
        var replaceSlot = new BuildBarSlot(3, 2, 2);
        var replacePhase = 0;
        True(replaceRegistry.BindQuickBarDeferred(replaceSlot, () =>
        {
            if (replacePhase == 0) return 0;
            replaceRegistry.BindQuickBarWithResult(replaceSlot, 8888, BuildBarConflictPolicy.ReplaceExisting);
            return 1001;
        }, BuildBarConflictPolicy.ReplaceExisting), "same-slot reentrant replace deferred accepted");
        replacePhase = 1;
        Equal(1001, replaceRegistry.GetEffectiveBindings()[replaceSlot], "outer ReplaceExisting applies after reentrant bind");
    }

    private static void DeferredAndImmediateConflictOrdering()
    {
        var registry = new BuildBarRegistry();
        var keepSlot = new BuildBarSlot(3, 2, 1);
        var replaceSlot = new BuildBarSlot(3, 2, 2);
        var keepPhase = 0;
        var replacePhase = 0;
        var keepCalls = 0;
        var replaceCalls = 0;
        True(registry.BindQuickBarDeferred(keepSlot, () =>
        {
            keepCalls++;
            return keepPhase == 0 ? 0 : 1001;
        }, BuildBarConflictPolicy.KeepExisting), "deferred keep accepted");
        True(registry.BindQuickBarDeferred(replaceSlot, () =>
        {
            replaceCalls++;
            return replacePhase == 0 ? 0 : 1002;
        }, BuildBarConflictPolicy.ReplaceExisting), "deferred replace accepted");
        Equal(1, keepCalls, "keep registration probes once");
        Equal(1, replaceCalls, "replace registration probes once");

        Equal(BuildBarBindStatus.Applied, registry.BindQuickBarWithResult(keepSlot, 2001).Status, "immediate binding occupies keep slot");
        Equal(BuildBarBindStatus.Applied, registry.BindQuickBarWithResult(replaceSlot, 2002).Status, "immediate binding occupies replace slot");
        True(registry.SetPlayerOverride(replaceSlot, 0), "player clears slot before final ids arrive");
        keepPhase = 1;
        replacePhase = 1;
        var effective = registry.GetEffectiveBindings();
        Equal(2001, effective[keepSlot], "deferred KeepExisting does not replace later immediate binding");
        False(effective.ContainsKey(replaceSlot), "author replacement cannot undo player clear");
        Equal(1002, registry.GetAll()[replaceSlot], "replacement updates masked default");
        True(registry.ClearPlayerOverride(replaceSlot), "restore after id resolution");
        Equal(1002, registry.GetEffectiveBindings()[replaceSlot], "restoration reveals latest default");
        var keepAfter = keepCalls;
        var replaceAfter = replaceCalls;
        _ = registry.Version;
        _ = registry.GetAll();
        Equal(keepAfter, keepCalls, "dropped deferred KeepExisting entry is removed from pending");
        Equal(replaceAfter, replaceCalls, "applied deferred ReplaceExisting entry is removed from pending");

        var lateSlot = new BuildBarSlot(3, 2, 3);
        var lateCalls = 0;
        Equal(BuildBarBindStatus.Applied, registry.BindQuickBarWithResult(lateSlot, 3001).Status, "immediate binding before deferred");
        True(registry.BindQuickBarDeferred(lateSlot, () =>
        {
            lateCalls++;
            return lateCalls == 1 ? 0 : 3002;
        }), "deferred after immediate accepted");
        Equal(3001, registry.GetEffectiveBindings()[lateSlot], "deferred KeepExisting does not replace earlier immediate binding");
        var lateAfter = lateCalls;
        _ = registry.Version;
        Equal(lateAfter, lateCalls, "dropped late deferred entry is removed from pending");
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
        if (!value)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void False(bool value, string message)
    {
        if (value)
        {
            throw new InvalidOperationException(message);
        }
    }
}
