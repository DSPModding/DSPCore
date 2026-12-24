using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DSPCore;

internal static class IconRuntime
{
    private static readonly Dictionary<string, (IconDescriptor Descriptor, Sprite Sprite, string Path)> SpriteCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, AssetBundle> AssetBundleCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Assembly?> AssemblyCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<Type, FieldInfo?> IconSpriteFields = new();

    public static void ApplyIcons()
    {
        var itemIcons = new Dictionary<int, Sprite>();
        var recipeIcons = new HashSet<int>();
        foreach (var icon in DspCore.Icons.GetAll())
        {
            if (icon.TargetKind == ProtoKind.Unknown) continue;
            int targetProtoId;
            try { targetProtoId = icon.ResolveTargetProtoId(); }
            catch (Exception ex)
            {
                DspCore.Logger?.LogWarning($"Icon {icon.Id} from {icon.OwnerModGuid} failed to resolve its target: {ex}");
                continue;
            }
            if (targetProtoId <= 0)
            {
                continue;
            }

            var proto = ResolveTargetProto(icon.TargetKind, targetProtoId);
            if (proto == null)
            {
                DspCore.Logger?.LogWarning($"Icon {icon.Id} target {icon.TargetKind}:{targetProtoId} does not exist.");
                continue;
            }

            if (VirtualIcons.GetOverridePath(proto) is { } currentPath)
            {
                if (currentPath.Length > 0 && !VirtualIcons.TryGet(currentPath, out _) && Resources.Load<Sprite>(currentPath) is { } current)
                    Bind(proto, current);
                continue;
            }

            var sprite = ResolveSprite(icon, out var resolvedPath);
            if (sprite == null)
            {
                DspCore.Logger?.LogWarning($"Icon {icon.Id} from {icon.OwnerModGuid} could not be loaded from {icon.AssetPath}.");
                continue;
            }

            if (VirtualIcons.ApplyResolvedPath(proto, icon, resolvedPath)) Bind(proto, sprite);
        }

        // An existing proto can keep its preloaded sprite after a data phase changes only IconPath.
        if (VirtualIconRegistry.HasMounts)
        {
            ApplyMountedPaths(LDB.items?.dataArray);
            ApplyMountedPaths(LDB.recipes?.dataArray);
            ApplyMountedPaths(LDB.techs?.dataArray);
            ApplyMountedPaths(LDB.signals?.dataArray);
        }

        if (itemIcons.Count == 0) return;
        // ItemProto.Preload 只给没有独立图标的模型补图，按最终物品顺序处理共享模型。
        var models = LDB.models?.modelArray;
        if (models != null && LDB.items?.dataArray is { } items)
        {
            foreach (var item in items)
            {
                if (item == null || !itemIcons.TryGetValue(item.ID, out var sprite)) continue;
                for (int i = 0; i < item.ModelCount && (uint)(item.ModelIndex + i) < (uint)models.Length; i++)
                {
                    var model = models[item.ModelIndex + i];
                    if (model != null && model.iconSprite == null) model.OverrideIconSprite(sprite);
                }
            }
        }

        // RecipeProto.Preload 在绑定之前复制首个产物的图标。显式配方图标保持优先。
        if (LDB.recipes?.dataArray == null) return;
        foreach (var recipe in LDB.recipes.dataArray)
        {
            if (recipe == null || !string.IsNullOrEmpty(recipe.IconPath) || recipeIcons.Contains(recipe.ID)) continue;
            if (recipe.Results is { Length: > 0 } && itemIcons.TryGetValue(recipe.Results[0], out var sprite))
                SetIconSprite(recipe, sprite);
        }

        void ApplyMountedPaths(Proto[]? protos)
        {
            if (protos == null) return;
            foreach (var proto in protos)
            {
                var path = VirtualIcons.GetIconPath(proto);
                if (path != null && VirtualIcons.TryGet(path, out var sprite)) Bind(proto, sprite);
            }
        }

        void Bind(Proto proto, Sprite sprite)
        {
            SetIconSprite(proto, sprite);
            if (proto is ItemProto item) itemIcons[item.ID] = sprite;
            if (proto is RecipeProto recipe)
            {
                recipe.hasIcon = true;
                recipeIcons.Add(recipe.ID);
            }
        }
    }

    public static Sprite? ResolveSprite(IconDescriptor icon) => ResolveSprite(icon, out _);

