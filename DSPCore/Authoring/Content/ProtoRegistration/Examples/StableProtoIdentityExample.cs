using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - ProtoStableId 负责把“模组内稳定 key”解析成游戏运行时 int ID。
// - preferredId 只是优先候选；冲突时 DSPCore 会分配其他可用 ID。
// - aliases 用于旧 key 迁移，避免版本升级后丢失原有映射。
//
// Usage:
// - Register stable identities before DSPCore applies proto phases.
// - Keep stable keys machine-readable and independent from localization text.
public static class StableProtoIdentityExample
{
    public static void RegisterBuilding(ModContext mod, string prefabPath, string iconPath, int gridIndex)
    {
        mod.Localization.SetText("example.tower", "zhCN", "观测塔");
        mod.Localization.SetText("example.tower", "enUS", "Observation tower");
        mod.Localization.SetText("example.tower2", "zhCN", "观测塔二型");
        mod.Localization.SetText("example.tower2", "enUS", "Observation tower II");
        mod.Data(data =>
        {
            data.CreateBuilding("tower", prefabPath, 50, iconPath, "tower", gridIndex).Name("example.tower");
            data.CloneBuilding("tower-mk2", "tower").Name("example.tower2");
            data.CreateSignal(new ProtoStableId("tower-ready", 901, new[] { "tower-online" }), iconPath, gridIndex);
            data.RegisterLegacyBuildingModel("tower", "tower", 651, "tower-save-v1");
        });
    }

    public static void Register(ModContext mod, ItemProto itemProto, RecipeProto recipeProto, TabSlot tab)
    {
        mod.Data(data =>
        {
            data.RegisterItem(
                new ProtoStableId("example-machine", 9501, new[] { "example-machine-old" }),
                itemProto.SetGridIndex(tab, row: 1, index: 5),
                purpose: "Declare stable example machine");
            mod.RegisterBuildBarItem(3, itemProto);
        });

        mod.DataUpdates(data =>
        {
            data.RegisterRecipe(
                new ProtoStableId("example-machine-recipe", preferredId: 9502),
                recipeProto.SetGridIndex(tab, row: 1, index: 6),
                purpose: "Declare stable example machine recipe");
        });
    }
}
