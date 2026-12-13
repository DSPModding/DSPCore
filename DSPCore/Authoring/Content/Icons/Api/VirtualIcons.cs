using System;
using System.Collections.Generic;
using UnityEngine;

namespace DSPCore;

/// <summary>查询供原版资源加载使用的虚拟图标。 Looks up virtual icons served through the vanilla resource loader.</summary>
public static class VirtualIcons
{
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
    public static IReadOnlyList<VirtualIconMount> GetMounts() => VirtualIconRegistry.GetMounts();

    internal static void ValidatePathPrefix(string pathPrefix)
    {
        if (string.IsNullOrWhiteSpace(pathPrefix) || !pathPrefix.EndsWith("/", StringComparison.Ordinal)
            || pathPrefix.StartsWith("/", StringComparison.Ordinal) || pathPrefix.IndexOf('\\') >= 0)
        {
            throw new ArgumentException("Virtual icon prefixes must be relative, use '/', and end with '/'.", nameof(pathPrefix));
        }
    }
}
