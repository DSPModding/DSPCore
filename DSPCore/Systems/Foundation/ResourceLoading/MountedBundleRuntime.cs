using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DSPCore;

internal static class MountedBundleRuntime
{
    private static readonly object BundleGate = new();
    private static readonly Dictionary<string, AssetBundle> FileBundles = new(StringComparer.OrdinalIgnoreCase);
    // Keep all contenders in mount order so removing the first alias reveals its successor.
    private static readonly List<Registration> Mounts = new();
    private static GameObject? inactiveRoot;
    private static int templateCount;

    private sealed record Registration(VirtualIconMount Mount, Dictionary<string, Asset> Assets)
    {
        internal readonly string Prefix = Mount.PathPrefix.TrimEnd('/');
        internal readonly string Source = ResourcePaths.Normalize(Mount.SourcePath);
    }

    internal static AssetBundle? LoadBundleFromFile(string path)
    {
        lock (BundleGate) return LoadFile(Path.GetFullPath(path), out _);
    }

    private static AssetBundle? LoadFile(string path, out bool created)
    {
        created = false;
        if (FileBundles.TryGetValue(path, out var bundle) && bundle != null) return bundle;
        if (!File.Exists(path)) return null;
        bundle = AssetBundle.LoadFromFile(path);
        if (bundle != null)
        {
            FileBundles[path] = bundle;
            created = true;
        }
        return bundle;
    }

    internal static VirtualIconMount MountFile(string owner, string path, string prefix, string? sourcePrefix, Material[]? overrides, Action<string>? indexName = null)
    {
        lock (BundleGate)
        {
            path = Path.GetFullPath(path);
            var bundle = LoadFile(path, out var created) ?? throw new InvalidDataException($"Cannot load AssetBundle '{path}'.");
            try
            {
                return Mount(owner, bundle, path, prefix, sourcePrefix, overrides, indexName);
            }
            catch
            {
                if (created) ReleaseIfUnused(bundle);
                throw;
            }
        }
    }

    internal static VirtualIconMount Mount(string owner, AssetBundle bundle, string source, string prefix,
        string? sourcePrefix, Material[]? overrides, Action<string>? indexName = null)
    {
        if (bundle == null) throw new ArgumentNullException(nameof(bundle));
        var assets = new Dictionary<string, Asset>(StringComparer.OrdinalIgnoreCase);
        var materials = (Material[]?)overrides?.Clone();
        var mount = VirtualIconRegistry.Add(prefix, owner, source, sourcePrefix ?? string.Empty,
            () => VirtualIconLoader.LoadBundle(bundle, sourcePrefix, prefix, assets, materials, indexName), assets, bundle);
        Replace(mount, assets);
        return mount;
    }

    internal static void Replace(VirtualIconMount mount, Dictionary<string, Asset>? assets = null)
    {
        lock (BundleGate)
        {
            var index = Mounts.FindIndex(item => Same(item.Mount.PathPrefix, mount.PathPrefix));
            var previous = index < 0 ? null : Mounts[index];
            if (previous != null) Mounts.RemoveAt(index);
            if (assets != null)
            {
                var next = new Registration(mount, assets);
                if (previous != null && ReferenceEquals(previous.Mount.Bundle, mount.Bundle)) Mounts.Insert(index, next);
                else Mounts.Add(next);
            }
            if (previous == null) return;
            foreach (var asset in previous.Assets.Values) asset.Release();
            ReleaseIfUnused(previous.Mount.Bundle!);
        }
    }

    private static void ReleaseIfUnused(AssetBundle bundle)
    {
        foreach (var registration in Mounts)
            if (ReferenceEquals(registration.Mount.Bundle, bundle)) return;

        // Only bundles loaded by DSPCore belong to this cache. Preserve assets already handed to the game.
        foreach (var entry in FileBundles)
        {
            if (!ReferenceEquals(entry.Value, bundle)) continue;
            FileBundles.Remove(entry.Key);
            if (bundle != null) bundle.Unload(false);
            return;
        }
    }

    internal static bool TryGetAssetBundle(string nameOrPath, out AssetBundle? bundle, string? owner = null)
    {
        bundle = null;
        if (string.IsNullOrWhiteSpace(nameOrPath)) return false;
        owner = owner?.Trim();
        var key = ResourcePaths.Normalize(nameOrPath);
        var isName = key.IndexOf('/') < 0 && !ResourcePaths.IsRooted(key);
        lock (BundleGate)
        {
            foreach (var registration in Mounts)
            {
                var mount = registration.Mount;
                if (mount.Bundle == null || (owner != null && mount.OwnerModGuid != owner)) continue;
                if (Same(registration.Prefix, key) || (!isName && Same(registration.Source, key)))
                {
                    bundle = mount.Bundle;
                    return true;
                }
                if (bundle == null && isName && MatchesName(key, registration.Source, mount.Bundle)) bundle = mount.Bundle;
            }
            if (bundle != null) return true;
            if (owner != null) return false;

            // A path miss must never degrade to the basename of another mod's file.
            try
            {
                if (FileBundles.TryGetValue(Path.GetFullPath(key), out var cached) && cached != null)
                {
                    bundle = cached;
                    return true;
                }
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                return false;
            }
            if (!isName) return false;
            foreach (var entry in FileBundles)
            {
                if (entry.Value == null || !MatchesName(key, entry.Key, entry.Value)) continue;
                bundle = entry.Value;
                return true;
            }
            return false;
        }
    }

    private static bool Same(string? left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static bool MatchesName(string key, string source, AssetBundle bundle)
    {
        if (Same(bundle.name, key)) return true;
        try
        {
            return Same(Path.GetFileName(source), key) || Same(Path.GetFileNameWithoutExtension(source), key);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    internal static void ResetForTests() => ReleaseAll();

    internal static void ReleaseAll()
    {
        lock (BundleGate)
        {
            foreach (var registration in Mounts)
                foreach (var asset in registration.Assets.Values) asset.Release();
            Mounts.Clear();
            foreach (var bundle in FileBundles.Values)
                if (bundle != null) bundle.Unload(false);
            FileBundles.Clear();
        }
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
                    GameObject? copy = null;
                    try
                    {
                        copy = Object.Instantiate(prefab, inactiveRoot.transform, false);
                        foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterials = materials;
                    }
                    catch
                    {
                        if (copy != null) Object.Destroy(copy);
                        DestroyEmptyRoot();
                        throw;
                    }
                    templateCount++;
                    result = copy;
                }
                break;
            }
            return cache[type] = result;
        }

        internal void Release()
        {
            if (materials is { Length: > 0 })
            {
                foreach (var value in cache.Values)
                {
                    if (value is not GameObject copy) continue;
                    if (copy != null) Object.Destroy(copy);
                    templateCount--;
                }
                DestroyEmptyRoot();
            }
            cache.Clear();
        }

        private static void DestroyEmptyRoot()
        {
            if (templateCount != 0 || inactiveRoot == null) return;
            Object.Destroy(inactiveRoot);
            inactiveRoot = null;
        }
    }
}
