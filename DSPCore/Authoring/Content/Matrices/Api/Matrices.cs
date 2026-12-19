namespace DSPCore;

/// <summary>
/// 研究矩阵查询入口，暴露矩阵总数、物品下标映射与元数据等价关系。
/// Research matrix query entry point exposing total matrix count, item-to-index mapping, and metadata equivalence.
/// </summary>
public static class Matrices
{
    /// <summary>原版矩阵数量（6001..6006）。Vanilla matrix count (6001..6006).</summary>
    public const int VanillaCount = MatrixRegistry.VanillaCount;

    /// <summary>可容纳的矩阵总数上限。Maximum supported total matrix count.</summary>
    public const int MaxCount = MatrixRegistry.MaxCount;

    internal static readonly MatrixRegistry Registry = new MatrixRegistry();

    internal static int Version => Registry.Version;

    /// <summary>当前矩阵总数，未注册自定义矩阵时为 6。Current total matrix count, 6 when no custom matrix is registered.</summary>
    public static int Count => Registry.Count;

    /// <summary>是否存在已注册的自定义矩阵。Whether any custom matrix is registered.</summary>
    public static bool HasCustom => Registry.HasCustom;

    /// <summary>按物品 ID 查询矩阵在实验室数组中的下标。Tries to resolve the lab array index of a matrix item id.</summary>
    public static bool TryGetIndex(int itemId, out int index) => Registry.TryGetIndex(itemId, out index);

    /// <summary>按下标获取矩阵物品 ID，越界返回 0。Gets the matrix item id at an index, or 0 when out of range.</summary>
    public static int GetItemId(int index) => Registry.GetItemId(index);

    /// <summary>查询自定义矩阵声明的元数据等价基础矩阵与倍率。Tries to resolve declared metadata-equivalent base matrices and ratios of a custom matrix.</summary>
    public static bool TryGetMetadataEquivalents(int itemId, out int[] baseItemIds, out int[] ratios) =>
        Registry.TryGetMetadataEquivalents(itemId, out baseItemIds, out ratios);

    internal static MatrixRegistration Register(string ownerModGuid, int itemId, uint colorRgba) =>
        Registry.Register(ownerModGuid, itemId, colorRgba);

    /// <summary>清空自定义注册状态，仅供逻辑测试使用。Clears custom registrations for logic tests only.</summary>
    internal static void ResetForTests()
    {
        Registry.Reset();
        MatrixRuntime.ResetForTests();
    }
}
