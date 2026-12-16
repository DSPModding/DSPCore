using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - 给配方声明额外耗电倍率和产物溢出掩码。
// - 声明在 proto 阶段完成，运行时按最终配方 ID 查表。
//
// Usage:
// - Declare extra power and product overflow during a proto phase.
// - The runtime reads a table indexed by final recipe ID.
public static class RecipeProjectionExample
{
    public static RecipeProto Configure(RecipeProto recipeProto)
    {
        return recipeProto
            .SetPowerFactor(2)
            .SetOverflowMask(RecipeOverflowMasks.FirstProduct | RecipeOverflowMasks.ThirdProduct);
    }

    public static int ReadBack(RecipeProto recipeProto)
    {
        return recipeProto.GetPowerFactor() + recipeProto.GetOverflowMask();
    }
}
