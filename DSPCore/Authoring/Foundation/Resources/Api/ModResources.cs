using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace DSPCore;

/// <summary>
/// 作者侧模组资源和本地化短入口。
/// Author-facing short entry point for mod resources and localization.
/// </summary>
public static partial class ModResources
{
    /// <summary>
    /// 创建一个复用模组 GUID、资源根和程序集的资源包短入口。
    /// Creates a resource-pack short entry that reuses the mod GUID, root path, and assembly.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="rootPath">资源根路径。Resource root path.</param>
    /// <param name="assembly">默认嵌入资源程序集。Default embedded-resource assembly.</param>
    /// <returns>资源包短入口。Resource-pack short entry.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static ModResourcePack Pack(string ownerModGuid, string rootPath = "", Assembly? assembly = null)
    {
        return new ModResourcePack(ownerModGuid, rootPath, assembly ?? Assembly.GetCallingAssembly());
    }

    /// <summary>加载独立资源 DLL，将匹配的 PNG 挂载到虚拟前缀。 Loads a standalone resource DLL and mounts matching PNGs under a virtual prefix.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static VirtualIconMount MountResourceAssembly(string ownerModGuid, string dllPathOrFileName, string resourcePrefix, string virtualPathPrefix) =>
        Pack(ownerModGuid, assembly: Assembly.GetCallingAssembly()).MountResourceAssembly(dllPathOrFileName, resourcePrefix, virtualPathPrefix);

    /// <summary>将已加载程序集的匹配 PNG 挂载到虚拟前缀。 Mounts matching PNGs from a loaded assembly under a virtual prefix.</summary>
    public static VirtualIconMount MountResourceAssembly(string ownerModGuid, Assembly assembly, string resourcePrefix, string virtualPathPrefix) =>
        Pack(ownerModGuid, assembly: assembly).MountResourceAssembly(assembly, resourcePrefix, virtualPathPrefix);

    /// <summary>将 AB 包中的精灵和纹理挂载到虚拟前缀。 Mounts sprites and textures from an AssetBundle under a virtual prefix.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static VirtualIconMount MountAssetBundle(string ownerModGuid, string bundlePath, string virtualPathPrefix, string? assetNamePrefix) =>
        Pack(ownerModGuid, assembly: Assembly.GetCallingAssembly()).MountAssetBundle(bundlePath, virtualPathPrefix, assetNamePrefix);

