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
        mod.Resources.MountIconDirectory("icons", "Assets/example/icons/");
        mod.DataUpdates(data =>
        {
            var item = data.GetItem(1001);
            if (item != null) item.IconPath = "Assets/example/icons/iron";
        });
    }
}
