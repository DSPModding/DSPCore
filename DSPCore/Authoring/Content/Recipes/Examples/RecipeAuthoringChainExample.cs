using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - 已经拿到 RecipeProto 时，用对象扩展方法完成 GridIndex、图标绑定，再用 mod 注册。
// - 配方通常依赖已声明物品，因此常放在 DataUpdates。
//
// Usage:
// - Prepare the RecipeProto fields before calling this chain.
// - Register before DSPCore applies proto phases.
public static class RecipeAuthoringChainExample
{
    public static void Register(ModContext mod, RecipeProto recipeProto, TabSlot tab)
    {
        var pack = mod.Resources;

        recipeProto
            .SetIconTag("example-recipe")
            .SetProductive(false)
            .SetGridIndex(tab, row: 1, index: 6)
            .BindIcon(pack, "example-recipe", "example-recipe.png");
        mod.RegisterRecipe(recipeProto, CoreDataPhase.DataUpdates, "Attach example recipe");
    }
}