    private static Sprite? ResolveSprite(IconDescriptor icon, out string resolvedPath)
    {
        HashSet<string>? visited = null;
        while (true)
        {
            // A mount can be replaced without changing the descriptor or the fallback chain.
            resolvedPath = icon.VirtualPath ?? icon.AssetPath;
            if (VirtualIcons.TryGet(resolvedPath, out var mounted)) return mounted;
            if (SpriteCache.TryGetValue(icon.Id, out var cached) && ReferenceEquals(cached.Descriptor, icon) && cached.Sprite != null)
            {
                resolvedPath = cached.Path;
                return cached.Sprite;
            }

            Sprite? sprite;
            try { sprite = LoadSprite(icon, out resolvedPath); }
            catch (Exception ex)
            {
                DspCore.Logger?.LogWarning($"Icon {icon.Id} from {icon.OwnerModGuid} failed to load: {ex}");
                sprite = null;
            }
            if (sprite != null)
            {
                SpriteCache[icon.Id] = (icon, sprite, resolvedPath);
                return sprite;
            }

            if (icon.Fallback != null)
            {
                icon = icon.Fallback;
                continue;
            }

            if (icon.FallbackIconId == null || !DspCore.Icons.TryGet(icon.FallbackIconId, out var fallback)) return null;
            visited ??= new HashSet<string>(StringComparer.Ordinal);
            visited.Add(icon.Id);
            if (visited.Contains(fallback.Id))
            {
                DspCore.Logger?.LogWarning($"Icon fallback cycle at {fallback.Id} from {fallback.OwnerModGuid}.");
                return null;
            }

            icon = fallback;
        }
    }

    private static Sprite? LoadSprite(IconDescriptor icon, out string resolvedPath)
    {
        resolvedPath = string.Empty;
        var assetPath = icon.AssetPath;
        if (string.IsNullOrWhiteSpace(assetPath))
        {
            return null;
        }

        if (IconAssetPaths.TryParseAssemblyFile(assetPath, out var dllPath, out var manifestName))
        {
            try
            {
                var resolved = VirtualIconSourcePath.Resolve(dllPath, icon.OwnerModGuid);
                return LoadEmbeddedSprite(LoadResourceAssembly(resolved), manifestName);
            }
            catch (Exception ex) when (ex is IOException || ex is BadImageFormatException)
            {
                DspCore.Logger?.LogWarning(ex.Message);
                return null;
            }
        }

        if (IconAssetPaths.TryParseEmbedded(assetPath, out var assemblyName, out var resourceName))
        {
            return LoadEmbeddedSprite(assemblyName, resourceName);
        }

        if (IconAssetPaths.TryParseAssetBundle(assetPath, out var bundlePath, out var assetName))
        {
            return LoadAssetBundleSprite(icon.OwnerModGuid, bundlePath, assetName);
        }

        // Unity uses the original resource key. Only file reads need the resolved disk path.
        var resourcePath = icon.VirtualPath ?? assetPath;
        var sprite = Resources.Load<Sprite>(resourcePath);
        if (sprite != null)
        {
            resolvedPath = resourcePath;
            return sprite;
        }

        var texture = Resources.Load<Texture2D>(resourcePath);
        if (texture != null)
        {
            resolvedPath = resourcePath;
            return CreateSprite(texture);
        }

        if (!DspCore.Resources.TryReadBytes(icon.OwnerModGuid, assetPath, out var data, out _))
        {
            return null;
        }

        return LoadPngSprite(data);
    }

    private static Sprite? LoadEmbeddedSprite(string assemblyName, string resourceName)
    {
        if (!AssemblyCache.TryGetValue(assemblyName, out var assembly))
        {
            var loaded = AppDomain.CurrentDomain.GetAssemblies();
            for (var i = 0; i < loaded.Length; i++)
            {
                if (string.Equals(loaded[i].GetName().Name, assemblyName, StringComparison.Ordinal))
                {
                    assembly = loaded[i];
                    break;
                }
            }

            if (assembly != null)
            {
                AssemblyCache[assemblyName] = assembly;
            }
        }

        if (assembly == null)
        {
            DspCore.Logger?.LogWarning($"Embedded icon assembly {assemblyName} is not loaded.");
            return null;
        }

        return LoadEmbeddedSprite(assembly, resourceName);
    }

    internal static Assembly LoadResourceAssembly(string path)
    {
        if (!AssemblyCache.TryGetValue(path, out var assembly) || assembly == null)
        {
            AssemblyCache[path] = assembly = Assembly.LoadFrom(path);
        }

        return assembly;
    }

