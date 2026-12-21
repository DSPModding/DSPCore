using BepInEx;
using DSPCore;
using UnityEngine;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - 把已注册的物品声明为研究矩阵，并声明科技元数据等价关系。
// - 在模组 Awake 中完成声明，随后由 DSPCore 统一接线实验室与研究站。
//
// Usage:
// - Declare matrix items in Awake before the data phase.
// - Declare metadata equivalents so tech property overrides fold into base matrices.
public static class MatrixAuthoringExample
{
    public static void DeclareMatrixItems(BaseUnityPlugin plugin, int boseMatrixItemId, int dissipateMatrixItemId)
    {
        ModContext mod = DspCore.Bind(plugin, ModKind.Standard);
        mod.Data(data => data.CloneBuilding("fast-lab", 2901).ResearchSpeedMultiplier(1.5f));

        mod.RegisterMatrix(boseMatrixItemId, new Color32(51, 102, 204, 255))
            .SetShaderState(0.75f)
            .SetMetadataEquivalent(6001, 2)
            .SetMetadataEquivalent(6002, 1);

        mod.RegisterMatrix(dissipateMatrixItemId, new Color32(204, 102, 51, 255))
            .SetMetadataEquivalent(6003, 1);

        if (Matrices.TryGetIndex(boseMatrixItemId, out int index))
        {
            Debug.Log($"Bose matrix uses lab slot {index}, total matrices: {Matrices.Count}.");
        }
    }
}
