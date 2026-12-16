namespace DSPCore;

public sealed partial class ModContext
{
    /// <summary>开始配置一次物品选择器调用。Starts configuring an item picker call.</summary>
    /// <returns>物品选择配置对象。Item selection builder.</returns>
    public PickerSelection<ItemProto> PickItem()
    {
        return new PickerSelection<ItemProto>(this, PickerKind.Item);
    }

    /// <summary>开始配置一次配方选择器调用。Starts configuring a recipe picker call.</summary>
    /// <returns>配方选择配置对象。Recipe selection builder.</returns>
    public PickerSelection<RecipeProto> PickRecipe()
    {
        return new PickerSelection<RecipeProto>(this, PickerKind.Recipe);
    }
}
