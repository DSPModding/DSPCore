using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace DSPCore;

/// <summary>
/// 封装同一模组的资源根、程序集和归属信息。
/// Wraps one mod's resource root, assembly, and ownership metadata.
/// </summary>
public sealed partial class ModResourcePack
{
    private readonly Assembly defaultAssembly;

    internal ModResourcePack(string ownerModGuid, string rootPath, Assembly assembly)
    {
        OwnerModGuid = ownerModGuid;
        RootPath = Normalize(rootPath);
        defaultAssembly = assembly;
    }

    /// <summary>
    /// 所属模组 GUID。
    /// Owner mod GUID.
    /// </summary>
    public string OwnerModGuid { get; }

    /// <summary>
    /// 资源根路径。
    /// Resource root path.
    /// </summary>
    public string RootPath { get; }

    /// <summary>
    /// 默认嵌入资源程序集。
    /// Default assembly for embedded resources.
    /// </summary>
    public Assembly Assembly => defaultAssembly;

    /// <summary>
    /// 登记这个资源包的根路径。
    /// Registers this pack's root path.
    /// </summary>
    /// <param name="id">资源根 ID。Resource root id.</param>
    /// <param name="keyword">资源关键字。Resource keyword.</param>
    /// <param name="bundleName">可选资源包名称。Optional asset bundle name.</param>
    public void Root(string id, string keyword, string? bundleName = null)
    {
        DspCore.Resources.RegisterResource(new ResourceDescriptor(id, OwnerModGuid, keyword, RootPath, bundleName));
    }

