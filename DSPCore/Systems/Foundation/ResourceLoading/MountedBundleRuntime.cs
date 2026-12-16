using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DSPCore;

internal static class MountedBundleRuntime
{
    private static readonly object BundleGate = new();
    private static readonly Dictionary<string, AssetBundle> MountedBundles = new(StringComparer.OrdinalIgnoreCase);
    private static GameObject? inactiveRoot;

    internal static VirtualIconMount Mount(string owner, AssetBundle bundle, string source, string prefix,
        string? sourcePrefix, Material[]? overrides)
    {
        if (bundle == null) throw new ArgumentNullException(nameof(bundle));
        var assets = new Dictionary<string, Asset>(StringComparer.OrdinalIgnoreCase);
        var materials = (Material[]?)overrides?.Clone();
        var mount = VirtualIconRegistry.Add(prefix, owner, source, sourcePrefix ?? string.Empty,
            () => VirtualIconLoader.LoadBundle(bundle, sourcePrefix, prefix, assets, materials), assets, bundle);
        RegisterBundleKeys(bundle, source, prefix);
        return mount;
    }

    internal static bool TryGetAssetBundle(string nameOrPath, out AssetBundle? bundle)
    {
        bundle = null;
        if (string.IsNullOrWhiteSpace(nameOrPath))
        {
            return false;
        }

        var key = nameOrPath.Trim();
        lock (BundleGate)
        {
            if (TryLookupLocked(key, out bundle))
            {
                return true;
            }
        }

        return IconRuntime.TryGetCachedBundle(key, out bundle);
    }

    internal static void ResetForTests()
    {
        lock (BundleGate)
        {
            MountedBundles.Clear();
        }
    }

    private static void RegisterBundleKeys(AssetBundle bundle, string source, string prefix)
    {
        lock (BundleGate)
        {
            AddKeyLocked(prefix, bundle);
            AddKeyLocked(prefix.TrimEnd('/'), bundle);
            AddKeyLocked(bundle.name, bundle);
            if (!string.IsNullOrWhiteSpace(source))
            {
                AddKeyLocked(source, bundle);
                var normalized = source.Replace('\\', '/');
                AddKeyLocked(normalized, bundle);
                var fileName = Path.GetFileName(source);
                AddKeyLocked(fileName, bundle);
                var fileNameNoExt = Path.GetFileNameWithoutExtension(source);
                AddKeyLocked(fileNameNoExt, bundle);
            }
        }
    }

    private static void AddKeyLocked(string? key, AssetBundle bundle)
    {
        if (!string.IsNullOrWhiteSpace(key))
        {
            MountedBundles[key!.Trim()] = bundle;
        }
    }

    private static bool TryLookupLocked(string key, out AssetBundle? bundle)
    {
        if (MountedBundles.TryGetValue(key, out bundle) && bundle != null)
        {
            return true;
        }

        var normalized = key.Replace('\\', '/');
        if (MountedBundles.TryGetValue(normalized, out bundle) && bundle != null)
        {
            return true;
        }

        if (MountedBundles.TryGetValue(normalized.TrimEnd('/'), out bundle) && bundle != null)
        {
            return true;
        }

        var fileName = Path.GetFileName(key);
        if (!string.IsNullOrEmpty(fileName) && MountedBundles.TryGetValue(fileName, out bundle) && bundle != null)
        {
            return true;
        }

        bundle = null;
        return false;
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
