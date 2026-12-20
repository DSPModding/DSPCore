using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - BuildBar 只负责把某个物品绑定到建造栏槽位。
// - 它不创建 ItemProto，也不决定物品属于哪个分页。
// - 物品创建、图标、配方、本地化等功能应先由对应功能块处理，然后把 ItemProto 绑定到快捷栏。
//
// 槽位模型：
// - category：建造栏分类，从 1 开始。
// - row：建造栏行，从 1 开始；row = 1 是原版行，row > 1 是 DSPCore 扩展行。
// - index：按钮位置，从 1 开始。
//
// Usage:
// - Use the builder for a new item or mod.AddToBuildBar for an existing item.
// - Use mod.BindQuickBarWithResult when you only have an item ID.
// - Use SetBuildBarWithResult / BindQuickBarWithResult when you need conflict details.
public static class QuickBarBindingExample
{
    // 在创建物品时声明分类。Declare a category during item creation.
    public static ItemProtoBuilder Configure(ItemProtoBuilder builder) => builder.BuildBar(3);

    // 加载完成前按分类声明。Declare the category before loading finishes.
    public static bool RegisterGrouped(ModContext mod, ItemProto item) =>
        mod.AddToBuildBar(category: 3, item: item);

    public static void RegisterFixedSlots(ModContext mod, ItemProto myItemProto)
    {
        // 布局需要固定坐标时使用槽位接口。
        // Use explicit coordinates for a fixed layout.
        myItemProto.SetBuildBar(category: 3, row: 2, index: 5);

        // 只有物品编号时请求固定槽位。Request a fixed slot by item ID.
        mod.BindQuickBarWithResult(category: 3, row: 2, index: 4, itemId: 9554);

        // 需要知道是否被其他作者默认绑定占用时，读取结构化结果。
        // Read the structured result when you need to know whether another author default occupies the slot.
        BuildBarBindResult result = myItemProto.SetBuildBarWithResult(category: 3, row: 2, index: 6);
        if (result.Status == BuildBarBindStatus.Occupied)
        {
            // 这里可以选择改用其他槽位，或者明确使用 ReplaceExisting 覆盖。
            // Choose another slot here, or explicitly use ReplaceExisting if replacing is intentional.
            myItemProto.SetBuildBarWithResult(
                category: 3,
                row: 2,
                index: 6,
                conflictPolicy: BuildBarConflictPolicy.ReplaceExisting);
        }

        // 需要沿用 BuildIndex 风格时，可从 BuildIndex 拆出 category/index。
        // Use the BuildIndex-style overload when migrating BuildIndex-based code.
        myItemProto.SetBuildBar(buildIndex: myItemProto.BuildIndex, row: 2);

        // 玩家在你的 UI 中重绑槽位时，写入 DSPCore 自有玩家覆盖层。
        // When your UI lets a player rebind a slot, write the DSPCore-owned override layer.
        BuildBar.SetPlayerOverride(category: 3, row: 2, index: 5, itemId: 9555);

        // 清除覆盖后，该槽位会回到作者默认绑定。
        // Clearing the override makes the slot fall back to the author default.
        BuildBar.ClearPlayerOverride(new BuildBarSlot(3, 2, 5));
    }
}
