using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void ModuleDeclarationRegistry()
    {
        DspCore.IsInitialized = false;
        var preOrder = new List<string>();
        var preModules = new ModuleRegistry();
        preModules.Register(new ModuleDescriptor("mod.consumer", "Consumer", () => preOrder.Add("consumer"),
            int.MinValue, new[] { "mod.provider" }));
        preModules.Register(new ModuleDescriptor("mod.metadata", "Metadata", null));
        preModules.Register(new ModuleDescriptor("mod.provider", "Provider", () => preOrder.Add("provider"), 100));
        preModules.Register(new ModuleDescriptor("mod.z", "First", () => preOrder.Add("first")));
        preModules.Register(new ModuleDescriptor("mod.z", "Replaced", () => preOrder.Add("replaced"), -1, Array.Empty<string>()));
        preModules.Register(new ModuleDescriptor("mod.a", "Tie", () => preOrder.Add("tie"), -1));
        True(preModules.TryGet("mod.z", out var replaced) && replaced.DisplayNameKey == "Replaced" && replaced.Priority == -1,
            "pre-initialization duplicate replaces the module descriptor and priority");
        var snapshot = preModules.GetAll();
        preModules.Register(new ModuleDescriptor("mod.extra", "Extra", null));
        SequenceEqual(new[] { "mod.a", "mod.z", "mod.metadata", "mod.provider", "mod.consumer" }, snapshot.Select(item => item.Id),
            "module snapshot is independent and ordered by dependency topology, priority, then ordinal ID");
        preModules.InitializeAll();
        preModules.InitializeAll();
        SequenceEqual(new[] { "tie", "replaced", "provider", "consumer" }, preOrder,
            "batch initialization follows the snapshot order exactly once and skips metadata");
        Equal(0, DspCore.Errors.Reports.Count, "null callback and empty dependencies report no errors");

        int warningsBefore = DspCore.Logger!.WarningCount;
        var cycles = new ModuleRegistry();
        var cycleOrder = new List<string>();
        cycles.Register(new ModuleDescriptor("a", "A", () => cycleOrder.Add("a"), 10, new[] { "b" }));
        cycles.Register(new ModuleDescriptor("b", "B", () => cycleOrder.Add("b"), 0, new[] { "a" }));
        cycles.Register(new ModuleDescriptor("child", "Child", () => cycleOrder.Add("child"), -1, new[] { "a" }));
        SequenceEqual(new[] { "b", "a", "child" }, cycles.GetAll().Select(item => item.Id), "cycle fallback preserves downstream dependencies");
        cycles.InitializeAll();
        SequenceEqual(new[] { "b", "a", "child" }, cycleOrder, "cycle callbacks match the fallback order");
        True(DspCore.Logger.WarningCount > warningsBefore, "module cycle fallback logs a warning");
        True(DspCore.Diagnostics.GetIssues().Any(issue => issue.Code == "core.module.cycle"), "module cycle diagnostic recorded");

        NamedSaveExpect<ArgumentNullException>(() => preModules.Register(null!), "null module descriptor rejected");
        NamedSaveExpect<ArgumentException>(() => preModules.Register(new ModuleDescriptor(" ", "Blank", null)), "blank module id rejected");
        False(preModules.TryGet(null!, out _), "null module lookup returns false");
        False(preModules.TryGet("", out _), "empty module lookup returns false");
        False(preModules.TryGet(" ", out _), "blank module lookup returns false");

        var lateOrder = new List<string>();
        var lateModules = new ModuleRegistry();
        lateModules.Register(new ModuleDescriptor("late.provider", "Provider", () => lateOrder.Add("provider"), 100));
        DspCore.IsInitialized = true;
        lateModules.Register(new ModuleDescriptor("late.consumer", "Consumer", () => lateOrder.Add("consumer"),
            Dependencies: new[] { "late.provider", "late.provider" }));
        lateModules.Register(new ModuleDescriptor("late.ui", "UI", () => lateOrder.Add("ui"),
            int.MinValue, new[] { "late.provider", "late.consumer" }));
        lateModules.InitializeAll();
        SequenceEqual(new[] { "provider", "consumer", "ui" }, lateOrder,
            "shared dependencies run once across late registration and the next startup sweep");

        var missingOrder = new List<string>();
        var missingModules = new ModuleRegistry();
        missingModules.Register(new ModuleDescriptor("a", "A", () => missingOrder.Add("a"),
            Dependencies: new[] { null!, " ", "", "a", "b" }));
        SequenceEqual(new[] { "a" }, missingOrder, "missing, blank and self dependencies are ignored");
        missingModules.Register(new ModuleDescriptor("b", "B", () => missingOrder.Add("b"), -10, new[] { "a" }));
        SequenceEqual(new[] { "a", "b" }, missingOrder, "a later higher-priority dependency cannot rerun an initialized module");

        var reentryOrder = new List<string>();
        var reentry = new ModuleRegistry();
        reentry.Register(new ModuleDescriptor("parent", "Parent", () =>
        {
            reentryOrder.Add("start");
            reentry.Register(new ModuleDescriptor("a", "A", () => reentryOrder.Add("a"), 50, new[] { "parent" }));
            reentry.Register(new ModuleDescriptor("z", "Z", () => reentryOrder.Add("z"), -10, new[] { "parent" }));
            reentry.Register(new ModuleDescriptor("free", "Free", () => reentryOrder.Add("free")));
            reentryOrder.Add("end");
        }));
        SequenceEqual(new[] { "start", "free", "end", "z", "a" }, reentryOrder,
            "only dependents wait for the parent callback, then run in priority order");

        var selfOrder = new List<string>();
        var selfRegistry = new ModuleRegistry();
        bool rejected = false;
        selfRegistry.Register(new ModuleDescriptor("mod.self", "Self", () =>
        {
            selfOrder.Add("init");
            try
            {
                selfRegistry.Register(new ModuleDescriptor("mod.self", "Again", () => selfOrder.Add("again")));
            }
            catch (InvalidOperationException)
            {
                rejected = true;
            }
        }));
        True(rejected, "reentrant replacement is rejected while initialization is running");
        SequenceEqual(new[] { "init" }, selfOrder, "rejected reentrant replacement does not run");

        var duplicateOrder = new List<string>();
        var duplicateModules = new ModuleRegistry();
        duplicateModules.Register(new ModuleDescriptor("mod.dup", "First", () => duplicateOrder.Add("module-first")));
        NamedSaveExpect<InvalidOperationException>(() => duplicateModules.Register(new ModuleDescriptor("mod.dup", "Second", () => duplicateOrder.Add("module-second"))), "initialized module cannot be replaced");
        True(duplicateModules.TryGet("mod.dup", out var keptModule) && keptModule.DisplayNameKey == "First", "rejected replacement keeps the original module descriptor");
        SequenceEqual(new[] { "module-first" }, duplicateOrder, "rejected module replacement never runs");

        // A failed callback is reported once and does not prevent deferred or later dependents from initializing.
        int errorsBefore = DspCore.Errors.Reports.Count;
        var failureOrder = new List<string>();
        var failureModules = new ModuleRegistry();
        failureModules.Register(new ModuleDescriptor("modA.failing", "Failing", () =>
        {
            failureOrder.Add("failing:start");
            failureModules.Register(new ModuleDescriptor("modB.after", "After", () => failureOrder.Add("after:init"), Dependencies: new[] { "modA.failing" }));
            failureModules.Register(new ModuleDescriptor("modB.ui", "UI", () => failureOrder.Add("ui:init"),
                int.MinValue, new[] { "modB.after", "modA.failing" }));
            failureOrder.Add("failing:throw");
            throw new InvalidOperationException("boom");
        }));
        Equal(1, DspCore.Errors.Reports.Count - errorsBefore, "module initialization failure is reported once");
        failureModules.Register(new ModuleDescriptor("modC.dependent", "Dependent", () => failureOrder.Add("dependent:init"), Dependencies: new[] { "modA.failing" }));
        SequenceEqual(
            new[] { "failing:start", "failing:throw", "after:init", "ui:init", "dependent:init" },
            failureOrder,
            "deferred dependents initialize after a failed dependency returns");
        True(failureModules.TryGet("modA.failing", out _), "failed module remains registered");
        NamedSaveExpect<InvalidOperationException>(() => failureModules.Register(new ModuleDescriptor("modA.failing", "Again", () => failureOrder.Add("again"))), "failed initialization is not retried by replacement");
        Equal(1, DspCore.Errors.Reports.Count - errorsBefore, "rejected replacement adds no failure report");

        // Cross-thread reentry: callbacks run outside the registry lock and in-progress dependencies defer dependents.
        var threadOrder = new List<string>();
        var threadModules = new ModuleRegistry();
        bool workerDone = false;
        threadModules.Register(new ModuleDescriptor("modA.outer", "Outer", () =>
        {
            threadOrder.Add("outer:start");
            var worker = Task.Run(() =>
            {
                threadModules.Register(new ModuleDescriptor("modB.late", "Late", () => threadOrder.Add("late:init"), Dependencies: new[] { "modA.outer" }));
                threadModules.Register(new ModuleDescriptor("modB.free", "Free", () => threadOrder.Add("free:init")));
                workerDone = threadModules.TryGet("modB.late", out var pending) &&
                    threadModules.GetAll().Count(m => ReferenceEquals(m, pending)) == 1;
            });
            True(worker.Wait(2000), "worker thread can query and register during initialization");
            threadOrder.Add("outer:end");
        }));
        True(workerDone, "worker thread completed");
        SequenceEqual(
            new[] { "outer:start", "free:init", "outer:end", "late:init" },
            threadOrder,
            "cross-thread late registration defers in-progress dependencies and initializes unrelated declarations immediately");
    }
}
