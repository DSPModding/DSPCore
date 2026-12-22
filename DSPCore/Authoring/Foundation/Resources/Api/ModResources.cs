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
    /// <summary>设置资源根目录，相对路径始终从插件目录解析。Sets the asset root, resolving relative paths from the plugin directory.</summary>
    public static ModContext Assets(this ModContext mod, string path)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        var root = ResourcePaths.Combine(mod.PluginDirectory, ModContext.RequireText(path, nameof(path)));
        DspCore.Resources.RegisterResource(new ResourceDescriptor(mod.Guid + ".root", mod.Guid, mod.Guid, root));
        mod.Resources.RootPath = root;
        return mod;
    }

    /// <summary>从模组资源根创建子资源包，默认沿用绑定程序集。Creates a pack relative to the mod root using the bound assembly by default.</summary>
    public static ModResourcePack ResourcePack(this ModContext mod, string rootPath, Assembly? assembly = null)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        return Pack(mod.Guid, mod.Resources.ResolvePath(rootPath), assembly ?? mod.Assembly);
    }

    // Internal pack factory used by ModContext and in-assembly tests; authors receive packs through mod.Resources
    // or mod.ResourcePack(...), so no public entry accepts an author-supplied owner GUID.
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static ModResourcePack Pack(string ownerModGuid, string rootPath = "", Assembly? assembly = null)
    {
        return new ModResourcePack(ownerModGuid, rootPath, assembly ?? Assembly.GetCallingAssembly());
    }

    /// <summary>
    /// 按资源包名、文件名、完整路径或虚拟前缀查找已由 DSPCore 挂载或加载的 AssetBundle 实例。
    /// Looks up a previously mounted or loaded AssetBundle by bundle name, file name, full path, or virtual path prefix.
    /// </summary>
    public static bool TryGetAssetBundle(string nameOrPath, out UnityEngine.AssetBundle? bundle) =>
        MountedBundleRuntime.TryGetAssetBundle(nameOrPath, out bundle);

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