    /// <summary>挂载资源包文件，可指定预制体材质。Mounts a bundle file with optional prefab materials.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static VirtualIconMount MountAssetBundle(string ownerModGuid, string bundlePath, string virtualPathPrefix,
        string? assetNamePrefix = null, UnityEngine.Material[]? materialOverrides = null) =>
        Pack(ownerModGuid, assembly: Assembly.GetCallingAssembly()).MountAssetBundle(bundlePath, virtualPathPrefix, assetNamePrefix, materialOverrides);

    /// <summary>挂载已加载的资源包，可为预制体指定材质。Mounts a loaded bundle with optional prefab materials.</summary>
    public static VirtualIconMount MountAssetBundle(string ownerModGuid, UnityEngine.AssetBundle bundle, string virtualPathPrefix,
        string? assetNamePrefix = null, UnityEngine.Material[]? materialOverrides = null) =>
        Pack(ownerModGuid).MountAssetBundle(bundle, virtualPathPrefix, assetNamePrefix, materialOverrides);

    /// <summary>
    /// 按资源包名、文件名、完整路径或虚拟前缀查找已由 DSPCore 挂载或加载的 AssetBundle 实例。
    /// Looks up a previously mounted or loaded AssetBundle by bundle name, file name, full path, or virtual path prefix.
    /// </summary>
    public static bool TryGetAssetBundle(string nameOrPath, out UnityEngine.AssetBundle? bundle) =>
        MountedBundleRuntime.TryGetAssetBundle(nameOrPath, out bundle);

    /// <summary>将本地目录的 PNG 挂载到虚拟前缀。 Mounts PNGs from a local directory under a virtual prefix.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static VirtualIconMount MountIconDirectory(string ownerModGuid, string directoryPath, string virtualPathPrefix) =>
        Pack(ownerModGuid, assembly: Assembly.GetCallingAssembly()).MountIconDirectory(directoryPath, virtualPathPrefix);

    /// <summary>
    /// 注册一个模组资源根。
    /// Registers a mod resource root.
    /// </summary>
    /// <param name="id">资源 ID。Resource id.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="keyword">资源关键字。Resource keyword.</param>
    /// <param name="rootPath">资源根路径。Resource root path.</param>
    /// <param name="bundleName">可选资源包名称。Optional asset bundle name.</param>
    public static void Root(string id, string ownerModGuid, string keyword, string rootPath, string? bundleName = null)
    {
        Register(new ResourceDescriptor(id, ownerModGuid, keyword, rootPath, bundleName));
    }

    /// <summary>
    /// 注册一个本地化文本。
    /// Registers a localized text entry.
    /// </summary>
    /// <param name="key">本地化键。Localization key.</param>
    /// <param name="language">语言标识。Language id or abbreviation.</param>
    /// <param name="value">翻译文本。Translated text.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    public static void Text(string key, string language, string value, string ownerModGuid)
    {
        Localization(new LocalizationEntry(key, language, value, ownerModGuid));
    }

    /// <summary>
    /// 一次性注册中英文双语本地化文本。
    /// Registers both Simplified Chinese and English localization entries in one call.
    /// </summary>
    /// <param name="key">本地化键。Localization key.</param>
    /// <param name="zhCN">中文翻译。Simplified Chinese text.</param>
    /// <param name="enUS">英文翻译。English text.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    public static void BilingualText(string key, string zhCN, string enUS, string ownerModGuid)
    {
        Text(key, "zhCN", zhCN, ownerModGuid);
        Text(key, "enUS", enUS, ownerModGuid);
    }

    /// <summary>
    /// 注册一个资源描述。
    /// Registers a resource descriptor.
    /// </summary>
    /// <param name="descriptor">资源描述。Resource descriptor.</param>
    public static void Register(ResourceDescriptor descriptor)
    {
        DspCore.Resources.RegisterResource(descriptor);
    }

    /// <summary>
    /// 注册一个本地化文本描述。
    /// Registers a localization descriptor.
    /// </summary>
    /// <param name="entry">本地化文本条目。Localization entry.</param>
    public static void Localization(LocalizationEntry entry)
    {
        DspCore.Resources.RegisterLocalization(entry);
    }

    /// <summary>
    /// 立即查询已注册的本地化文本。
    /// Immediately queries a registered localization text.
    /// </summary>
    /// <param name="key">本地化键。Localization key.</param>
    /// <param name="value">翻译文本。Translated text.</param>
    /// <param name="language">语言标识；为空时使用当前游戏语言。Language id; current game language is used when omitted.</param>
    /// <returns>找到文本时返回 true。Returns true when a text is found.</returns>
    public static bool TryTranslate(string key, out string value, string? language = null)
    {
        return DspCore.Resources.TryTranslate(key, out value, language);
    }

    /// <summary>
    /// 立即查询已注册的本地化文本，找不到时返回 fallback 或 key。
    /// Immediately queries a registered localization text and returns fallback or key when missing.
    /// </summary>
    /// <param name="key">本地化键。Localization key.</param>
    /// <param name="language">语言标识；为空时使用当前游戏语言。Language id; current game language is used when omitted.</param>
    /// <param name="fallback">可选 fallback。Optional fallback.</param>
    /// <returns>翻译文本、fallback 或 key。Translated text, fallback, or key.</returns>
    public static string Translate(string key, string? language = null, string? fallback = null)
    {
        return DspCore.Resources.Translate(key, language, fallback);
    }

    /// <summary>
    /// 获取所有资源根。
    /// Gets all resource roots.
    /// </summary>
    /// <returns>资源描述集合。Resource descriptor collection.</returns>
    public static IReadOnlyCollection<ResourceDescriptor> GetResources()
    {
        return DspCore.Resources.GetResources();
    }

    /// <summary>
    /// 获取所有本地化文本。
    /// Gets all localization entries.
    /// </summary>
    /// <returns>本地化文本集合。Localization entry collection.</returns>
    public static IReadOnlyList<LocalizationEntry> GetLocalizations()
    {
        return DspCore.Resources.GetLocalizations();
    }
}
