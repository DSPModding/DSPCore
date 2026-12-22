using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 描述一次已生效的虚拟图标挂载，可用于诊断输出。
/// Describes one applied virtual icon mount for diagnostics.
/// </summary>
internal sealed class VirtualIconMount
{
    internal VirtualIconMount(
        string pathPrefix,
        string ownerModGuid,
        string sourcePath,
        string sourcePrefix,
        IReadOnlyList<string> iconPaths,
        UnityEngine.AssetBundle? bundle = null)
    {
        PathPrefix = pathPrefix;
        OwnerModGuid = ownerModGuid;
        SourcePath = sourcePath;
        SourcePrefix = sourcePrefix;
        IconPaths = iconPaths;
        Bundle = bundle;
    }

    /// <summary>
    /// 若该挂载来自 AssetBundle，则返回对应的已加载 AssetBundle 句柄；否则为 null。
    /// Returns the loaded AssetBundle handle when this mount came from an AssetBundle; otherwise null.
    /// </summary>
    public UnityEngine.AssetBundle? Bundle { get; }

    /// <summary>
    /// 拦截的资源路径前缀。
    /// Intercepted resource path prefix.
    /// </summary>
    public string PathPrefix { get; }

    /// <summary>
    /// 所属模组 GUID。
    /// Owner mod GUID.
    /// </summary>
    public string OwnerModGuid { get; }

    /// <summary>
    /// 图标来源的完整路径或程序集名称。
    /// Full path or assembly name of the icon source.
    /// </summary>
    public string SourcePath { get; }

    /// <summary>
    /// 来源内用于筛选图标的前缀。
    /// Prefix used to filter icons within the source.
    /// </summary>
    public string SourcePrefix { get; }

    /// <summary>
    /// 这次挂载登记的完整资源路径。
    /// Full resource paths registered by this mount.
    /// </summary>
    public IReadOnlyList<string> IconPaths { get; }

    /// <summary>
    /// 这次挂载登记的图标数量。
    /// Number of icons registered by this mount.
    /// </summary>
    public int IconCount => IconPaths.Count;
}
