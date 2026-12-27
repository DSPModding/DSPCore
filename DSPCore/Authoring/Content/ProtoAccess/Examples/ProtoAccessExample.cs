using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - 在 ModifyProtos / FinalizeProtos 中读取当前阶段可见的 Proto。
// - 修改前面阶段或其他模组已经声明的物品、配方、科技或教程。
// - 避免每个模组自己猜 LDB 写入时机和缓存重建时机。
//
// Usage:
// - Register the phase callback during plugin startup.
// - Use ModifyProtos for normal cross-mod adjustment.
// - Use FinalizeProtos only for final cleanup before derived caches are rebuilt.
public static class ProtoAccessExample
{
    public static void Register(ModContext mod)
    {
        mod.ModifyProtos(data =>
        {
            var page = TabSlot.Vanilla(1);
            data.GetItem(1001).SetGridIndex(page, 1, 5);
            if (data.TryGetRecipe("other.mod:alloy", out var recipe))
                recipe.SetGridIndex(page, 1, 6);
        });

        mod.FinalizeProtos(data =>
        {
            if (!data.CanMutate)
            {
                return;
            }

            foreach (ItemProto item in data.Items)
            {
                // Keep enumeration adjustments narrow. This example only demonstrates
                // that the view can inspect registered and current LDB items together.
                if (item.ID == 1001)
                {
                    item.Description = "Adjusted during final fixes.";
                }
            }
        });
    }
}
