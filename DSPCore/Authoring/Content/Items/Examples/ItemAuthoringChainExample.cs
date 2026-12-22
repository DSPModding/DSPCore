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
// - Prepare the ItemProto fields before calling this chain.
// - Register before DSPCore applies proto phases.
public static class ItemAuthoringChainExample
{
    public static void Register(ModContext mod, ItemProto itemProto, TabSlot tab)
    {
        mod.Resources.MountIconDirectory("icons", "Assets/ExampleItems/");
        itemProto.IconPath = "Assets/ExampleItems/example-machine";

        itemProto
            .SetGridIndex(tab, row: 1, index: 5);
        mod.Data(data => data.RegisterItem("machine", itemProto));

        mod.RegisterBuildBarItem(3, itemProto);
    }
}
