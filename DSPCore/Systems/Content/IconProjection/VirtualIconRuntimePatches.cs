using System;
using HarmonyLib;
using UnityEngine;

namespace DSPCore;
/// <summary>
/// 接管已挂载的虚拟图标和资产包路径；未命中时立即放行且不产生分配。
/// Serves mounted virtual icon and asset bundle paths and passes misses through without allocating.
/// </summary>
[HarmonyPatch(typeof(Resources), nameof(Resources.Load), new[] { typeof(string), typeof(Type) })]
[HarmonyBefore(LegacyPluginGuids.CommonApi)]
internal static class VirtualIconRuntimePatches
{
    private static bool Prefix(string path, Type systemTypeInstance, ref UnityEngine.Object __result)
    {
        if (!TryResolveVirtualAsset(path, systemTypeInstance, out var resolved))
        {
            return true;
        }

        __result = resolved;
        return false;
    }

    /// <summary>
    /// 可测试入口：按原版 <see cref="Resources.Load(string, Type)"/> 语义返回虚拟图标。
    /// Testable seam mirroring vanilla <see cref="Resources.Load(string, Type)"/> semantics for virtual icons.
    /// </summary>
    internal static bool TryResolveVirtualIcon(string? path, Type? systemTypeInstance, out UnityEngine.Object result)
    {
        result = null!;
        if (path == null || systemTypeInstance != typeof(Sprite) && systemTypeInstance != typeof(Texture2D)
            || !VirtualIconRegistry.TryResolve(path, out var sprite))
        {
            return false;
        }

        result = systemTypeInstance == typeof(Texture2D) ? sprite.texture : sprite;
        return true;
    }

    /// <summary>
    /// 可测试入口：解析虚拟图标路径和已挂载资产包资源，未命中时不分配。
    /// Testable seam resolving virtual icon paths and mounted bundle assets without allocation on misses.
    /// </summary>
    internal static bool TryResolveVirtualAsset(string? path, Type? systemTypeInstance, out UnityEngine.Object result)
    {
        if (path == null || systemTypeInstance == null)
        {
            result = null!;
            return false;
        }

        return TryResolveVirtualIcon(path, systemTypeInstance, out result)
            || VirtualIconRegistry.TryResolveAsset(path, systemTypeInstance, out result);
    }
}
