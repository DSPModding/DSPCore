using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DSPCore;

internal static class MountedBundleRuntime
{
    private static readonly object BundleGate = new();
    private static readonly Dictionary<string, BundleRegistration> MountedBundles = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, BundleKeySet> KeysByPrefix = new(StringComparer.OrdinalIgnoreCase);
    private static GameObject? inactiveRoot;

    private readonly record struct BundleRegistration(string Owner, AssetBundle Bundle);

    private sealed class BundleKeySet
    {
        internal string Owner = string.Empty;
        internal AssetBundle? Bundle;
        internal readonly List<string> Keys = new();
    }

    internal static VirtualIconMount Mount(string owner, AssetBundle bundle, string source, string prefix,
        string? sourcePrefix, Material[]? overrides)
    {
        if (bundle == null) throw new ArgumentNullException(nameof(bundle));
        var assets = new Dictionary<string, Asset>(StringComparer.OrdinalIgnoreCase);
        var materials = (Material[]?)overrides?.Clone();
        var mount = VirtualIconRegistry.Add(prefix, owner, source, sourcePrefix ?? string.Empty,
            () => VirtualIconLoader.LoadBundle(bundle, sourcePrefix, prefix, assets, materials), assets, bundle);
        RegisterBundleKeys(mount.OwnerModGuid, bundle, source, prefix);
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
            KeysByPrefix.Clear();
        }
    }

    private static void RegisterBundleKeys(string owner, AssetBundle bundle, string source, string prefix)
    {
        var keys = BuildKeys(bundle, source, prefix);
        lock (BundleGate)
        {
            if (KeysByPrefix.TryGetValue(prefix, out var previous) && previous.Owner == owner)
            {
                foreach (var key in previous.Keys)
                {
                    if (MountedBundles.TryGetValue(key, out var existing) && existing.Owner == owner
                        && ReferenceEquals(existing.Bundle, previous.Bundle))
                    {
                        MountedBundles.Remove(key);
                    }
                }
            }

            var registered = new BundleKeySet { Owner = owner, Bundle = bundle };
            foreach (var key in keys)
            {
                if (MountedBundles.TryGetValue(key, out var existing) && existing.Owner != owner)
                {
                    continue;
                }

                MountedBundles[key] = new BundleRegistration(owner, bundle);
                registered.Keys.Add(key);
            }

            KeysByPrefix[prefix] = registered;
        }
    }

    private static List<string> BuildKeys(AssetBundle bundle, string source, string prefix)
    {
        var keys = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            var trimmed = key!.Trim();
            if (seen.Add(trimmed)) keys.Add(trimmed);
        }

        Add(prefix);
        Add(prefix.TrimEnd('/'));
        Add(bundle.name);
        if (!string.IsNullOrWhiteSpace(source))
        {
            Add(source);
            Add(source.Replace('\\', '/'));
            Add(TryGetFileName(source));
            Add(TryGetFileNameWithoutExtension(source));
        }

        return keys;
    }

    internal static string? TryGetFileName(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        try
        {
            return Path.GetFileName(path);
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
        catch (PathTooLongException)
        {
            return null;
        }
    }

    internal static string? TryGetFileNameWithoutExtension(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        try
        {
            return Path.GetFileNameWithoutExtension(path);
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
        catch (PathTooLongException)
        {
            return null;
        }
    }

    private static bool TryLookupLocked(string key, out AssetBundle? bundle)
    {
        if (MountedBundles.TryGetValue(key, out var entry) && entry.Bundle != null)
        {
            bundle = entry.Bundle;
            return true;
        }

        var normalized = key.Replace('\\', '/');
        if (MountedBundles.TryGetValue(normalized, out entry) && entry.Bundle != null)
        {
            bundle = entry.Bundle;
            return true;
        }

        var trimmed = normalized.TrimEnd('/');
        if (trimmed.Length > 0 && MountedBundles.TryGetValue(trimmed, out entry) && entry.Bundle != null)
        {
            bundle = entry.Bundle;
            return true;
        }

        var fileName = TryGetFileName(key);
        if (!string.IsNullOrEmpty(fileName) && MountedBundles.TryGetValue(fileName!, out entry) && entry.Bundle != null)
        {
            bundle = entry.Bundle;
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
