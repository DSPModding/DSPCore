namespace DSPCore;

/// <summary>
/// 描述一个模组资源根。
/// Describes a mod resource root.
/// </summary>
internal sealed record ResourceDescriptor
{
    internal ResourceDescriptor(string Id, string OwnerModGuid, string Keyword, string RootPath, string? BundleName = null)
    {
        this.Id = Id;
        this.OwnerModGuid = OwnerModGuid;
        this.Keyword = Keyword;
        this.RootPath = RootPath;
        this.BundleName = BundleName;
    }

    /// <summary>
    /// 资源根 ID。
    /// Resource root id.
    /// </summary>
    public string Id { get; init; }

    /// <summary>
    /// 声明方模组 GUID。
    /// Declaring mod GUID.
    /// </summary>
    public string OwnerModGuid { get; internal init; }

    /// <summary>
    /// 资源关键字。
    /// Resource keyword.
    /// </summary>
    public string Keyword { get; init; }

    /// <summary>
    /// 资源根路径。
    /// Resource root path.
    /// </summary>
    public string RootPath { get; init; }

    /// <summary>
    /// 可选资源包名称。
    /// Optional asset bundle name.
    /// </summary>
    public string? BundleName { get; init; }

    /// <summary>
    /// 把相对路径解析到这个资源根下。
    /// Resolves a relative path under this resource root.
    /// </summary>
    /// <param name="relativePath">相对路径或绝对路径。Relative or rooted path.</param>
    /// <returns>解析后的路径。Resolved path.</returns>
    public string ResolvePath(string relativePath)
    {
        return ResourcePaths.Combine(RootPath, relativePath);
    }
}
