using DSPCore;

namespace ExampleMod;

public static class QuickBarBindingExample
{
    // 加载结束前按分类声明。Declare grouped placement before loading ends.
    public static bool RegisterGrouped(ModContext mod, ItemProto item) =>
        mod.RegisterBuildBarItem(3, item);

    // 编号稍后分配时接受延迟绑定。Queue an item whose ID may be assigned later.
    public static bool RegisterPending(ItemProto item) =>
        item.BindBuildBarWhenReady(new BuildBarSlot(3, 2, 5));

    // 对已分配编号的物品检查冲突。Check a fixed slot for a resolved item.
    public static BuildBarBindResult RegisterFixed(ItemProto item) =>
        item.BindBuildBar(new BuildBarSlot(3, 2, 6));
}
