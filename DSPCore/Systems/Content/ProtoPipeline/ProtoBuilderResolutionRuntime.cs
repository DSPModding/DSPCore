using System;
using System.Collections.Generic;

namespace DSPCore;

internal static class ProtoBuilderResolutionRuntime
{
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

    internal static void DeferUnlock(Action attach) => PendingUnlocks.Add(attach);

    public static void Defer(Action resolver)
    {
        if (resolver != null)
        {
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
        PendingFinalizers.Clear();
        PendingUnlocks.Clear();
    }
}
