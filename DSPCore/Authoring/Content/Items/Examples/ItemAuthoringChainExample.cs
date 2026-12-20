using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - 已经拿到 ItemProto 时，用对象扩展方法完成 GridIndex、图标绑定，再用 mod 注册。
// - BuildBar 仍是独立能力，使用 mod.AddToBuildBar(...)。
//
// Usage:
// - Prepare the ItemProto fields before calling this chain.
// - Register before DSPCore applies proto phases.
public static class ItemAuthoringChainExample
{
    public static void Register(ModContext mod, ItemProto itemProto, TabSlot tab)
    {
        var pack = mod.Resources;

        itemProto
            .SetGridIndex(tab, row: 1, index: 5)
            .BindIcon(pack, "example-machine", "example-machine.png");
        mod.RegisterItem(itemProto, purpose: "Declare example machine");

        mod.AddToBuildBar(3, itemProto);
    }
}
