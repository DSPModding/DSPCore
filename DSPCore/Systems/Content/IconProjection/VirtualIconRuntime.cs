using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;

namespace DSPCore;

internal sealed class VirtualIconLoadResult
{
    internal VirtualIconLoadResult(Dictionary<string, Sprite> sprites, List<Sprite>? ownedSprites = null, List<Texture2D>? ownedTextures = null)
    {
        Sprites = sprites;
        OwnedSprites = ownedSprites ?? new List<Sprite>();
        OwnedTextures = ownedTextures ?? new List<Texture2D>();
    }

    internal Dictionary<string, Sprite> Sprites { get; }
    internal List<Sprite> OwnedSprites { get; }
    internal List<Texture2D> OwnedTextures { get; }
}

internal static class VirtualIconRegistry
{
    private static readonly object Gate = new();
    private static readonly Dictionary<string, Mount> Mounts = new(StringComparer.OrdinalIgnoreCase);
    private static Node root = new();

    internal static bool HasMounts => Volatile.Read(ref root).Children != null;

    internal static VirtualIconMount Add(string prefix, string owner, string source, string sourcePrefix,
        Func<VirtualIconLoadResult> load, Dictionary<string, MountedBundleRuntime.Asset>? assets = null, AssetBundle? bundle = null)
    {
        VirtualIcons.ValidatePathPrefix(prefix);
        var normalizedOwner = owner?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedOwner))
        {
            throw new ArgumentException("An icon mount requires an owner GUID.", nameof(owner));
        }

        lock (Gate)
        {
            if (Mounts.TryGetValue(prefix, out var existing) && existing.Descriptor.OwnerModGuid != normalizedOwner)
            {
                throw new InvalidOperationException($"Virtual icon prefix '{prefix}' is already mounted by {existing.Descriptor.OwnerModGuid}.");
            }
        }

        var loaded = load();
        if (loaded == null || (loaded.Sprites.Count == 0 && (assets == null || assets.Count == 0)))
        {
            if (loaded != null) Release(loaded);
            throw new InvalidDataException($"No icons matched the mount '{prefix}' in '{source}'.");
        }

        var paths = new string[loaded.Sprites.Count];
        loaded.Sprites.Keys.CopyTo(paths, 0);
        Array.Sort(paths, StringComparer.Ordinal);
        var descriptor = new VirtualIconMount(prefix, normalizedOwner, source, sourcePrefix, Array.AsReadOnly(paths), bundle);
        Mount? replaced = null;
        string? conflictOwner = null;
        lock (Gate)
        {
            if (Mounts.TryGetValue(prefix, out var existing))
            {
                if (!string.Equals(existing.Descriptor.OwnerModGuid, normalizedOwner, StringComparison.Ordinal))
                {
                    conflictOwner = existing.Descriptor.OwnerModGuid;
                }
                else
                {
                    replaced = existing;
                }
            }

            if (conflictOwner == null)
            {
                Mounts[prefix] = new Mount(descriptor, loaded, assets);
                RebuildRootLocked();
            }
        }

        if (conflictOwner != null)
        {
            Release(loaded);
            throw new InvalidOperationException($"Virtual icon prefix '{prefix}' is already mounted by {conflictOwner}.");
        }

        if (replaced != null) Release(replaced.Resources);
        VirtualIcons.ApplyPendingIconPaths();
        return descriptor;
    }

    internal static bool TryResolve(string path, out Sprite sprite)
    {
        sprite = null!;
        var node = Volatile.Read(ref root);
        for (var i = 0; i < path.Length; i++)
        {
            if (node.Children == null || !node.Children.TryGetValue(char.ToLowerInvariant(path[i]), out var child)) break;
            node = child;
            if (node.Sprites != null && node.Sprites.TryGetValue(path, out var match)) sprite = match;
        }

        return sprite != null;
    }

    internal static bool TryResolveAsset(string path, Type type, out UnityEngine.Object result)
    {
        var node = Volatile.Read(ref root);
        MountedBundleRuntime.Asset? asset = null;
        for (var i = 0; i < path.Length; i++)
        {
            if (node.Children == null || !node.Children.TryGetValue(char.ToLowerInvariant(path[i]), out var child)) break;
            node = child;
            if (node.Assets != null && node.Assets.TryGetValue(path, out var match)) asset = match;
        }
        result = asset?.Resolve(type)!;
        return result != null;
    }

    internal static IReadOnlyList<VirtualIconMount> GetMounts()
    {
        lock (Gate)
        {
            var mounts = new List<VirtualIconMount>(Mounts.Count);
            foreach (var mount in Mounts.Values) mounts.Add(mount.Descriptor);
            return mounts.AsReadOnly();
        }
    }

    internal static void ResetForTests() => ReleaseAll();

    internal static void ReleaseAll()
    {
        List<VirtualIconLoadResult> resources;
        lock (Gate)
        {
            resources = new List<VirtualIconLoadResult>(Mounts.Count);
            foreach (var mount in Mounts.Values) resources.Add(mount.Resources);
            Mounts.Clear();
            Volatile.Write(ref root, new Node());
        }

        foreach (var resource in resources) Release(resource);
        VirtualIcons.ClearPendingIconPaths();
        MountedBundleRuntime.ReleaseAll();
    }

    private static void RebuildRootLocked()
    {
        var next = new Node();
        foreach (var entry in Mounts)
        {
            var node = next;
            foreach (var part in entry.Key)
            {
                var key = char.ToLowerInvariant(part);
                node.Children ??= new Dictionary<char, Node>();
                if (!node.Children.TryGetValue(key, out var child))
                {
                    child = new Node();
                    node.Children.Add(key, child);
                }

                node = child;
            }

            node.Sprites = entry.Value.Resources.Sprites;
            node.Assets = entry.Value.Assets;
        }

        Volatile.Write(ref root, next);
    }

    private static void Release(VirtualIconLoadResult resources)
    {
        foreach (var sprite in resources.OwnedSprites)
        {
            if (sprite != null) UnityEngine.Object.Destroy(sprite);
        }

        foreach (var texture in resources.OwnedTextures)
        {
            if (texture != null) UnityEngine.Object.Destroy(texture);
        }
    }

    private sealed class Node
    {
        internal Dictionary<char, Node>? Children;
        internal Dictionary<string, Sprite>? Sprites;
        internal Dictionary<string, MountedBundleRuntime.Asset>? Assets;
    }

    private sealed record Mount(VirtualIconMount Descriptor, VirtualIconLoadResult Resources, Dictionary<string, MountedBundleRuntime.Asset>? Assets);
}
