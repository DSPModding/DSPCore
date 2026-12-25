using BepInEx;
using DSPCore;

namespace ExampleMod;

[BepInPlugin("example.precision.core", "Precision Core", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class PrecisionAssemblyExample : BaseUnityPlugin
{
    private void Awake()
    {
        var mod = DspCore.Bind(this);
        Text("precision.plate", "Precision plate", "精密板");
        Text("precision.core", "Control core", "控制核心");
        Text("precision.machine", "Precision assembler", "精密制造台");
        Text("precision.tech", "Precision assembly", "精密装配");
        mod.Data(Register);

        void Text(string key, string en, string zh)
        {
            mod.Localization.SetText(key, "enUS", en);
            mod.Localization.SetText(key, "zhCN", zh);
        }
    }

    private static void Register(ProtoPhaseContext data)
    {
        const int iron = Vanilla.Item.铁块, circuit = Vanilla.Item.电路板, assembler = Vanilla.Item.制造台MkI;
        const int blueMatrix = Vanilla.Item.电磁矩阵, electromagnetism = Vanilla.Tech.电磁学;
        var page = TabSlot.Vanilla(1);
        var plate = data.CreateItem("precision.plate", EItemType.Component, 100,
            data.GetItem(iron).IconPath, "pplate", page.GridIndex(8, 1));
        var core = data.CreateItem("precision.core", EItemType.Component, 100,
            data.GetItem(circuit).IconPath, "pcore", page.GridIndex(8, 2));
        var machine = data.CloneBuilding("precision.machine", assembler)
            .StackSize(50).IconTag("pasm").Grid(page, 8, 3).BuildBar(4);

        var a = data.CreateRecipe("precision.plate", ERecipeType.Assemble, 1, [new(iron, 2)], [new(plate)]);
        var b = data.CreateRecipe("precision.core", ERecipeType.Assemble, 2, [new(plate, 2)], [new(core)]);
        var c = data.CreateRecipe("precision.machine", ERecipeType.Assemble, 3, [new(core, 4)], [new(machine)]);

        data.CreateTech("precision.tech", ResearchCost.Seconds(300, new ItemAmount(blueMatrix, 200)))
            .Page(TechPage.Technology).Icon(data.GetTech(electromagnetism).IconPath).Position(45, -12).PreTech(electromagnetism)
            .UnlockRecipe(a.Id).UnlockRecipe(b.Id).UnlockRecipe(c.Id);
    }
}
