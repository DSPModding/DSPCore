using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - Tabs 声明一个作者可见页面，并返回该页面的 TabSlot。
// - GridIndex 是 ItemProto / RecipeProto 自己的格子字段。
// - DSPCore 运行时负责把 TabSlot 和 GridIndex 投射到支持的界面，例如物品选择器、配方选择器、制造器页面、信号选择器和标签图标选择器。
// - DSPCore 不按第三方插件 GUID 跳过原版 signal/tag picker 注入；
//   真正自建且不复用原版 picker 的第三方界面需要专门适配。
//
// Usage:
// - Register once during startup.
// - Use a stable Id so saved UI state and compatibility reports can identify this tab.
// - Use the returned TabSlot when assigning ItemProto.GridIndex or RecipeProto.GridIndex.
public static class TabRegistrationExample
{
    public static void Register(ModContext mod, ItemProto itemProto, RecipeProto recipeProto)
    {
        mod.CreateProtos(data =>
        {
            var machinesTab = mod.RegisterTab(
                id: "example-machines",
                titleKey: "Example Machines",
                iconPath: data.GetTech(Vanilla.Tech.重氢分馏).IconPath);

            // GridIndex 是物品/配方自己的游戏原生格子字段。
            // GridIndex is the native game cell field on items and recipes.
            itemProto.GridIndex = machinesTab.GridIndex(row: 1, index: 5);
            recipeProto.GridIndex = machinesTab.GridIndex(row: 1, index: 5);
        });
    }
}
