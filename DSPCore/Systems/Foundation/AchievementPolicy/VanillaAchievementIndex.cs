using System;
using System.Collections.Generic;

namespace DSPCore;

internal sealed class VanillaAchievementIndex
{
    private readonly HashSet<int> ids = new();
    private readonly HashSet<string> platform = new(StringComparer.Ordinal);
    private readonly HashSet<string> xgp = new(StringComparer.Ordinal);

    internal int Count => ids.Count;

    internal void Add(int id, string? platformId, string? steamStatId, string? xgpId)
    {
        ids.Add(id);
        if (!string.IsNullOrWhiteSpace(platformId)) platform.Add(platformId!);
        if (!string.IsNullOrWhiteSpace(steamStatId)) platform.Add(steamStatId!);
        if (!string.IsNullOrWhiteSpace(xgpId)) xgp.Add(xgpId!);
    }

    internal bool Contains(int id) => ids.Contains(id);
    internal bool ContainsPlatform(string id) => platform.Contains(id);
    internal bool ContainsXgp(string id) => xgp.Contains(id);
}
