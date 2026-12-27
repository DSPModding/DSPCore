using DSPCore;

namespace ExampleMod;

// 插件 Awake 中调用 Register，传入绑定后的 mod 和准备好的物品、配方、教程对象。
// Awake 只登记回调，DSPCore 在加载时按下面的顺序调用。只需要新增内容时，登记 CreateProtos 即可。
public static class ProtoPhasesExample
{
    public static void Register(ModContext mod, ItemProto itemProto, RecipeProto recipeProto, TutorialProto tutorialProto)
    {
        mod.CreateProtos(RegisterContent);
        // other.mod 是对方模组的 GUID。只让这次修改在对方的同阶段回调之后执行。
        mod.ModifyProtos(ModifyRecipes).After("other.mod");
        mod.FinalizeProtos(ApplyMinimumTime);
        mod.OnProtosLoaded(ReadRecipeType);

        // 1. CreateProtos 原版基础数据就绪后，提交新物品、配方和教程。阶段结束后统一入库并初始化。
        void RegisterContent(ProtoPhaseContext data)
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
        }

        // 2. ModifyProtos 首轮初始化已完成。按稳定键找到刚才的配方，移到第一页第七格。
        void ModifyRecipes(ProtoPhaseContext data)
        {
            data.GetRecipe("example-recipe").SetGridIndex(TabSlot.Vanilla(1), 1, 7);
        }

        // 3. FinalizeProtos 各模组的常规修改结束后做最后修正。这里把制作时间下限设为一秒。
        void ApplyMinimumTime(ProtoPhaseContext data)
        {
            var recipe = data.GetRecipe("example-recipe");
            if (recipe.TimeSpend < 60) recipe.TimeSpend = 60;
        }

        // 4. OnProtosLoaded 关联和缓存已经重建。只读查询最终配方类别，不再改原型。
        void ReadRecipeType(ProtoPhaseContext data)
        {
            var recipe = data.GetRecipe("example-recipe");
            GameEnums.TryGetRecipeType(recipe.ID, out _);
        }
    }
}