    /// <summary>
    /// 注册一个属于这个资源包的本地化文本。
    /// Registers a localized text entry owned by this pack.
    /// </summary>
    /// <param name="key">本地化键。Localization key.</param>
    /// <param name="language">语言标识。Language id or abbreviation.</param>
    /// <param name="value">翻译文本。Translated text.</param>
    public void Text(string key, string language, string value)
    {
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, language, value, OwnerModGuid));
    }

    /// <summary>
    /// 为当前资源包登记一种语言的词条字典，返回实际登记数。
    /// Registers a dictionary for one language under this pack and returns the entry count.
    /// </summary>
    public int Text(string language, IReadOnlyDictionary<string, string> translations) =>
        TranslationTableLoader.RegisterLanguage(language, translations, OwnerModGuid);

    /// <summary>
    /// 立即查询已注册的本地化文本。
    /// Immediately queries a registered localization text.
    /// </summary>
    /// <param name="key">本地化键。Localization key.</param>
    /// <param name="value">翻译文本。Translated text.</param>
    /// <param name="language">语言标识；为空时使用当前游戏语言。Language id; current game language is used when omitted.</param>
    /// <returns>找到文本时返回 true。Returns true when a text is found.</returns>
    public bool TryTranslate(string key, out string value, string? language = null)
    {
        return ModResources.TryTranslate(key, out value, language);
    }

    /// <summary>
    /// 立即查询已注册的本地化文本，找不到时返回 fallback 或 key。
    /// Immediately queries a registered localization text and returns fallback or key when missing.
    /// </summary>
    /// <param name="key">本地化键。Localization key.</param>
    /// <param name="language">语言标识；为空时使用当前游戏语言。Language id; current game language is used when omitted.</param>
    /// <param name="fallback">可选 fallback。Optional fallback.</param>
    /// <returns>翻译文本、fallback 或 key。Translated text, fallback, or key.</returns>
    public string Translate(string key, string? language = null, string? fallback = null)
    {
        return ModResources.Translate(key, language, fallback);
    }

    /// <summary>
    /// 从这个资源包下的 Unity Resources 路径注册图标。
    /// Registers an icon from a Unity Resources path under this pack.
    /// </summary>
    public void IconFromResources(string id, string resourcesPath, string? fallbackIconId = null)
    {
        Icons.Register(new IconDescriptor(id, OwnerModGuid, ResolvePath(resourcesPath), fallbackIconId) { VirtualPath = resourcesPath });
    }

    /// <summary>
    /// 从这个资源包下的本地 PNG 文件注册图标。
    /// Registers an icon from a local PNG file under this pack.
    /// </summary>
    public void IconFromFile(string id, string filePath, string? fallbackIconId = null)
    {
        Icons.Register(new IconDescriptor(id, OwnerModGuid, ResolvePath(filePath), fallbackIconId) { VirtualPath = filePath });
    }

    /// <summary>
    /// 从这个资源包的默认程序集注册嵌入 PNG 图标。
    /// Registers an embedded PNG icon from this pack's default assembly.
    /// </summary>
    public void IconFromEmbedded(string id, string resourceName, string? fallbackIconId = null)
    {
        Icons.Register(new IconDescriptor(id, OwnerModGuid, IconAssetPaths.Embedded(defaultAssembly, resourceName), fallbackIconId));
    }

    /// <summary>
    /// 从指定程序集注册嵌入 PNG 图标。
    /// Registers an embedded PNG icon from a specific assembly.
    /// </summary>
    public void IconFromEmbedded(string id, Assembly assembly, string resourceName, string? fallbackIconId = null)
    {
        Icons.Register(new IconDescriptor(id, OwnerModGuid, IconAssetPaths.Embedded(assembly, resourceName), fallbackIconId));
    }

    /// <summary>
    /// 从这个资源包下的 AssetBundle 注册图标。
    /// Registers an icon from an AssetBundle under this pack.
    /// </summary>
    public void IconFromAssetBundle(string id, string bundlePath, string assetName, string? fallbackIconId = null)
    {
        Icons.Register(new IconDescriptor(
            id,
            OwnerModGuid,
            IconAssetPaths.AssetBundle(ResolvePath(bundlePath), assetName),
            fallbackIconId));
    }

    /// <summary>加载本模组目录下的附属资源 DLL（如 <c>MyMod.Resource.dll</c>）并返回程序集实例。Loads a companion resource DLL under this mod pack and returns its Assembly.</summary>
    public Assembly LoadResourceAssembly(string dllPathOrFileName)
    {
        var path = VirtualIconSourcePath.Resolve(dllPathOrFileName, OwnerModGuid, defaultAssembly, RootPath);
        return IconRuntime.LoadResourceAssembly(path);
    }

    /// <summary>加载独立资源 DLL 并把匹配的 PNG 挂载到虚拟前缀。 Loads a standalone resource DLL and mounts the matching PNGs under a virtual prefix.</summary>
    public VirtualIconMount MountResourceAssembly(string dllPathOrFileName, string resourcePrefix, string virtualPathPrefix)
    {
        if (resourcePrefix == null) throw new ArgumentNullException(nameof(resourcePrefix));
        var path = VirtualIconSourcePath.Resolve(dllPathOrFileName, OwnerModGuid, defaultAssembly, RootPath);
        return VirtualIconRegistry.Add(virtualPathPrefix, OwnerModGuid, path, resourcePrefix,
            () => VirtualIconLoader.LoadAssembly(IconRuntime.LoadResourceAssembly(path), resourcePrefix, virtualPathPrefix));
    }

    /// <summary>将已加载程序集中的匹配 PNG 挂载到虚拟前缀。 Mounts matching PNGs from a loaded assembly under a virtual prefix.</summary>
    public VirtualIconMount MountResourceAssembly(Assembly assembly, string resourcePrefix, string virtualPathPrefix)
    {
        if (assembly == null) throw new ArgumentNullException(nameof(assembly));
        if (resourcePrefix == null) throw new ArgumentNullException(nameof(resourcePrefix));
        return VirtualIconRegistry.Add(virtualPathPrefix, OwnerModGuid, assembly.FullName ?? assembly.GetName().Name ?? string.Empty, resourcePrefix,
            () => VirtualIconLoader.LoadAssembly(assembly, resourcePrefix, virtualPathPrefix));
    }

    /// <summary>挂载资源包文件，可覆盖预制体渲染器的共享材质。Mounts a bundle file with optional prefab renderer materials.</summary>

    public VirtualIconMount MountAssetBundle(string bundlePath, string virtualPathPrefix, string? assetNamePrefix = null,
        UnityEngine.Material[]? materialOverrides = null)
    {
        var path = VirtualIconSourcePath.Resolve(bundlePath, OwnerModGuid, defaultAssembly, RootPath);
        var bundle = IconRuntime.LoadBundleFromFile(path) ?? throw new System.IO.InvalidDataException($"Cannot load AssetBundle '{path}'.");
        return MountedBundleRuntime.Mount(OwnerModGuid, bundle, path, virtualPathPrefix, assetNamePrefix, materialOverrides);
    }

    /// <summary>挂载已加载的资源包，可覆盖预制体渲染器的共享材质。Mounts a loaded bundle with optional prefab renderer materials.</summary>
    public VirtualIconMount MountAssetBundle(UnityEngine.AssetBundle bundle, string virtualPathPrefix,
        string? assetNamePrefix = null, UnityEngine.Material[]? materialOverrides = null) =>
        MountedBundleRuntime.Mount(OwnerModGuid, bundle, bundle?.name ?? string.Empty, virtualPathPrefix, assetNamePrefix, materialOverrides);

    /// <summary>
    /// 查找当前资源包或 DSPCore 已挂载的 AssetBundle 实例，避免重复调用 LoadFromFile。
    /// Looks up a mounted AssetBundle for this pack or DSPCore to avoid calling LoadFromFile twice.
    /// </summary>
    public bool TryGetAssetBundle(string nameOrPath, out UnityEngine.AssetBundle? bundle)
    {
        if (!string.IsNullOrWhiteSpace(nameOrPath))
        {
            var resolved = ResolvePath(nameOrPath);
            if (!string.Equals(resolved, nameOrPath, StringComparison.Ordinal) &&
                MountedBundleRuntime.TryGetAssetBundle(resolved, out bundle))
            {
                return true;
            }
        }

        return MountedBundleRuntime.TryGetAssetBundle(nameOrPath, out bundle);
    }

    /// <summary>将本地目录及子目录中的 PNG 挂载到虚拟前缀。 Mounts PNGs from a local directory and its subdirectories under a virtual prefix.</summary>
    public VirtualIconMount MountIconDirectory(string directoryPath, string virtualPathPrefix)
    {
        var path = VirtualIconSourcePath.Resolve(directoryPath, OwnerModGuid, defaultAssembly, RootPath, directory: true);
        return VirtualIconRegistry.Add(virtualPathPrefix, OwnerModGuid, path, string.Empty,
            () => VirtualIconLoader.LoadDirectory(path, virtualPathPrefix));
    }

    /// <summary>
    /// 注册这个资源包下的图标并绑定到目标 Proto。
    /// Registers an icon under this pack and binds it to a target proto.
    /// </summary>
    public void BindIconToProto(
        string id,
        string assetPath,
        ProtoKind targetKind,
        int targetProtoId,
        string? fallbackIconId = null)
    {
        Icons.Register(new IconDescriptor(id, OwnerModGuid, ResolvePath(assetPath), fallbackIconId, targetKind, targetProtoId)
        {
            VirtualPath = assetPath
        });
    }

    /// <summary>
    /// 注册这个资源包下的图标并绑定到物品 Proto。
    /// Registers an icon under this pack and binds it to an item proto.
    /// </summary>
    /// <param name="id">图标 ID。Icon id.</param>
    /// <param name="assetPath">资源路径。Asset path.</param>
    /// <param name="itemId">物品 ID。Item id.</param>
    /// <param name="fallbackIconId">可选 fallback 图标 ID。Optional fallback icon id.</param>
    public void ItemIcon(string id, string assetPath, int itemId, string? fallbackIconId = null)
    {
        BindIconToProto(id, assetPath, ProtoKind.Item, itemId, fallbackIconId);
    }

    /// <summary>
    /// 注册这个资源包下的图标并绑定到配方 Proto。
    /// Registers an icon under this pack and binds it to a recipe proto.
    /// </summary>
    /// <param name="id">图标 ID。Icon id.</param>
    /// <param name="assetPath">资源路径。Asset path.</param>
    /// <param name="recipeId">配方 ID。Recipe id.</param>
    /// <param name="fallbackIconId">可选 fallback 图标 ID。Optional fallback icon id.</param>
    public void RecipeIcon(string id, string assetPath, int recipeId, string? fallbackIconId = null)
    {
        BindIconToProto(id, assetPath, ProtoKind.Recipe, recipeId, fallbackIconId);
    }

    /// <summary>
    /// 注册这个资源包下的图标并绑定到科技 Proto。
    /// Registers an icon under this pack and binds it to a tech proto.
    /// </summary>
    /// <param name="id">图标 ID。Icon id.</param>
    /// <param name="assetPath">资源路径。Asset path.</param>
    /// <param name="techId">科技 ID。Tech id.</param>
    /// <param name="fallbackIconId">可选 fallback 图标 ID。Optional fallback icon id.</param>
    public void TechIcon(string id, string assetPath, int techId, string? fallbackIconId = null)
    {
        BindIconToProto(id, assetPath, ProtoKind.Tech, techId, fallbackIconId);
    }

    /// <summary>
    /// 注册这个资源包下的图标并绑定到指引或教程 Proto。
    /// Registers an icon under this pack and binds it to a tutorial or guide proto.
    /// </summary>
    /// <param name="id">图标 ID。Icon id.</param>
    /// <param name="assetPath">资源路径。Asset path.</param>
    /// <param name="tutorialId">指引或教程 ID。Tutorial or guide id.</param>
    /// <param name="fallbackIconId">可选 fallback 图标 ID。Optional fallback icon id.</param>
    public void TutorialIcon(string id, string assetPath, int tutorialId, string? fallbackIconId = null)
    {
        BindIconToProto(id, assetPath, ProtoKind.Tutorial, tutorialId, fallbackIconId);
    }

    /// <summary>
    /// 注册这个资源包下的图标并绑定到信号 Proto。
    /// Registers an icon under this pack and binds it to a signal proto.
    /// </summary>
    /// <param name="id">图标 ID。Icon id.</param>
    /// <param name="assetPath">资源路径。Asset path.</param>
    /// <param name="signalId">信号 ID。Signal id.</param>
    /// <param name="fallbackIconId">可选 fallback 图标 ID。Optional fallback icon id.</param>
    public void SignalIcon(string id, string assetPath, int signalId, string? fallbackIconId = null)
    {
        BindIconToProto(id, assetPath, ProtoKind.Signal, signalId, fallbackIconId);
    }

    /// <summary>
    /// 注册这个资源包默认程序集中的嵌入 PNG 图标并绑定到目标 Proto。
    /// Registers an embedded PNG icon from this pack's default assembly and binds it to a target proto.
    /// </summary>
    public void BindEmbeddedIconToProto(
        string id,
        string resourceName,
        ProtoKind targetKind,
        int targetProtoId,
        string? fallbackIconId = null)
    {
        Icons.Register(new IconDescriptor(
            id,
            OwnerModGuid,
            IconAssetPaths.Embedded(defaultAssembly, resourceName),
            fallbackIconId,
            targetKind,
            targetProtoId));
    }

    /// <summary>
    /// 注册指定程序集中的嵌入 PNG 图标并绑定到目标 Proto。
    /// Registers an embedded PNG icon from a specific assembly and binds it to a target proto.
    /// </summary>
    public void BindEmbeddedIconToProto(
        string id,
        Assembly assembly,
        string resourceName,
        ProtoKind targetKind,
        int targetProtoId,
        string? fallbackIconId = null)
    {
        Icons.Register(new IconDescriptor(
            id,
            OwnerModGuid,
            IconAssetPaths.Embedded(assembly, resourceName),
            fallbackIconId,
            targetKind,
            targetProtoId));
    }

    /// <summary>
    /// 注册这个资源包下的 AssetBundle 图标并绑定到目标 Proto。
    /// Registers an AssetBundle icon under this pack and binds it to a target proto.
    /// </summary>
    public void BindAssetBundleIconToProto(
        string id,
        string bundlePath,
        string assetName,
        ProtoKind targetKind,
        int targetProtoId,
        string? fallbackIconId = null)
    {
        Icons.Register(new IconDescriptor(
            id,
            OwnerModGuid,
            IconAssetPaths.AssetBundle(ResolvePath(bundlePath), assetName),
            fallbackIconId,
            targetKind,
            targetProtoId));
    }

    /// <summary>
    /// 把相对路径解析到资源包根路径下。
    /// Resolves a relative path under this pack's root path.
    /// </summary>
    public string ResolvePath(string relativePath)
    {
        var registered = DspCore.Resources.GetResources()
            .FirstOrDefault(item =>
                string.Equals(item.OwnerModGuid, OwnerModGuid, StringComparison.Ordinal)
                && string.Equals(Normalize(item.RootPath), RootPath, StringComparison.Ordinal));
        return registered?.ResolvePath(relativePath) ?? ResourcePaths.Combine(RootPath, relativePath);
    }

    /// <summary>登记一个词条的多种译文并返回有效译文数。Registers translations for one key and returns the valid translation count.</summary>
    public int RegisterTranslations(string key, IReadOnlyDictionary<string, string> translations) =>
        TranslationTableLoader.Register(key, translations, OwnerModGuid);

    /// <summary>登记多语词表并返回至少有一种有效译文的词条数。Registers a table and counts keys with at least one valid translation.</summary>
    public int RegisterTranslations<TTranslations>(IEnumerable<KeyValuePair<string, TTranslations>> table)
        where TTranslations : IReadOnlyDictionary<string, string> =>
        TranslationTableLoader.RegisterAll(table, OwnerModGuid);

    /// <summary>按本模组的资源关键字解析路径。Resolves a path by this mod's resource keyword.</summary>
    public bool TryResolvePath(string keyword, string relativePath, out string path) =>
        DspCore.Resources.TryResolvePath(OwnerModGuid, keyword, relativePath, out path);

    /// <summary>查找本模组已存在的资源文件。Locates an existing resource file for this mod.</summary>
    public bool TryResolveExistingFile(string relativePath, out string resolvedPath, string? keyword = null) =>
        DspCore.Resources.TryResolveExistingFile(OwnerModGuid, relativePath, out resolvedPath, keyword);

    /// <summary>打开本模组的资源文件，调用方负责关闭流。Opens a resource file for this mod and leaves disposal to the caller.</summary>
    public bool TryOpenRead(string relativePath, out Stream stream, out string resolvedPath, string? keyword = null) =>
        DspCore.Resources.TryOpenRead(OwnerModGuid, relativePath, out stream, out resolvedPath, keyword);

    /// <summary>读取本模组资源文件的字节。Reads the bytes of a resource file for this mod.</summary>
    public bool TryReadBytes(string relativePath, out byte[] data, out string resolvedPath, string? keyword = null) =>
        DspCore.Resources.TryReadBytes(OwnerModGuid, relativePath, out data, out resolvedPath, keyword);

    private static string Normalize(string path)
    {
        return ResourcePaths.Normalize(path);
    }
}
