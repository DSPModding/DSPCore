using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace DSPCore;

internal static class HarmonyConflictAudit
{
    internal static IReadOnlyList<HarmonyPatchCollision> Scan()
    {
        var results = new List<HarmonyPatchCollision>();
        try
        {
            foreach (var method in Harmony.GetAllPatchedMethods().ToArray())
            {
                try
                {
                    var patches = Harmony.GetPatchInfo(method);
                    if (patches == null || patches.Owners.Count < 2) continue;
                    var collision = Classify(method, patches);
                    if (collision != null) results.Add(collision);
                }
                catch (Exception ex)
                {
                    // A dynamic patch can disappear while Harmony resolves its metadata.
                    DspCore.Logger?.LogInfo($"Skipping Harmony audit for {method.Name}: {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogInfo($"Cannot enumerate Harmony targets: {ex.Message}");
        }
        results.Sort((a, b) => string.CompareOrdinal(a.TargetMethod, b.TargetMethod));
        return results;
    }

    internal static HarmonyPatchCollision? Classify(MethodBase method, HarmonyLib.Patches patches)
    {
        var prefixes = new HashSet<string>(patches.Prefixes.Where(p => p.PatchMethod?.ReturnType == typeof(bool)).Select(p => p.owner));
        var transpilers = new HashSet<string>(patches.Transpilers.Select(p => p.owner));
        if (prefixes.Count == 0 && transpilers.Count < 2) return null;

        var owners = (prefixes.Count > 0 ? patches.Owners.AsEnumerable() : transpilers)
            .Distinct().OrderBy(owner => owner, StringComparer.Ordinal).ToArray();
        if (owners.Length < 2) return null;
        var edges = new HashSet<(string, string)>();
        foreach (var patch in patches.Prefixes.Concat(patches.Postfixes).Concat(patches.Transpilers).Concat(patches.Finalizers))
        {
            foreach (var other in patch.before ?? Array.Empty<string>()) edges.Add((patch.owner, other));
            foreach (var other in patch.after ?? Array.Empty<string>()) edges.Add((other, patch.owner));
        }

        bool ordered = true;
        for (int i = 0; i < owners.Length; i++)
        for (int j = i + 1; j < owners.Length; j++)
        {
            string a = owners[i], b = owners[j];
            if (prefixes.Contains(a) || prefixes.Contains(b) || (transpilers.Contains(a) && transpilers.Contains(b)))
                ordered &= edges.Contains((a, b)) || edges.Contains((b, a));
        }
        var parameters = string.Join(", ", method.GetParameters().Select(p => p.ParameterType.FullName ?? p.ParameterType.Name));
        string target = $"{method.DeclaringType?.FullName}.{method.Name}({parameters})";
        return new HarmonyPatchCollision(target, owners, prefixes.Count > 0, patches.Transpilers.Count, ordered);
    }
}
