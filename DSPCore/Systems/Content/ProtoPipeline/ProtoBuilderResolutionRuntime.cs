using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

internal static class ProtoBuilderResolutionRuntime
{
    private const int AutoModelIndexStart = 600;
    private static readonly List<Action> PendingFinalizers = new();
    private static readonly HashSet<int> AllocatedModelIndices = new();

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

    public static int AllocateFreeModelIndex(int preferredModelIndex = 0)
    {
        var used = new HashSet<int>(AllocatedModelIndices);
        if (LDB.models?.dataArray != null)
        {
            foreach (var model in LDB.models.dataArray)
            {
                if (model != null && model.ID > 0)
                {
                    used.Add(model.ID);
                }
            }
        }

        foreach (var descriptor in DspCore.Models.GetAll())
        {
            if (descriptor.ModelIndex > 0)
            {
                used.Add(descriptor.ModelIndex);
            }
        }

        if (preferredModelIndex > 0 && !used.Contains(preferredModelIndex))
        {
            AllocatedModelIndices.Add(preferredModelIndex);
            return preferredModelIndex;
        }

        var candidate = Math.Max(AutoModelIndexStart, used.Count == 0 ? AutoModelIndexStart : used.Max() + 1);
        while (used.Contains(candidate))
        {
            candidate++;
        }

        AllocatedModelIndices.Add(candidate);
        return candidate;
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
        AllocatedModelIndices.Clear();
    }
}
