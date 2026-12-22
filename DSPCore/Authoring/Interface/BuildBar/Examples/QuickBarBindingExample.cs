using DSPCore;

namespace ExampleMod;

public static class QuickBarBindingExample
{
    // 加载结束前按分类声明。Declare grouped placement before loading ends.
    public static bool RegisterGrouped(ModContext mod, ItemProto item) =>
        mod.RegisterBuildBarItem(3, item);

    // 为已有物品请求固定槽位；冲突时保留已有绑定并记录诊断。
    // Request a fixed slot for an existing item; a conflict keeps the existing binding and records a diagnostic.
    public static bool RegisterFixed(ModContext mod, int itemId) =>
        mod.BindBuildBar(new BuildBarSlot(3, 2, 6), itemId);

    // 需要明确覆盖已有作者默认绑定时传入覆盖策略。
    // Pass the replacement policy to explicitly replace an existing author default.
    public static bool ReplaceFixed(ModContext mod, int itemId) =>
        mod.BindBuildBar(new BuildBarSlot(3, 2, 6), itemId, BuildBarConflictPolicy.ReplaceExisting);
}
