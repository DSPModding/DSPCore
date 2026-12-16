using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;

namespace DSPCore;

internal static class VirtualIconRegistry
{
    private static readonly object Gate = new();
    private static readonly Dictionary<string, Mount> Mounts = new(StringComparer.Ordinal);
    private static Node root = new();

    internal static VirtualIconMount Add(string prefix, string owner, string source, string sourcePrefix,
        Func<Dictionary<string, Sprite>> load, Dictionary<string, MountedBundleRuntime.Asset>? assets = null, AssetBundle? bundle = null)
    {
        VirtualIcons.ValidatePathPrefix(prefix);
        if (string.IsNullOrWhiteSpace(owner)) throw new ArgumentException("An icon mount requires an owner GUID.", nameof(owner));
        lock (Gate)
        {
            if (Mounts.TryGetValue(prefix, out var existing) && existing.Descriptor.OwnerModGuid != owner)
            {
                throw new InvalidOperationException($"Virtual icon prefix '{prefix}' is already mounted by {existing.Descriptor.OwnerModGuid}.");
            }

            var sprites = load();
            if (sprites.Count == 0 && (assets == null || assets.Count == 0)) throw new InvalidDataException($"No icons matched the mount '{prefix}' in '{source}'.");
            var paths = new string[sprites.Count];
            sprites.Keys.CopyTo(paths, 0);
            Array.Sort(paths, StringComparer.Ordinal);
            var descriptor = new VirtualIconMount(prefix, owner, source, sourcePrefix, Array.AsReadOnly(paths), bundle);
            Mounts[prefix] = new Mount(descriptor, sprites, assets);
            var next = new Node();
            foreach (var entry in Mounts)
            {
                var node = next;
                foreach (var part in entry.Key)
                {
                    node.Children ??= new Dictionary<char, Node>();
                    if (!node.Children.TryGetValue(part, out var child))
                    {
                        child = new Node();
                        node.Children.Add(part, child);
                    }

                    node = child;
                }

                node.Sprites = entry.Value.Sprites;
                node.Assets = entry.Value.Assets;
            }

            Volatile.Write(ref root, next);
            return descriptor;
        }
    }

    internal static bool TryResolve(string path, out Sprite sprite)
    {
        sprite = null!;
        var node = Volatile.Read(ref root);
        for (var i = 0; i < path.Length; i++)
        {
            if (node.Children == null || !node.Children.TryGetValue(path[i], out var child)) break;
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
            if (node.Children == null || !node.Children.TryGetValue(path[i], out var child)) break;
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

    internal static void ResetForTests()
    {
        lock (Gate)
        {
            Mounts.Clear();
            Volatile.Write(ref root, new Node());
        }
        MountedBundleRuntime.ResetForTests();
    }

    private sealed class Node
    {
        internal Dictionary<char, Node>? Children;
        internal Dictionary<string, Sprite>? Sprites;
        internal Dictionary<string, MountedBundleRuntime.Asset>? Assets;
    }

    private sealed record Mount(VirtualIconMount Descriptor, Dictionary<string, Sprite> Sprites, Dictionary<string, MountedBundleRuntime.Asset>? Assets);
}
