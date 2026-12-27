using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using FilePath = System.IO.Path;
using Object = UnityEngine.Object;

namespace DSPCore;

public sealed partial class ModResourcePack
{
    private readonly Dictionary<Assembly, ResourceSource> assemblies = new();
    private readonly Dictionary<AssetBundle, ResourceSource> bundles = new();
    private readonly Dictionary<string, (object Origin, ResourceSource Source, string Prefix)> sources = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>打开插件旁的资源程序集，不改变其他来源。Opens a companion assembly without switching other sources.</summary>
    public ResourceSource FromAssembly(string fileName) => FromAssembly(LoadResourceAssembly(fileName));

    /// <summary>打开已加载的程序集。Opens an already loaded assembly.</summary>
    public ResourceSource FromAssembly(Assembly assembly)
    {
        if (assembly == null) throw new ArgumentNullException(nameof(assembly));
        if (!assemblies.TryGetValue(assembly, out var source) || !source.Active)
            assemblies[assembly] = source = new ResourceSource(this, assembly);
        return source;
    }

    /// <summary>打开插件旁的资源包，包内路径相对 Assets 目录。Opens a bundle with paths relative to its Assets directory.</summary>
    public ResourceSource FromAssetBundle(string fileName)
    {
        var path = VirtualIconSourcePath.Resolve(fileName, OwnerModGuid, ownerAssembly, RootPath);
        var source = Open("bundle:" + LogicalPath(path), path, prefix => new ResourceSource(this, path, true, prefix)).Source;
        bundles[source.Bundle!] = source;
        return source;
    }

    /// <summary>使用已加载的资源包，提供方仍负责卸载。Uses a loaded bundle whose provider remains responsible for unloading it.</summary>
    public ResourceSource FromAssetBundle(AssetBundle bundle)
    {
        if (bundle == null) throw new ArgumentNullException(nameof(bundle));
        if (!bundles.TryGetValue(bundle, out var source) || !source.Active)
        {
            var name = ResourcePaths.Normalize(bundle.name);
            if (ResourcePaths.IsRooted(name)) name = FilePath.GetFileName(name);
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("An unnamed bundle requires an explicit MountAssetBundle prefix.", nameof(bundle));
            bundles[bundle] = source = Open("borrowed:" + name, bundle, prefix => new ResourceSource(this, bundle, prefix)).Source;
        }
        return source;
    }

    /// <summary>打开独立的本地资源目录。Opens an independent directory of loose resources.</summary>
    public ResourceSource FromDirectory(string directory)
    {
        var path = VirtualIconSourcePath.Resolve(directory, OwnerModGuid, ownerAssembly, RootPath, directory: true);
        return Open("directory:" + LogicalPath(path), path, prefix => new ResourceSource(this, path, false, prefix)).Source;
    }

    internal string AssemblyPrefix(ResourceSource source)
    {
        var assembly = source.Assembly!;
        var name = assembly.IsDynamic || string.IsNullOrEmpty(assembly.Location) ? assembly.GetName().Name! : LogicalPath(assembly.Location);
        string key = "assembly:" + name;
        return Open(key, assembly, _ => source).Prefix;
    }

    private string LogicalPath(string path)
    {
        var root = ResourcePaths.Normalize(FilePath.GetFullPath(string.IsNullOrEmpty(RootPath) ? "." : RootPath)).TrimEnd('/');
        var file = ResourcePaths.Normalize(path);
        if (file.Equals(root, StringComparison.OrdinalIgnoreCase)) return ".";
        return file.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase) ? file.Substring(root.Length + 1) : FilePath.GetFileName(file);
    }

    private (object Origin, ResourceSource Source, string Prefix) Open(string key, object origin, Func<string, ResourceSource> create)
    {
        if (sources.TryGetValue(key, out var entry) && entry.Source.Active)
        {
            if (ReferenceEquals(entry.Origin, origin) || origin is string path && path.Equals(entry.Origin as string, StringComparison.OrdinalIgnoreCase))
                return entry;
            throw new InvalidOperationException($"Duplicate resource source '{key}' for '{OwnerModGuid}'. Use distinct names or explicit mount prefixes.");
        }
        var prefix = StablePrefix(key);
        return sources[key] = (origin, create(prefix), prefix);
    }

    private string StablePrefix(string key)
    {
        // PrefabPath is persisted in model bindings and compared across peers. Keep the prefix bounded and independent of install location.
        using var hash = SHA256.Create();
        var identity = Encoding.UTF8.GetBytes(OwnerModGuid + "\0" + key.ToUpperInvariant());
        return ResourceSource.Reserved + BitConverter.ToString(hash.ComputeHash(identity)).Replace("-", "") + "/";
    }
}

