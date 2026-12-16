namespace DSPCore;

public sealed partial class ModContext
{
    /// <summary>
    /// 为当前模组注册一个自定义研究矩阵物品并返回可链式设置元数据等价的注册句柄。
    /// Registers a custom research matrix item for this mod and returns a handle for chaining metadata equivalence.
    /// </summary>
    public MatrixRegistration AddMatrix(int itemId, UnityEngine.Color32 color)
    {
        uint rgba = ((uint)color.r << 24) | ((uint)color.g << 16) | ((uint)color.b << 8) | color.a;
        return Matrices.Register(Guid, itemId, rgba);
    }
}
