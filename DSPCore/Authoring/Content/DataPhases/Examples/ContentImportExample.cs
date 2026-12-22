using DSPCore;

namespace ExampleMod;

// 为同一份内容选择一种来源，在 Awake 绑定后调用一次。
// Choose one source per declaration and call it once after binding in Awake.
public static class ContentImportExample
{
    public static void FromFile(ModContext mod) => mod.ImportContentFile("content.json");

    public static void FromPlugin(ModContext mod) => mod.ImportEmbeddedContent("Example.Assets.content.json");

    public static void FromCompanion(ModContext mod)
    {
        mod.UseResourceAssembly("Example.Assets.dll");
        mod.Resources.MountResourceAssembly("Example.Assets", "Assets/Example/");
        mod.ImportEmbeddedContent("Example.Assets.content.json");
        mod.Data(data => data.CreateHiddenItem("press-marker", EItemType.Material, 100)
            .Icon("Assets/Example/marker").IconTag("marker"));
    }
}
