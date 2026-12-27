using BepInEx;
using DSPCore;

namespace ExampleMod;

[BepInPlugin("example.precision.core", "Precision Core", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class PrecisionAssemblyExample : BaseUnityPlugin
{
    private static ModContext mod = null!;

    private void Awake()
    {
        // 插件加载时，立即绑定模组并登记中英文名称。
        mod = DspCore.Bind(this);
        RegisterTranslations();

        // 这里只登记回调。加载原型时，同一模组的这些回调按登记顺序执行。
        mod.CreateProtos(RegisterItems);
        mod.CreateProtos(RegisterBuildings);
        mod.CreateProtos(RegisterRecipesAndTech);
    }

    private static void RegisterTranslations()
    {
        var loc = mod.Localization;
        loc.Add("precision.plate", en: "Precision plate", zh: "精密板");
        loc.Add("precision.core", en: "Control core", zh: "控制核心");
        loc.Add("precision.machine", en: "Precision assembler", zh: "精密制造台");
        loc.Add("precision.tech", en: "Precision assembly", zh: "精密装配");
    }

    private static void RegisterItems(ProtoPhaseContext data)
    {
        const int iron = Vanilla.Item.铁块, circuit = Vanilla.Item.电路板;
        var page = TabSlot.Vanilla(1);
        // 新增两个组件，借用原版图标。
        data.CreateItem("precision.plate", EItemType.Component, 100,
            data.GetItem(iron).IconPath, "pplate", page.GridIndex(8, 1));
        data.CreateItem("precision.core", EItemType.Component, 100,
            data.GetItem(circuit).IconPath, "pcore", page.GridIndex(8, 2));
    }

    private static void RegisterBuildings(ProtoPhaseContext data)
    {
        // 克隆制造台，沿用原版模型，放到第二个组件右边。
        data.CloneBuilding("precision.machine", Vanilla.Item.制造台MkI)
            .StackSize(50).IconTag("pasm").Grid(TabSlot.Vanilla(1), 8, 3).BuildBar(4);
    }

    private static void RegisterRecipesAndTech(ProtoPhaseContext data)
    {
        const int blueMatrix = Vanilla.Item.电磁矩阵, electromagnetism = Vanilla.Tech.电磁学;

        // 用前两个回调登记的稳定键引用物品，三张配方逐步把铁块加工成精密板、控制核心和新制造台。
        var a = data.CreateRecipe("precision.plate", ERecipeType.Assemble, 1, [new(Vanilla.Item.铁块, 2)], [new("precision.plate")]);
        var b = data.CreateRecipe("precision.core", ERecipeType.Assemble, 2, [new("precision.plate", 2)], [new("precision.core")]);
        var c = data.CreateRecipe("precision.machine", ERecipeType.Assemble, 3, [new("precision.core", 4)], [new("precision.machine")]);

        // 一项科技解锁全部配方。研究耗时 300 秒，消耗 200 个电磁矩阵。
        data.CreateTech("precision.tech", ResearchCost.Seconds(300, new ItemAmount(blueMatrix, 200)))
            .Page(TechPage.Technology).Icon(data.GetTech(electromagnetism).IconPath).Position(45, -12).PreTech(electromagnetism)
            .UnlockRecipe(a.Id).UnlockRecipe(b.Id).UnlockRecipe(c.Id);
    }
}
