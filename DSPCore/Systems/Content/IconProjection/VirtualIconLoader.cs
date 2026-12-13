using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace DSPCore;

internal static class VirtualIconLoader
{
    internal static Dictionary<string, Sprite> LoadAssembly(Assembly assembly, string resourcePrefix, string virtualPrefix)
    {
        var icons = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        try
        {
            foreach (var name in assembly.GetManifestResourceNames())
            {
                if (!name.StartsWith(resourcePrefix, StringComparison.Ordinal) || !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                var path = virtualPrefix + name.Substring(resourcePrefix.Length, name.Length - resourcePrefix.Length - 4);
                EnsureUniquePath(icons, path, virtualPrefix);
                var sprite = IconRuntime.LoadEmbeddedSprite(assembly, name);
                icons.Add(path, sprite ?? throw new InvalidDataException($"Cannot decode embedded PNG '{name}'."));
            }

            return icons;
        }
        catch
        {
            DestroyPngIcons(icons.Values);
            throw;
        }
    }

    internal static Dictionary<string, Sprite> LoadDirectory(string directory, string virtualPrefix)
    {
        var icons = new Dictionary<string, Sprite>(StringComparer.Ordinal);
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

            return icons;
        }
        catch
        {
            DestroyPngIcons(icons.Values);
            throw;
        }
    }

    internal static Dictionary<string, Sprite> LoadBundle(string bundlePath, string? assetNamePrefix, string virtualPrefix)
    {
        var bundle = IconRuntime.LoadBundleFromFile(bundlePath) ?? throw new InvalidDataException($"Cannot load AssetBundle '{bundlePath}'.");
        var icons = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        var created = new List<Sprite>();
        var prefix = string.IsNullOrEmpty(assetNamePrefix) ? string.Empty : assetNamePrefix!.TrimEnd('/') + "/";
        try
        {
            foreach (var name in bundle.GetAllAssetNames())
            {
                if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || name.Length == prefix.Length) continue;
                var sprite = bundle.LoadAsset<Sprite>(name);
                if (sprite == null)
                {
                    var texture = bundle.LoadAsset<Texture2D>(name);
                    if (texture == null) continue;
                    sprite = IconRuntime.CreateSprite(texture);
                    created.Add(sprite);
                }

                var path = virtualPrefix + (Path.ChangeExtension(name.Substring(prefix.Length), null) ?? string.Empty);
                EnsureUniquePath(icons, path, virtualPrefix);
                icons.Add(path, sprite);
            }

            return icons;
        }
        catch
        {
            foreach (var sprite in created) UnityEngine.Object.Destroy(sprite);
            throw;
        }
    }

    private static void EnsureUniquePath(Dictionary<string, Sprite> icons, string path, string prefix)
    {
        if (path.Length == prefix.Length || path.IndexOf('\\') >= 0 || icons.ContainsKey(path))
        {
            throw new InvalidDataException($"Invalid or duplicate virtual icon path '{path}'.");
        }
    }

    private static void DestroyPngIcons(IEnumerable<Sprite> icons)
    {
        foreach (var icon in icons)
        {
            UnityEngine.Object.Destroy(icon.texture);
            UnityEngine.Object.Destroy(icon);
        }
    }
}
