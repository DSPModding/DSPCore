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
        // Awake 先把 DLL 里的图标挂到 JSON 使用的固定路径。
        var source = mod.Resources.FromAssembly("Example.Assets.dll");
        source.Mount("Example.Assets", "Assets/Example/");
        // 当场解析并校验。CreateProtos 新增原型，ModifyProtos 再调整已有原型的布局。
        mod.ImportContent(source, "content.json");
        // 还可以登记一个回调，在 CreateProtos 额外创建不占格位的隐藏物品。
        mod.CreateProtos(data => data.CreateHiddenItem("press-marker", EItemType.Material, 100)
            .Icon("Assets/Example/marker").IconTag("marker"));
    }
}
