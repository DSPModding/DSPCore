using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - 已经拿到 ItemProto 时，用对象扩展方法完成 GridIndex、图标绑定，再在对应阶段注册。
// - BuildBar 仍是独立能力，使用 mod.RegisterBuildBarItem(...)。
//
// Usage:
// - Supply a new building item with a valid model, name, type and stack size.
// - Register before DSPCore applies proto phases.
public static class ItemAuthoringChainExample
{
    public static void Register(ModContext mod, ItemProto itemProto, TabSlot tab)
    {
        mod.Resources.MountIconDirectory("icons", "Assets/ExampleItems/");
        mod.Data(data =>
        {
            itemProto.IconPath = "Assets/ExampleItems/example-machine";
            itemProto.SetIconTag("exmach")
                .UnlockAlways()
                .SetProductive()
                .SetGridIndex(tab, row: 1, index: 5);
            data.RegisterItem("machine", itemProto);
            mod.RegisterBuildBarItem(4, itemProto);
        });
    }
}
