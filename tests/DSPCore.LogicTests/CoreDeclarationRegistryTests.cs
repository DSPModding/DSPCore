using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void FeatureAndModuleRegistries()
    {
        // Pre-initialization: duplicates replace descriptors, ordering is topological, and null callbacks/dependencies are metadata-only.
        DspCore.IsInitialized = false;
        var preOrder = new List<string>();
        var features = new FeatureRegistry();
        features.Register(new FeatureDescriptor("feat.consumer", "Consumer", 0, () => preOrder.Add("consumer"), new[] { "feat.provider" }));
        features.Register(new FeatureDescriptor("feat.provider", "Provider", 100, () => preOrder.Add("provider")));
        features.Register(new FeatureDescriptor("feat.metadata", "Metadata", 25, null, null));
        features.Register(new FeatureDescriptor("feat.empty", "Empty", 50, () => preOrder.Add("empty"), Array.Empty<string>()));
        features.Register(new FeatureDescriptor("feat.empty", "Replaced", 50, () => preOrder.Add("replaced"), Array.Empty<string>()));
        True(features.TryGet("feat.empty", out var replacedFeature) && replacedFeature.DisplayName == "Replaced", "pre-initialization duplicate replaces the feature descriptor");
        SequenceEqual(
            new[] { "feat.metadata", "feat.empty", "feat.provider", "feat.consumer" },
            features.GetAll().Select(item => item.Id),
            "features order by dependency topology, priority, and id");

        var preModules = new ModuleRegistry();
        preModules.Register(new ModuleDescriptor("mod.consumer", "Consumer", () => preOrder.Add("module-consumer"), new[] { "mod.provider" }));
        preModules.Register(new ModuleDescriptor("mod.metadata", "Metadata", null, null));
        preModules.Register(new ModuleDescriptor("mod.provider", "Provider", () => preOrder.Add("module-provider")));
        preModules.Register(new ModuleDescriptor("mod.provider", "Replaced", () => preOrder.Add("module-replaced")));
        True(preModules.TryGet("mod.provider", out var replacedModule) && replacedModule.DisplayName == "Replaced", "pre-initialization duplicate replaces the module descriptor");
        SequenceEqual(
            new[] { "mod.metadata", "mod.provider", "mod.consumer" },
            preModules.GetAll().Select(item => item.Id),
            "modules order by dependency topology and id");
        var moduleSnapshot = preModules.GetAll();
        preModules.Register(new ModuleDescriptor("mod.extra", "Extra", null, null));
        Equal(3, moduleSnapshot.Count, "module snapshot is not a live view");

        features.InitializeAll();
        preModules.InitializeAll();
        SequenceEqual(
            new[] { "replaced", "provider", "consumer", "module-replaced", "module-consumer" },
            preOrder,
            "batch initialization follows dependency order and treats null callbacks as metadata-only");
        Equal(0, DspCore.Errors.Reports.Count, "null callback and empty dependencies report no errors");
        features.InitializeAll();
        preModules.InitializeAll();
        Equal(5, preOrder.Count, "repeated InitializeAll does not re-run callbacks");

        int warningsBefore = DspCore.Logger!.WarningCount;
        features.Register(new FeatureDescriptor("feat.cycle-b", "CycleB", 0, null, new[] { "feat.cycle-a" }));
        features.Register(new FeatureDescriptor("feat.cycle-a", "CycleA", 10, null, new[] { "feat.cycle-b" }));
        var cyclicFeatures = features.GetAll().Select(item => item.Id).ToList();
        True(cyclicFeatures.Contains("feat.cycle-a") && cyclicFeatures.Contains("feat.cycle-b"), "cyclic features remain visible");
        True(DspCore.Logger.WarningCount > warningsBefore, "feature cycle fallback logs a warning");
        True(DspCore.Diagnostics.GetIssues().Any(issue => issue.Code == "core.feature.cycle"), "feature cycle diagnostic recorded");
        preModules.Register(new ModuleDescriptor("mod.cycle-b", "CycleB", null, new[] { "mod.cycle-a" }));
        preModules.Register(new ModuleDescriptor("mod.cycle-a", "CycleA", null, new[] { "mod.cycle-b" }));
        var cyclicModules = preModules.GetAll().Select(item => item.Id).ToList();
        True(cyclicModules.Contains("mod.cycle-a") && cyclicModules.Contains("mod.cycle-b"), "cyclic modules remain visible");
        True(DspCore.Diagnostics.GetIssues().Any(issue => issue.Code == "core.module.cycle"), "module cycle diagnostic recorded");

        NamedSaveExpect<ArgumentNullException>(() => features.Register(null!), "null feature descriptor rejected");
        NamedSaveExpect<ArgumentNullException>(() => preModules.Register(null!), "null module descriptor rejected");
        NamedSaveExpect<ArgumentException>(() => features.Register(new FeatureDescriptor(" ", "Blank", 0, null)), "blank feature id rejected");
        NamedSaveExpect<ArgumentException>(() => preModules.Register(new ModuleDescriptor("", "Blank", null)), "blank module id rejected");
        False(features.TryGet(null!, out _), "null feature lookup returns false");
        False(features.TryGet(" ", out _), "blank feature lookup returns false");
        False(preModules.TryGet(null!, out _), "null module lookup returns false");
        False(preModules.TryGet("", out _), "empty module lookup returns false");

        // Late registration after DSPCore started: registered dependencies run first, missing dependencies are not waited for.
        DspCore.IsInitialized = false;
        var lateOrder = new List<string>();
        var lateFeatures = new FeatureRegistry();
        lateFeatures.Register(new FeatureDescriptor("late.provider", "Provider", 100, () => lateOrder.Add("provider")));
        DspCore.IsInitialized = true;
        lateFeatures.Register(new FeatureDescriptor("late.consumer", "Consumer", 0, () => lateOrder.Add("consumer"), new[] { "late.provider" }));
        SequenceEqual(new[] { "provider", "consumer" }, lateOrder, "late registration initializes registered dependencies before the dependent");

        var missingOrder = new List<string>();
        var missingFeatures = new FeatureRegistry();
        missingFeatures.Register(new FeatureDescriptor("modA.consumer", "Consumer", 0, () => missingOrder.Add("consumer"), new[] { "modB.provider" }));
        SequenceEqual(new[] { "consumer" }, missingOrder, "unregistered dependency is not waited for");
        missingFeatures.Register(new FeatureDescriptor("modB.provider", "Provider", 100, () => missingOrder.Add("provider")));
        SequenceEqual(new[] { "consumer", "provider" }, missingOrder, "dependency registered later runs after the dependent");

        var edgeOrder = new List<string>();
        var edgeFeatures = new FeatureRegistry();
        edgeFeatures.Register(new FeatureDescriptor("edge.self", "Self", 0, () => edgeOrder.Add("self"), new string[] { null!, " ", "", "edge.self" }));
        SequenceEqual(new[] { "self" }, edgeOrder, "null, blank, and self dependency entries are ignored");

        // Reentrant registration during initialization must not treat the running dependency as completed.
        var reentryOrder = new List<string>();
        var reentryFeatures = new FeatureRegistry();
        reentryFeatures.Register(new FeatureDescriptor("modA.feature", "Feature", 0, () =>
        {
            reentryOrder.Add("A:start");
            reentryFeatures.Register(new FeatureDescriptor("modB.feature", "Feature", 0, () => reentryOrder.Add("B:init"), new[] { "modA.feature" }));
            reentryOrder.Add("A:end");
        }));
        SequenceEqual(new[] { "A:start", "A:end", "B:init" }, reentryOrder, "reentrant feature dependent waits for the in-progress dependency to finish");

        var immediateOrder = new List<string>();
        var immediateFeatures = new FeatureRegistry();
        immediateFeatures.Register(new FeatureDescriptor("modA.parent", "Parent", 0, () =>
        {
            immediateOrder.Add("parent:start");
            immediateFeatures.Register(new FeatureDescriptor("modB.child", "Child", 0, () => immediateOrder.Add("child:init")));
            immediateOrder.Add("parent:end");
        }));
        SequenceEqual(new[] { "parent:start", "child:init", "parent:end" }, immediateOrder, "unrelated late registration still initializes immediately inside the callback");

        var reentryModules = new List<string>();
        var reentryModuleRegistry = new ModuleRegistry();
        reentryModuleRegistry.Register(new ModuleDescriptor("modA.module", "Module", () =>
        {
            reentryModules.Add("A:start");
            reentryModuleRegistry.Register(new ModuleDescriptor("modB.module", "Module", () => reentryModules.Add("B:init"), new[] { "modA.module" }));
            reentryModules.Add("A:end");
        }));
        SequenceEqual(new[] { "A:start", "A:end", "B:init" }, reentryModules, "reentrant module dependent waits for the in-progress dependency to finish");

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

        var lateCycleOrder = new List<string>();
        var lateCycleFeatures = new FeatureRegistry();
        lateCycleFeatures.Register(new FeatureDescriptor("cycle.a", "A", 0, () => lateCycleOrder.Add("a"), new[] { "cycle.b" }));
        lateCycleFeatures.Register(new FeatureDescriptor("cycle.b", "B", 0, () => lateCycleOrder.Add("b"), new[] { "cycle.a" }));
        SequenceEqual(new[] { "a", "b" }, lateCycleOrder, "late registration does not wait for an undeclared dependency or rerun the first feature");

        // Duplicate registration after initialization started is rejected instead of silently replacing the descriptor.
        var duplicateOrder = new List<string>();
        var duplicateFeatures = new FeatureRegistry();
        duplicateFeatures.Register(new FeatureDescriptor("feat.dup", "First", 0, () => duplicateOrder.Add("first")));
        SequenceEqual(new[] { "first" }, duplicateOrder, "late feature initializes immediately once");
        NamedSaveExpect<InvalidOperationException>(() => duplicateFeatures.Register(new FeatureDescriptor("feat.dup", "Second", 0, () => duplicateOrder.Add("second"))), "initialized feature cannot be replaced");
        True(duplicateFeatures.TryGet("feat.dup", out var keptFeature) && keptFeature.DisplayName == "First", "rejected replacement keeps the original feature descriptor");
        SequenceEqual(new[] { "first" }, duplicateOrder, "rejected feature replacement never runs");
        var duplicateModules = new ModuleRegistry();
        duplicateModules.Register(new ModuleDescriptor("mod.dup", "First", () => duplicateOrder.Add("module-first")));
        NamedSaveExpect<InvalidOperationException>(() => duplicateModules.Register(new ModuleDescriptor("mod.dup", "Second", () => duplicateOrder.Add("module-second"))), "initialized module cannot be replaced");
        True(duplicateModules.TryGet("mod.dup", out var keptModule) && keptModule.DisplayName == "First", "rejected replacement keeps the original module descriptor");
        SequenceEqual(new[] { "first", "module-first" }, duplicateOrder, "rejected module replacement never runs");

        // A failed callback is reported once and does not prevent deferred or later dependents from initializing.
        int errorsBefore = DspCore.Errors.Reports.Count;
        var failureOrder = new List<string>();
        var failureModules = new ModuleRegistry();
        failureModules.Register(new ModuleDescriptor("modA.failing", "Failing", () =>
        {
            failureOrder.Add("failing:start");
            failureModules.Register(new ModuleDescriptor("modB.after", "After", () => failureOrder.Add("after:init"), new[] { "modA.failing" }));
            failureOrder.Add("failing:throw");
            throw new InvalidOperationException("boom");
        }));
        Equal(1, DspCore.Errors.Reports.Count - errorsBefore, "module initialization failure is reported once");
        failureModules.Register(new ModuleDescriptor("modC.dependent", "Dependent", () => failureOrder.Add("dependent:init"), new[] { "modA.failing" }));
        SequenceEqual(
            new[] { "failing:start", "failing:throw", "after:init", "dependent:init" },
            failureOrder,
            "deferred dependents initialize after a failed dependency returns");
        True(failureModules.TryGet("modA.failing", out _), "failed module remains registered");
        NamedSaveExpect<InvalidOperationException>(() => failureModules.Register(new ModuleDescriptor("modA.failing", "Again", () => failureOrder.Add("again"))), "failed initialization is not retried by replacement");
        Equal(1, DspCore.Errors.Reports.Count - errorsBefore, "rejected replacement adds no failure report");

        int featureErrorsBefore = DspCore.Errors.Reports.Count;
        var failingFeatures = new FeatureRegistry();
        failingFeatures.Register(new FeatureDescriptor("feat.fail", "Fail", 0, () => throw new InvalidOperationException("boom")));
        Equal(1, DspCore.Errors.Reports.Count - featureErrorsBefore, "feature initialization failure is reported once");

        // Cross-thread reentry: callbacks run outside the registry lock and in-progress dependencies defer dependents.
        var threadOrder = new List<string>();
        var threadFeatures = new FeatureRegistry();
        bool workerDone = false;
        threadFeatures.Register(new FeatureDescriptor("modA.outer", "Outer", 0, () =>
        {
            threadOrder.Add("outer:start");
            var worker = Task.Run(() =>
            {
                threadFeatures.Register(new FeatureDescriptor("modB.late", "Late", 0, () => threadOrder.Add("late:init"), new[] { "modA.outer" }));
                threadFeatures.Register(new FeatureDescriptor("modB.free", "Free", 0, () => threadOrder.Add("free:init")));
                _ = threadFeatures.GetAll();
                _ = threadFeatures.TryGet("modB.late", out _);
                workerDone = true;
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
