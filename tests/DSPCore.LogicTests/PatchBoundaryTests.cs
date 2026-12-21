using System;
using System.Threading;
using System.Threading.Tasks;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void PatchBoundaryTests()
    {
        PatchRuntime.ResetForTests();
        try
        {
            PatchRuntime.ApplyRegisteredPatches(new object());
            var mod = DspCore.Bind("patch.integration", ModKind.Standard);
            var effects = new System.Collections.Generic.List<string>();
            var peer = DspCore.Bind("patch.peer", ModKind.Standard);
            mod.Patch("plain", () => effects.Add("plain"));
            mod.Patch("integration", () => effects.Add("missing plugin"), p => p.RequirePlugin("not.installed", "1.2.0"));
            mod.Patch("disabled", () => effects.Add("disabled"), p => p.When(() => false, () => "disabled"));
            SequenceEqual(new[] { "plain" }, effects, "only the unconditional patch runs");
            int registered = Patches.GetAll().Count;
            Reject<ArgumentException>(() => mod.Patch("invalid", () => effects.Add("invalid"), p => p.RequirePlugin(" ")));
            Equal(registered, Patches.GetAll().Count, "failed configuration leaves no registration");
            peer.Patch("plain", () => effects.Add("peer"));
            mod.Patch("invalid", () => effects.Add("corrected"));
            SequenceEqual(new[] { "plain", "peer", "corrected" }, effects,
                "a rejected configuration reserves no key and a peer can install the same local patch");
            PatchReentryBoundaries();
            PatchConditionExceptionRetries();
            PatchCrossModFailureBoundaries();
            PatchRegistrationGateBoundaries();
        }
        finally
        {
            PatchRuntime.ResetForTests();
        }
    }

    private static void PatchReentryBoundaries()
    {
        var registry = new PatchRegistry();
        int applied = 0;
        int nestedApplied = 0;
        PatchDescriptor? self = null;
        var nested = new PatchDescriptor("nested", "mod.a", () => nestedApplied++, "nested patch");
        self = new PatchDescriptor("reentrant", "mod.a", () =>
        {
            applied++;
            registry.Register(self!);
            registry.Register(nested);
        }, "reentrant patch");
        registry.Register(self);
        Equal(1, applied, "reentrant apply registers same patch only once");
        Equal(1, nestedApplied, "patch registered during apply runs once");
        registry.Register(self);
        Equal(1, applied, "applied patch does not run again");

        int conditionApplied = 0;
        PatchDescriptor? conditionSelf = null;
        conditionSelf = new PatchDescriptor("condition-reentrant", "mod.a", () => conditionApplied++, "condition reentry", IsEnabled: () =>
        {
            registry.Register(conditionSelf!);
            return true;
        });
        registry.Register(conditionSelf);
        Equal(1, conditionApplied, "condition reentry applies once");

        DspCore.Errors.Clear();
        Reject<ArgumentNullException>(() => registry.Register(null!));
        Reject<ArgumentException>(() => registry.Register(new PatchDescriptor(" ", "mod.a", () => { }, "missing id")));
        Reject<ArgumentException>(() => registry.Register(new PatchDescriptor("missing-owner", " ", () => { }, "missing owner")));
        Reject<ArgumentException>(() => registry.Register(new PatchDescriptor("missing-apply", "mod.a", null!, "missing apply")));
        Equal(0, DspCore.Errors.Reports.Count, "invalid declarations are rejected before apply");
    }

    private static void PatchConditionExceptionRetries()
    {
        var registry = new PatchRegistry();
        DspCore.Errors.Clear();
        int attempts = 0;
        int applied = 0;
        var flaky = new PatchDescriptor("flaky-condition", "mod.a", () => applied++, "flaky condition", IsEnabled: () =>
        {
            if (attempts++ == 0) throw new InvalidOperationException("condition failed");
            return true;
        });
        registry.Register(flaky);
        Equal(0, applied, "throwing condition does not apply");
        Equal(1, DspCore.Errors.Reports.Count, "condition exception is reported");
        registry.Register(flaky);
        Equal(2, attempts, "condition retried after failure");
        Equal(1, applied, "retry applies after condition recovers");

        DspCore.Errors.Clear();
        int reasonAttempts = 0;
        int reasonApplied = 0;
        var reasonFlaky = new PatchDescriptor("flaky-reason", "mod.a", () => reasonApplied++, "flaky reason", IsEnabled: () => false, GetDisabledReason: () =>
        {
            if (reasonAttempts++ == 0) throw new InvalidOperationException("reason failed");
            return "still disabled";
        });
        registry.Register(reasonFlaky);
        Equal(0, reasonApplied, "throwing disabled reason does not apply");
        Equal(1, DspCore.Errors.Reports.Count, "disabled-reason exception is reported");
        registry.Register(reasonFlaky);
        Equal(2, reasonAttempts, "disabled reason retried");
        Equal(1, DspCore.Errors.Reports.Count, "valid disabled reason does not report an error");
        registry.Register(new PatchDescriptor("flaky-reason", "mod.a", () => reasonApplied++, "enabled after disabled"));
        Equal(1, reasonApplied, "condition failure releases identity for later registration");
    }

    private static void PatchCrossModFailureBoundaries()
    {
        var registry = new PatchRegistry();
        DspCore.Errors.Clear();
        int modAApplied = 0;
        int modBApplied = 0;
        var modA = new PatchDescriptor("shared-id", "mod.a", () =>
        {
            modAApplied++;
            throw new InvalidOperationException("apply failed");
        }, "mod a patch");
        var modB = new PatchDescriptor("shared-id", "mod.b", () => modBApplied++, "mod b patch");
        registry.Register(modA);
        Equal(1, modAApplied, "failing apply runs once");
        Equal(1, DspCore.Errors.Reports.Count, "apply failure is reported");
        registry.Register(modB);
        Equal(1, modBApplied, "same patch id from another mod still applies");
        registry.Register(modA);
        Equal(1, modAApplied, "failed apply is not retried");
        Equal(1, DspCore.Errors.Reports.Count, "skipped retry does not report again");

        var conditionFailure = new PatchDescriptor("shared-condition", "mod.a", () => modAApplied++, "mod a condition failure", IsEnabled: () => throw new InvalidOperationException("condition failed"));
        var conditionSuccess = new PatchDescriptor("shared-condition", "mod.b", () => modBApplied++, "mod b condition success");
        registry.Register(conditionFailure);
        registry.Register(conditionSuccess);
        Equal(2, modBApplied, "another mod is unaffected by condition failure");
        Equal(2, DspCore.Errors.Reports.Count, "cross-mod condition failure is isolated");

        int concurrentApplied = 0;
        var concurrent = new PatchDescriptor("concurrent-id", "mod.c", () => Interlocked.Increment(ref concurrentApplied), "concurrent patch");
        Parallel.For(0, 32, _ => registry.Register(concurrent));
        Equal(1, concurrentApplied, "concurrent registrations apply once");
    }

    private static void PatchRegistrationGateBoundaries()
    {
        var gate = new PatchRegistrationGate();
        True(gate.TryBegin(), "first registration starts");
        False(gate.TryBegin(), "reentrant registration is ignored");
        gate.Abort();
        False(gate.IsRegistered, "aborted registration is not marked registered");
        True(gate.TryBegin(), "failed registration can retry");
        gate.Complete();
        True(gate.IsRegistered, "successful registration is marked registered");
        False(gate.TryBegin(), "completed registration is not repeated");
        gate.ResetForTests();
        True(gate.TryBegin(), "reset clears registration state");
        gate.Abort();

        var concurrentGate = new PatchRegistrationGate();
        int entered = 0;
        Parallel.For(0, 32, _ =>
        {
            if (!concurrentGate.TryBegin())
            {
                return;
            }

            Interlocked.Increment(ref entered);
            concurrentGate.Complete();
        });
        Equal(1, entered, "concurrent registration attempts start once");
    }
}
