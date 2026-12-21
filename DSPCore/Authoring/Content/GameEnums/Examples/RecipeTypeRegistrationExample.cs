using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - GameEnums 当前用于声明一组配方属于自定义配方类型。
// - 它不创建 RecipeProto；配方创建应先由 ProtoRegistration 完成。
// - 它负责把已有配方和允许使用这些配方的机器关联起来。
// - 已有 ItemProto 或 item id 时，可以声明或标记 DSPCore 预留物品类型。
//
// Usage:
// - Register after recipe ids and machine item ids are known.
// - Keep RecipeIds and AssemblerItemIds stable across versions when possible.
// - Use mod.RegisterItemType(...) when you need a stable item type descriptor.
// - Use ItemProto.SetCustomItemType() when you only need a direct marker.
public static class RecipeTypeRegistrationExample
{
    public static System.IDisposable RegisterComposite(ModContext mod)
    {
        mod.RegisterRecipeType("casting", "Casting", type =>
        {
            type.RecipeIds = new[] { 9554 };
            type.CustomEnumValue = 9;
        });
        return mod.RegisterRecipeTypeMatcher((ERecipeType)12,
            type => type == ERecipeType.Assemble || (int)type == 9 || (int)type == 10);
    }

    public static void Register(ModContext mod)
    {
        mod.RegisterRecipeType("example.special-smelting", "Special Smelting", type =>
        {
            type.RecipeIds = new[] { 9555, 9556 };
            type.AssemblerItemIds = new[] { 9554 };
        });
        mod.RegisterItemType("example.special-items", "Special Items", type => type.ItemIds = new[] { 9555, 9556 });
    }

    public static void MarkExistingItem(ItemProto itemProto)
    {
        itemProto.SetCustomItemType();
    }

    public static bool TryGetItemType(int itemId, out ItemTypeDescriptor itemType)
    {
        return GameEnums.TryGetItemTypeForItem(itemId, out itemType);
    }
}
