using DSPCore;

namespace ExampleMod;

public static class RecipeAuthoringChainExample
{
    public static void Register(ModContext mod, RecipeProto recipeProto, TabSlot tab)
    {
        // 本地开发时，在 Awake 调用 Register。用当前资源根下的 PNG 立即设置配方图标。
        var source = mod.Resources.FromDirectory(".");
        recipeProto.IconPath = source.Path("icons/example-recipe");

        recipeProto
            .SetIconTag("exrcp")
            .SetProductive(false)
            .SetGridIndex(tab, row: 1, index: 6);

        // 此处只登记回调。若原料或产物是新物品，请在这条配方之前登记它们。
        mod.CreateProtos(data => data.RegisterRecipe("recipe", recipeProto));
    }
}
