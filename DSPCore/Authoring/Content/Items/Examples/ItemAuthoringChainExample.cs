using DSPCore;

namespace ExampleMod;

public static class ItemAuthoringChainExample
{
    public static void Register(ModContext mod, ItemProto itemProto, TabSlot tab)
    {
        // 在 Awake 传入准备好的建筑物品和分页，打开插件旁的资源 DLL。
        var source = mod.Resources.FromAssembly("Example.Icons.dll");

        // 等到 CreateProtos 再为物品设置图标、格位和解锁条件，登记后安排建造栏位置。
        mod.CreateProtos(data =>
        {
            itemProto.IconPath = source.Path("icons/example-machine");
            itemProto.SetIconTag("exmach")
                .UnlockAlways()
                .SetProductive()
                .SetGridIndex(tab, row: 1, index: 5);
            data.RegisterItem("machine", itemProto);
            mod.RegisterBuildBarItem(4, itemProto);
        });
    }
}
