using DSPCore;
using UnityEngine;

namespace ExampleMod;

public static class FixedBuildingExample
{
    // 使用已发布物品的编号和已登记的翻译键。Use the published item ID and existing translation keys.
    public static void Register(int itemId, int modelId, string prefabPath, string iconPath, int gridIndex)
    {
        Protos.Data("com.example.factory", data =>
        {
            var machine = data.AddItem(itemId, "Factory.Machine", "Factory.Description", iconPath,
                gridIndex, 30, EItemType.Production, Color.white, Color.gray);
            data.AddBuildingModel(machine, modelId, prefabPath, new[] { 1, 40 });
            machine.SetBuildBar(category: 5, row: 2, index: 1);
        });
    }
}