/// <summary>独立的资源来源，使用相对路径读取资源。Reads relative paths from one independent resource source.</summary>
public sealed class ResourceSource
{
    internal const string Reserved = "Assets/DSPCore.Private/";
    private readonly ModResourcePack pack;
    private readonly string? directory;
    private readonly AssetBundle? bundle;
    private readonly Dictionary<string, string> paths = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> names = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> ambiguous = new(StringComparer.OrdinalIgnoreCase);
    private readonly int generation = VirtualIconRegistry.Generation;
    private string? prefix;
    private string Prefix => prefix ??= pack.AssemblyPrefix(this);
    // Translation deduplication follows the live source instance, even for in-memory assemblies sharing a display name.
    internal string TranslationIdentity { get; } = Guid.NewGuid().ToString("N");
    internal bool Active => generation == VirtualIconRegistry.Generation;
    internal AssetBundle? Bundle => bundle;
    internal string? DirectoryPath => directory;
    internal ICollection<string> AssetNames => names.Keys;
    internal Assembly? Assembly { get; }

    internal ResourceSource(ModResourcePack pack, Assembly assembly)
    {
        this.pack = pack;
        Assembly = assembly;
        foreach (var name in assembly.GetManifestResourceNames())
        {
            var dotted = name.Replace('/', '.');
            Index(dotted, name);
            // A project's default namespace may precede its logical resource path.
            for (int i = dotted.IndexOf('.'); i >= 0; i = dotted.IndexOf('.', i + 1))
                Index(dotted.Substring(i + 1), name);
        }
    }

    internal ResourceSource(ModResourcePack pack, string location, bool isBundle, string prefix)
    {
        this.prefix = prefix;
        this.pack = pack;
        if (!isBundle) { directory = location; return; }
        bundle = MountedBundleRuntime.MountFile(pack.OwnerModGuid, location, Prefix, "assets", null, IndexBundleAsset).Bundle!;
    }

    internal ResourceSource(ModResourcePack pack, AssetBundle bundle, string prefix)
    {
        this.prefix = prefix;
        this.pack = pack;
        this.bundle = bundle;
        MountedBundleRuntime.Mount(pack.OwnerModGuid, bundle, bundle.name, Prefix, "assets", null, IndexBundleAsset);
    }

    private void IndexBundleAsset(string name) => Index(name.Substring("assets/".Length), name);

    private void Index(string key, string name)
    {
        if (names.ContainsKey(key)) ambiguous.Add(key);
        else names.Add(key, name);
    }

    private static readonly char[] InvalidCharacters = { ':', '\\', '\0' };

    internal string Relative(string path)
    {
        if (!Active) throw new ObjectDisposedException(nameof(ResourceSource));
        if (string.IsNullOrWhiteSpace(path) || path.IndexOfAny(InvalidCharacters) >= 0)
            throw new ArgumentException("Expected a relative resource path with forward slashes.", nameof(path));
        for (int start = 0, i = 0; i <= path.Length; i++)
        {
            if (i < path.Length && path[i] != '/') continue;
            if (i == start || path[start] == '.' && (i == start + 1 || i == start + 2 && path[start + 1] == '.'))
                throw new ArgumentException("Invalid resource path segment.", nameof(path));
            start = i + 1;
        }
        return path;
    }

    private string? Find(string path)
    {
        if (directory != null)
        {
            var file = FilePath.Combine(directory, path);
            return File.Exists(file) ? file : null;
        }
        var key = Assembly == null ? path : path.Replace('/', '.');
        if (ambiguous.Contains(key)) throw new InvalidDataException($"Ambiguous resource '{path}'. Specify the full name.");
        return names.TryGetValue(key, out var name) ? name : null;
    }

