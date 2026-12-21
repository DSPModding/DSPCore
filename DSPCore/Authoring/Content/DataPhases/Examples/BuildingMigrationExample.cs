using DSPCore;
using UnityEngine;

namespace ExampleMod;

public static class BuildingMigrationExample
{
    public static void Register(ModContext mod, int oldItemId, int oldModelIndex, string prefabPath, string iconPath)
    {
        mod.Data(data =>
        {
            var machine = data.CreateItem(new ProtoStableId("machine", oldItemId)).Name("Factory.Machine")
                .Type(EItemType.Production).StackSize(30).Description("Factory.Description")
                .Icon(iconPath).CargoColors(Color.white, Color.gray).BuildBar(5);
            machine.Proto.DescFields = new[] { 1, 40 };
            data.AddBuildingModel("machine-model", machine.Proto, prefabPath);
            data.RegisterLegacyId(ProtoKind.Item, "machine", oldItemId, "factory-v1");
            data.RegisterLegacyBuildingModel("machine", "machine-model", oldModelIndex, "factory-v1");
        });
    }
}
