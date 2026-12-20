using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - 为单个物品的自定义 DescFields 属性键提供名称和数值显示。
//
// Usage:
// - Provide the name and value display for a custom DescFields property key of one item.
public static class ItemPropertyDisplayExample
{
    private const int CustomDamageField = 80;

    public static void Register(ModContext mod, ItemProto item)
    {
        item.DescFields = new[] { CustomDamageField, 1 };
        mod.SetPropertyDisplay(
            item, CustomDamageField,
            () => "伤害".Translate(),
            () => "100 hp");
    }

    public static void RegisterDurability(ModContext mod, int itemId)
    {
        // 只有物品 ID 时使用编号重载。
        // Use the numeric overload when only the item ID is available.
        mod.SetPropertyDisplay(itemId, 81, () => "最大耐久度".Translate(), () => "∞");
    }
}
