using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DSPCore;

internal static class MountedBundleRuntime
{
    private static GameObject? inactiveRoot;

    internal static VirtualIconMount Mount(string owner, AssetBundle bundle, string source, string prefix,
        string? sourcePrefix, Material[]? overrides)
    {
        if (bundle == null) throw new ArgumentNullException(nameof(bundle));
        var assets = new Dictionary<string, Asset>(StringComparer.OrdinalIgnoreCase);
        var materials = (Material[]?)overrides?.Clone();
        return VirtualIconRegistry.Add(prefix, owner, source, sourcePrefix ?? string.Empty,
            () => VirtualIconLoader.LoadBundle(bundle, sourcePrefix, prefix, assets, materials), assets);
    }

    internal sealed class Asset(AssetBundle bundle, Material[]? materials)
    {
        internal readonly List<string> Names = new();
        private readonly Dictionary<Type, Object?> cache = new();

        internal Object? Resolve(Type type)
        {
            if (cache.TryGetValue(type, out var result)) return result;
            foreach (var name in Names)
            {
                result = bundle.LoadAsset(name, type);
                if (result == null) continue;
                if (result is GameObject prefab && materials is { Length: > 0 })
                {
                    // Keep the source prefab untouched and prevent Awake on the template copy.
                    if (inactiveRoot == null)
                    {
                        inactiveRoot = new GameObject("DSPCore prefab templates");
                        inactiveRoot.SetActive(false);
                        Object.DontDestroyOnLoad(inactiveRoot);
                    }
                    var copy = Object.Instantiate(prefab, inactiveRoot.transform, false);
                    foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterials = materials;
                    result = copy;
                }
                break;
            }
            return cache[type] = result;
        }
    }
}
