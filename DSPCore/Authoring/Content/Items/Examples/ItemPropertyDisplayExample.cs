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
    private const string Owner = "com.example.my-mod";
    private const int CustomDamageField = 80;

    public static void Register(ItemProto item)
    {
        item.DescFields = new[] { CustomDamageField, 1 };
        item.SetPropertyDisplay(
            CustomDamageField,
            Owner,
            () => "伤害".Translate(),
            () => "100 hp");

        // 只有物品 ID 时使用静态入口。
        // Use the static entry when only the item ID is available.
        Items.SetPropertyDisplay(item.ID, 81, Owner, () => "最大耐久度".Translate(), () => "∞");
    }
}
