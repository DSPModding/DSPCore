using System;
using System.Collections.Generic;

namespace DSPCore;

internal static class ProtoBuilderResolutionRuntime
{
    private static readonly List<Action> PendingFinalizers = new();

    public static void Defer(Action resolver)
    {
        if (resolver != null)
        {
            PendingFinalizers.Add(resolver);
        }
    }

    public static void ResolvePendingReferences()
    {
        if (PendingFinalizers.Count == 0)
        {
            return;
        }

        var snapshot = PendingFinalizers.ToArray();
        PendingFinalizers.Clear();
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
    }
}
