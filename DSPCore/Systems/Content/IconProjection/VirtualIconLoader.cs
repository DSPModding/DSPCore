using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace DSPCore;

internal static class VirtualIconLoader
{
    internal static VirtualIconLoadResult LoadAssembly(Assembly assembly, string resourcePrefix, string virtualPrefix)
    {
        var icons = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var name in assembly.GetManifestResourceNames())
            {
                if (name.Length < resourcePrefix.Length + 4 || !name.StartsWith(resourcePrefix, StringComparison.Ordinal)
                    || !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                var path = virtualPrefix + name.Substring(resourcePrefix.Length, name.Length - resourcePrefix.Length - 4);
                EnsureUniquePath(icons, path, virtualPrefix);
                var sprite = IconRuntime.LoadEmbeddedSprite(assembly, name);
                icons.Add(path, sprite ?? throw new InvalidDataException($"Cannot decode embedded PNG '{name}'."));
            }

            return new VirtualIconLoadResult(icons, new List<Sprite>(icons.Values), CollectTextures(icons.Values));
        }
        catch
        {
            DestroyPngIcons(icons.Values);
            throw;
        }
    }

    internal static VirtualIconLoadResult LoadDirectory(string directory, string virtualPrefix)
    {
        var icons = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        var root = directory.TrimEnd('/', '\\');
        try
        {
            foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
            {
                if (!file.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                var path = virtualPrefix + file.Substring(root.Length + 1, file.Length - root.Length - 5).Replace('\\', '/');
                EnsureUniquePath(icons, path, virtualPrefix);
                var sprite = IconRuntime.LoadPngSprite(File.ReadAllBytes(file));
                icons.Add(path, sprite ?? throw new InvalidDataException($"Cannot decode PNG '{file}'."));
            }

            return new VirtualIconLoadResult(icons, new List<Sprite>(icons.Values), CollectTextures(icons.Values));
        }
        catch
        {
            DestroyPngIcons(icons.Values);
            throw;
        }
    }

    internal static VirtualIconLoadResult LoadBundle(AssetBundle bundle, string? assetNamePrefix, string virtualPrefix,
        Dictionary<string, MountedBundleRuntime.Asset> assets, Material[]? materials, Action<string>? indexName = null)
    {
        var icons = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        var created = new List<Sprite>();
        var prefix = string.IsNullOrEmpty(assetNamePrefix) ? string.Empty : assetNamePrefix!.TrimEnd('/') + "/";
        try
        {
            foreach (var name in bundle.GetAllAssetNames())
            {
                if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || name.Length == prefix.Length) continue;
                indexName?.Invoke(name);
                var path = virtualPrefix + (Path.ChangeExtension(name.Substring(prefix.Length), null) ?? string.Empty);
                CheckPrivatePath(path, virtualPrefix);
                if (!assets.TryGetValue(path, out var asset)) assets[path] = asset = new MountedBundleRuntime.Asset(bundle, materials);
                asset.Names.Add(name);
                var sprite = bundle.LoadAsset<Sprite>(name);
                if (sprite == null || sprite.texture == null)
                {
                    var texture = bundle.LoadAsset<Texture2D>(name);
                    if (texture == null) continue;
                    sprite = IconRuntime.CreateSprite(texture);
                    created.Add(sprite);
                }

                EnsureUniquePath(icons, path, virtualPrefix);
                icons.Add(path, sprite);
            }

            return new VirtualIconLoadResult(icons, created);
        }
        catch
        {
            foreach (var sprite in created) UnityEngine.Object.Destroy(sprite);
            throw;
        }
    }

    private static List<Texture2D> CollectTextures(IEnumerable<Sprite> icons)
    {
        var textures = new List<Texture2D>();
        foreach (var icon in icons)
        {
            if (icon?.texture != null) textures.Add(icon.texture);
        }

        return textures;
    }

    private static void CheckPrivatePath(string path, string prefix)
    {
        if (path.StartsWith(ResourceSource.Reserved, StringComparison.OrdinalIgnoreCase) &&
            !prefix.StartsWith(ResourceSource.Reserved, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Reserved resource path '{path}'.");
    }

    private static void EnsureUniquePath(Dictionary<string, Sprite> icons, string path, string prefix)
    {
        CheckPrivatePath(path, prefix);
        if (path.Length == prefix.Length || path.IndexOf('\\') >= 0 || icons.ContainsKey(path))
        {
            throw new InvalidDataException($"Invalid or duplicate virtual icon path '{path}'.");
        }
    }

    private static void DestroyPngIcons(IEnumerable<Sprite> icons)
    {
        foreach (var icon in icons)
        {
            if (icon == null) continue;
            if (icon.texture != null) UnityEngine.Object.Destroy(icon.texture);
            UnityEngine.Object.Destroy(icon);
        }
    }
}
