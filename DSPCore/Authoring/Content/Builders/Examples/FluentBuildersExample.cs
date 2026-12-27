using BepInEx;
using DSPCore;

namespace ExampleMod;

[BepInPlugin("com.example.quantum", "Quantum Machines", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class QuantumPlugin : BaseUnityPlugin
{
    private static ModContext mod = null!;

    private void Awake()
    {
        // Awake 打开插件旁的图标 DLL，立即登记翻译和分页。后续原型也从这个 DLL 取图。
        mod = DspCore.Bind(this);
        var source = mod.Resources.FromAssembly("Example.Icons.dll");

        string Name(string key, string zh, string en)
        {
            mod.Localization.Add(key, en: en, zh: zh);
            return key;
        }

        var tab = mod.RegisterTab("quantum-tab", Name("quantum.tab", "量子机械", "Quantum Machines"), source.Path("icons/tab"));
        var chip = Name("quantum-chip", "量子芯片", "Quantum Chip");

        var forging = mod.RegisterRecipeType("quantum-forging");
        // 等原版基础数据就绪后再创建物品、建筑、配方和科技。
        mod.CreateProtos(RegisterContent);

        void RegisterContent(ProtoPhaseContext data)
        {
            ItemProto part = data.CreateItem(chip, EItemType.Component, 200,
                source.Path("icons/chip"), "chip", tab.GridIndex(1, 1));

            data.CloneBuilding(Name("quantum-assembler", "量子制造台", "Quantum Assembler"), 2305)
                .AssemblerRecipeType(forging)
                .Grid(tab, row: 1, index: 2)
                .BuildBar(category: 3)
                .Icon(source.Path("icons/assembler"))
                .ConfigurePrefab(prefab => prefab.assemblerSpeed = 40000);

            data.CreateRecipe(chip, forging, 2, [new(1305)], [new(part)])
                .Handcraft(false)
                .UnlockByTech("quantum-tech");

            data.CreateTech(Name("quantum-tech", "量子工程", "Quantum Engineering"), ResearchCost.Hash(7200, new ItemAmount(6005, 10)))
                .Icon(source.Path("icons/tech"))
                .GrantItems(new[] { 1305 }, new[] { 1 })
                .PreTech(1303)
                .VisibleWhen(history => history.TechUnlocked(1303))
                .Position(40f, -15f);

            data.CreateTech(Name("quantum-upgrade", "量子强化", "Quantum Upgrade"), ResearchCost.Hash(3600, new ItemAmount(part, 5)))
                .Page(TechPage.Upgrade)
                .LabTech(false)
                .PreTechImplicit("quantum-tech").RequirePreTechsMax()
                .Hidden().PreItem("quantum-chip")
                .Position(40f, -15f);
        }
    }
}
