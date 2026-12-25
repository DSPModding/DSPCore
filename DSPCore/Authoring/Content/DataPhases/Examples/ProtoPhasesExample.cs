using DSPCore;

namespace ExampleMod;

// 在 Data 中一起提交准备好的原型。后续阶段可以按稳定键查找已初始化的配方。
// Submit prepared protos together in Data. Later phases can look up the initialized recipe by key.
public static class ProtoPhasesExample
{
    public static void Register(ModContext mod, ItemProto itemProto, RecipeProto recipeProto, TutorialProto tutorialProto)
    {
        // 基础物品通常放在 Data 阶段。
        // Base item declarations usually belong in Data.
        mod.Data(data =>
        {
            data.RegisterItem(
                "example-item",
                itemProto.SetGridIndex(tab: TabSlot.Vanilla(1), row: 1, index: 5),
                "Declare the base item");
            mod.RegisterBuildBarItem(3, itemProto);
            data.RegisterRecipe(
                "example-recipe",
                recipeProto.SetGridIndex(tab: TabSlot.Vanilla(1), row: 1, index: 6),
                "Attach recipe after item declarations");
            data.RegisterTutorial(tutorialProto, "Declare the tutorial");
        });

        mod.DataUpdates(data => data.GetRecipe("example-recipe").SetGridIndex(TabSlot.Vanilla(1), 1, 7));
        mod.DataPostLoad(data =>
        {
            var recipe = data.GetRecipe("example-recipe");
            GameEnums.TryGetRecipeType(recipe.ID, out _);
        });
    }
}