    /// <summary>返回供原版加载的独立路径，图标可省略 PNG 后缀。Returns a private game path, with an optional PNG extension for icons.</summary>
    public string Path(string relativePath)
    {
        var key = Relative(relativePath);
        if (paths.TryGetValue(key, out var cached)) return cached;
        if (key.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) key = key.Substring(0, key.Length - 4);
        var path = Prefix + key;
        if (VirtualIcons.TryGet(path, out _)) return paths[relativePath] = path;
        if (bundle != null)
        {
            if (VirtualIconRegistry.HasAsset(path)) return paths[relativePath] = path;
        }
        else if (Find(key + ".png") is { } file)
        {
            var sprite = Assembly != null ? IconRuntime.LoadEmbeddedSprite(Assembly, file) : IconRuntime.LoadPngSprite(File.ReadAllBytes(file));
            if (sprite == null) throw new InvalidDataException($"Cannot decode PNG '{file}'.");
            VirtualIconRegistry.AddPrivateIcon(path, sprite);
            return paths[relativePath] = path;
        }
        throw new FileNotFoundException($"Resource '{relativePath}' not found.", relativePath);
    }

    /// <summary>按相对路径读取精灵、纹理或资源包中的 Unity 对象。Loads a sprite, texture or bundled Unity object by relative path.</summary>
    public T Load<T>(string relativePath) where T : Object
    {
        if (bundle != null && Find(Relative(relativePath)) is { } asset && !asset.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            return bundle.LoadAsset<T>(asset) ?? throw new InvalidDataException($"Cannot load '{asset}' as {typeof(T).Name}.");
        var path = Path(relativePath);
        if (VirtualIconRuntimePatches.TryResolveVirtualAsset(path, typeof(T), out var value) && value is T typed) return typed;
        throw new InvalidDataException($"Resource '{relativePath}' cannot be loaded as {typeof(T).Name}.");
    }

    internal Stream? OpenRead(string relativePath)
    {
        var file = Find(Relative(relativePath));
        if (file == null) return null;
        if (Assembly != null) return Assembly.GetManifestResourceStream(file);
        if (bundle == null) return File.OpenRead(file);
        var text = bundle.LoadAsset<TextAsset>(file);
        return text == null ? null : new MemoryStream(text.bytes, writable: false);
    }

    /// <summary>读取嵌入文件、磁盘文件或包内 TextAsset，缺失时返回 false。Reads embedded files, loose files or bundled TextAssets, returning false on a miss.</summary>
    public bool TryReadBytes(string relativePath, out byte[] bytes)
    {
        using var stream = OpenRead(relativePath);
        if (stream == null)
        {
            bytes = Array.Empty<byte>();
            return false;
        }
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        bytes = buffer.ToArray();
        return true;
    }

    /// <summary>读取文件字节，找不到时抛出异常。Reads file bytes or throws if the file is missing.</summary>
    public byte[] ReadBytes(string relativePath) => TryReadBytes(relativePath, out var bytes) ? bytes : throw new FileNotFoundException(relativePath);

    /// <summary>从本来源读取音频包并按曲目名创建播放器。Creates a player for an audio bundle stored in this source.</summary>
    public AudioBank AudioBank(string relativePath, params string[] trackNames) => new(this, Relative(relativePath), trackNames);

    /// <summary>为内容文件中的固定虚拟前缀显式挂载资源。Mounts resources under a named virtual prefix for content files.</summary>
    public IReadOnlyList<string> Mount(string relativePath, string virtualPathPrefix)
    {
        var key = Relative(relativePath);
        if (bundle != null) return pack.MountAssetBundle(bundle, virtualPathPrefix, "assets/" + key).IconPaths;
        if (directory != null) return pack.MountIconDirectory(FilePath.Combine(directory, key), virtualPathPrefix);
        return pack.MountResourceAssembly(Assembly!, ManifestPrefix(key, ".png"), virtualPathPrefix).IconPaths;
    }

    internal string ManifestPrefix(string key, string extension)
    {
        var prefix = ResourcePaths.ManifestPrefix(key.Replace('/', '.'));
        string? match = null;
        var nested = "." + prefix;
        foreach (var pair in names)
        {
            if (!pair.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !pair.Key.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) continue;
            // Example.Icons.icons.chip.png has two matching suffixes. Use the innermost folder once.
            if (pair.Key.IndexOf(nested, StringComparison.OrdinalIgnoreCase) >= 0) continue;
            var name = Find(pair.Key)!;
            var candidate = name.Substring(0, name.Length - pair.Key.Length + prefix.Length);
            if (match != null && match != candidate) throw new InvalidDataException($"Ambiguous resource prefix '{key}'. Specify the full prefix.");
            match = candidate;
        }
        return match ?? prefix;
    }
}
