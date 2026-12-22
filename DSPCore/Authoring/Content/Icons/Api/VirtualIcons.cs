using System;
using System.Collections.Generic;
using UnityEngine;

namespace DSPCore;

/// <summary>查询供原版资源加载使用的虚拟图标。 Looks up virtual icons served through the vanilla resource loader.</summary>
internal static class VirtualIcons
{
    private static readonly object PendingGate = new();
    private static readonly List<(WeakReference<Proto> Proto, string Path)> PendingIconPaths = new();

    /// <summary>按完整虚拟路径获取缓存的精灵。 Gets a cached sprite by its full virtual path.</summary>
    public static bool TryGet(string path, out Sprite sprite)
    {
        if (string.IsNullOrEmpty(path))
        {
            sprite = null!;
            return false;
        }

        return VirtualIconRegistry.TryResolve(path, out sprite);
    }

    /// <summary>获取当前虚拟图标挂载的快照。 Gets a snapshot of the current virtual icon mounts.</summary>
    internal static IReadOnlyList<VirtualIconMount> GetMounts() => VirtualIconRegistry.GetMounts();

    internal static void ValidatePathPrefix(string pathPrefix)
    {
        if (string.IsNullOrWhiteSpace(pathPrefix) || !pathPrefix.EndsWith("/", StringComparison.Ordinal)
            || pathPrefix.StartsWith("/", StringComparison.Ordinal) || pathPrefix.IndexOf('\\') >= 0)
        {
            throw new ArgumentException("Virtual icon prefixes must be relative, use '/', and end with '/'.", nameof(pathPrefix));
        }
    }

    internal static void AssignIconPath(Proto proto, string? virtualPath)
    {
        if (proto == null || virtualPath == null || virtualPath.Length == 0) return;
        if (VirtualIconRegistry.TryResolve(virtualPath, out _))
        {
            SetIconPath(proto, virtualPath);
            return;
        }

        lock (PendingGate)
        {
            PendingIconPaths.Add((new WeakReference<Proto>(proto), virtualPath));
        }
        if (VirtualIconRegistry.TryResolve(virtualPath, out _)) ApplyPendingIconPaths();
    }

    internal static void ApplyPendingIconPaths()
    {
        lock (PendingGate)
        {
            if (PendingIconPaths.Count == 0) return;
            var retained = 0;
            for (var i = 0; i < PendingIconPaths.Count; i++)
            {
                var entry = PendingIconPaths[i];
                if (!entry.Proto.TryGetTarget(out var proto) || proto == null) continue;
                if (VirtualIconRegistry.TryResolve(entry.Path, out _)) SetIconPath(proto, entry.Path);
                else PendingIconPaths[retained++] = entry;
            }
            if (retained < PendingIconPaths.Count) PendingIconPaths.RemoveRange(retained, PendingIconPaths.Count - retained);
        }
    }

    internal static void ClearPendingIconPaths()
    {
        lock (PendingGate) PendingIconPaths.Clear();
    }

    private static void SetIconPath(Proto proto, string path)
    {
        switch (proto)
        {
            case ItemProto item: item.IconPath = path; break;
            case RecipeProto recipe: recipe.IconPath = path; break;
            case TechProto tech: tech.IconPath = path; break;
            case SignalProto signal: signal.IconPath = path; break;
        }
    }
}
