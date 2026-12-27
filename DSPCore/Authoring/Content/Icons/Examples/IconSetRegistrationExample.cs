using DSPCore;

namespace ExampleMod;

public static class IconSetRegistrationExample
{
    public static void SetCargoMaterial(ItemProto item, IconToolNew.IconDesc desc)
    {
        desc.metallic = 0.8f;
        desc.smoothness = 0.5f;
        item.SetCargoIconDesc(desc);
    }

    public static void Register(ModContext mod)
    {
        // 在 Awake 调用 Register，先打开插件旁的资源 DLL。
        var source = mod.Resources.FromAssembly("Example.Icons.dll");

        // 等到 ModifyProtos 再取原版铁矿，赶在图集生成前换图。
        mod.ModifyProtos(data =>
        {
            var item = data.GetItem(1001);
            item.IconPath = source.Path("icons/iron");
        });
    }
}
