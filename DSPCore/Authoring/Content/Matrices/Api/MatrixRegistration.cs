namespace DSPCore;

/// <summary>
/// 单个自定义研究矩阵的注册句柄，用于链式声明元数据等价关系。
/// Registration handle for one custom research matrix, used to chain metadata-equivalence declarations.
/// </summary>
public sealed class MatrixRegistration
{
    private readonly MatrixRegistry registry;

    internal MatrixRegistration(MatrixRegistry registry, string ownerModGuid, int itemId, int index, uint colorRgba)
    {
        this.registry = registry;
        OwnerModGuid = ownerModGuid;
        ItemId = itemId;
        Index = index;
        ColorRgba = colorRgba;
    }

    /// <summary>所属模组 GUID。Owning mod GUID.</summary>
    public string OwnerModGuid { get; }

    /// <summary>矩阵物品 ID。Matrix item id.</summary>
    public int ItemId { get; }

    /// <summary>矩阵在实验室数组中的下标。Lab array index of the matrix.</summary>
    public int Index { get; }

    /// <summary>矩阵显示颜色（RGBA 打包值）。Matrix display color as packed RGBA.</summary>
    public uint ColorRgba { get; }

    /// <summary>为自定义矩阵指定生产动画的着色状态。Specifies the production shader state of this custom matrix.</summary>
    public MatrixRegistration SetShaderState(float value)
    {
        registry.SetShaderState(Index, ItemId, value);
        return this;
    }

    /// <summary>
    /// 声明该矩阵在科技元数据中按倍率等价于某个基础矩阵；多次调用可累加多个基础矩阵。
    /// Declares that this matrix counts as a base matrix at a ratio in tech metadata; call repeatedly to add more base matrices.
    /// </summary>
    public MatrixRegistration SetMetadataEquivalent(int baseItemId, int ratio = 1)
    {
        registry.SetMetadataEquivalent(ItemId, baseItemId, ratio);
        return this;
    }
}