    internal static Sprite? LoadEmbeddedSprite(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream == null)
        {
            DspCore.Logger?.LogWarning($"Embedded icon resource {resourceName} was not found in {assembly.GetName().Name}.");
            return null;
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return LoadPngSprite(buffer.ToArray());
    }

    private static Sprite? LoadAssetBundleSprite(string ownerModGuid, string bundlePath, string assetName)
    {
        if (DspCore.Resources.TryResolveExistingFile(ownerModGuid, bundlePath, out var existingPath))
        {
            bundlePath = existingPath;
        }
        else
        {
            bundlePath = DspCore.Resources.ResolvePath(ownerModGuid, bundlePath);
        }

        var bundle = LoadBundleFromFile(bundlePath);
        if (bundle == null)
        {
            DspCore.Logger?.LogWarning($"AssetBundle icon bundle {bundlePath} could not be loaded.");
            return null;
        }

        var sprite = bundle.LoadAsset<Sprite>(assetName);
        if (sprite != null && sprite.texture != null)
        {
            return sprite;
        }

        var texture = bundle.LoadAsset<Texture2D>(assetName);
        if (texture != null)
        {
            return CreateSprite(texture);
        }

        if (sprite != null)
        {
            return sprite;
        }

        DspCore.Logger?.LogWarning($"AssetBundle icon asset {assetName} was not found in {bundlePath}.");
        return null;
    }

    internal static AssetBundle? LoadBundleFromFile(string path)
    {
        path = Path.GetFullPath(path);
        if (!AssetBundleCache.TryGetValue(path, out var bundle) || bundle == null)
        {
            if (!File.Exists(path)) return null;
            bundle = AssetBundle.LoadFromFile(path);
            if (bundle != null) AssetBundleCache[path] = bundle;
        }

        return bundle;
    }

    internal static bool TryGetCachedBundle(string nameOrPath, out AssetBundle? bundle)
    {
        bundle = null;
        if (string.IsNullOrWhiteSpace(nameOrPath)) return false;

        try
        {
            var fullPath = Path.GetFullPath(nameOrPath);
            if (AssetBundleCache.TryGetValue(fullPath, out bundle) && bundle != null)
            {
                return true;
            }
        }
        catch
        {
            // Ignore malformed path strings and fall back to name lookup.
        }

        var targetName = MountedBundleRuntime.TryGetFileName(nameOrPath.Trim()) ?? string.Empty;
        foreach (var entry in AssetBundleCache)
        {
            if (entry.Value == null) continue;
            if (string.Equals(entry.Key, nameOrPath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(MountedBundleRuntime.TryGetFileName(entry.Key), targetName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(MountedBundleRuntime.TryGetFileNameWithoutExtension(entry.Key), targetName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(entry.Value.name, nameOrPath, StringComparison.OrdinalIgnoreCase))
            {
                bundle = entry.Value;
                return true;
            }
        }

        bundle = null;
        return false;
    }

    internal static Sprite CreateSprite(Texture2D texture) =>
        Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f);

    internal static Sprite? LoadPngSprite(byte[] data)
    {
        var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!ImageConversion.LoadImage(decoded, data)) return null;
            var texture = new Texture2D(decoded.width, decoded.height, TextureFormat.ARGB32, true)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            try
            {
                texture.SetPixels32(decoded.GetPixels32());
                texture.Apply(true, false);
                return CreateSprite(texture);
            }
            catch
            {
                UnityEngine.Object.Destroy(texture);
                throw;
            }
        }
        finally
        {
            UnityEngine.Object.Destroy(decoded);
        }
    }

    private static Proto? ResolveTargetProto(ProtoKind kind, int protoId)
    {
        return kind switch
        {
            ProtoKind.Item => LDB.items.Select(protoId),
            ProtoKind.Recipe => LDB.recipes.Select(protoId),
            ProtoKind.Tech => LDB.techs.Select(protoId),
            ProtoKind.Tutorial => LDB.tutorial.Select(protoId),
            ProtoKind.Signal => LDB.signals.Select(protoId),
            _ => null
        };
    }

    private static void SetIconSprite(Proto proto, Sprite sprite)
    {
        var type = proto.GetType();
        if (!IconSpriteFields.TryGetValue(type, out var field))
        {
            field = AccessTools.Field(type, "_iconSprite");
            if (field == null) DspCore.Logger?.LogWarning($"{type.Name} has no _iconSprite field; icon binding skipped.");
            IconSpriteFields[type] = field;
        }

        field?.SetValue(proto, sprite);
    }
}
