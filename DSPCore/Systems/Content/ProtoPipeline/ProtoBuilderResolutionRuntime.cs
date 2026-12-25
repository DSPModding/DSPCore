using System;
using System.Collections.Generic;

namespace DSPCore;

internal static class ProtoBuilderResolutionRuntime
{
    // Builders remain visible through the phase context while references are still provisional.
    private static readonly Dictionary<Proto, string?> Staged = new();
    internal static void Stage(Proto proto) => Staged.Add(proto, null);
    internal static bool IsStaged(Proto proto) => Staged.ContainsKey(proto);
    internal static string? Failure(Proto proto) => Staged[proto];
    internal static void Reject(Proto proto, string reason)
    {
        if (Staged.ContainsKey(proto)) Staged[proto] ??= reason;
        else DspCore.Logger?.LogWarning(reason);
    }
    internal static readonly List<(RecipeProto Recipe, TechProto Tech)> Unlocks = new();
    internal static readonly List<(RecipeProto Recipe, Action Apply)> TypeBindings = new();

    internal static void BindType(RecipeProto recipe, Action apply)
    {
        if (IsStaged(recipe)) TypeBindings.Add((recipe, apply));
        else apply();
    }

    internal static void Finish()
    {
        Staged.Clear();
        Unlocks.Clear();
        TypeBindings.Clear();
    }

    internal static void Defer(Proto proto, Action resolve) => Defer(() =>
    {
        try { resolve(); }
        catch (Exception ex)
        {
            Reject(proto, ex.Message);
            throw;
        }
    });

    private static readonly List<Action> PendingFinalizers = new();
    private static readonly List<Action> PendingUnlocks = new();

    internal static int[] Insert(int[]? values, int index, int value)
    {
        int length = values?.Length ?? 0;
        index = Math.Min(index, length);
        Array.Resize(ref values, length + 1);
        if (index < length) Array.Copy(values, index, values, index + 1, length - index);
        values[index] = value;
        return values;
    }

    internal static void DeferUnlock(Action attach)
    {
        ProtoRegistrationRuntime.CheckDeferredMutation();
        PendingUnlocks.Add(attach);
    }

    public static void Defer(Action resolver)
    {
        if (resolver != null)
        {
            ProtoRegistrationRuntime.CheckDeferredMutation();
            PendingFinalizers.Add(resolver);
        }
    }

    public static void ResolvePendingReferences()
    {
        // Resolve the tech's own UnlockRecipes array before appending recipes from other builders.
        Resolve(PendingFinalizers);
        Resolve(PendingUnlocks);
    }

    private static void Resolve(List<Action> pending)
    {
        if (pending.Count == 0)
        {
            return;
        }

        var snapshot = pending.ToArray();
        pending.Clear();
        for (var i = 0; i < snapshot.Length; i++)
        {
            try
            {
                snapshot[i]();
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException("DSPCore.ProtoBuilderResolutionRuntime", ex);
                DspCore.Logger?.LogError($"Failed to resolve deferred proto builder reference: {ex}");
            }
        }
    }

    public static bool TryResolveSymbolicId(ProtoKind kind, string ownerModGuid, string keyOrQualifiedKey, out int runtimeId)
    {
        if (ProtoStableId.TryParseQualified(keyOrQualifiedKey, out var targetMod, out var targetKey))
        {
            return DspCore.ProtoRegistration.TryResolveId(kind, targetMod, targetKey, out runtimeId);
        }

        return DspCore.ProtoRegistration.TryResolveId(kind, ownerModGuid, keyOrQualifiedKey, out runtimeId);
    }

    internal static void ResetForTests()
    {
        Finish();
        PendingFinalizers.Clear();
        PendingUnlocks.Clear();
    }
}
