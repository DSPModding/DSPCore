using BepInEx;
using DSPCore;

namespace ExampleMod;

[BepInPlugin("com.example.quantum", "Quantum Machines", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class QuantumPlugin : BaseUnityPlugin
{
    private void Awake()
    {
        var mod = DspCore.Bind(this, ModKind.Standard, b => b.Assets("assets"));

        string Name(string key, string zh, string en)
        {
            mod.Resources.Text(key, "zhCN", zh);
            mod.Resources.Text(key, "enUS", en);
            return key;
        }

        var tab = mod.RegisterTab("quantum-tab", Name("quantum.tab", "量子机械", "Quantum Machines"), "tab.png");
        var chip = Name("quantum.chip", "量子芯片", "Quantum Chip");

        mod.Data(data =>
        {
            data.CreateItem("quantum-chip").Name(chip)
                .StackSize(200)
                .Grid(tab, row: 1, index: 1)
                .IconTag("chip").IconFromEmbedded("ExampleMod.Icons.chip.png");

            data.CloneBuilding("quantum-assembler", 2305).Name(Name("quantum.assembler", "量子制造台", "Quantum Assembler"))
                .Grid(tab, row: 1, index: 2)
                .BuildBar(category: 3)
                .Icon("assembler.png")
                .ConfigurePrefab(prefab => prefab.assemblerSpeed = 40000);

            data.CreateRecipe("make-quantum-chip").Name(chip)
                .TimeSeconds(2).Icon("chip.png")
                .RecipeType("quantum-forging", "Quantum Forging", "quantum-assembler")
                .Input(1305) // Quantum Chip / vanilla item ID
                .Output("quantum-chip")
                .Grid(tab, row: 1, index: 1)
                .UnlockByTech("quantum-tech");

            data.CreateTech("quantum-tech").Name(Name("quantum.tech", "量子工程", "Quantum Engineering"))
                .HashNeeded(7200).Matrix(6005, 10)
                .GrantItems(new[] { 1305 }, new[] { 1 })
                .PreTech(1303)
                .VisibleWhen(history => history.TechUnlocked(1303))
                .Position(40f, -15f);

            data.CreateTech("quantum-upgrade").Name(Name("quantum.upgrade", "量子强化", "Quantum Upgrade"))
                .Page(TechPage.Upgrade)
                .LabTech(false).Matrix("quantum-chip", 5)
                .PreTechImplicit("quantum-tech").RequirePreTechsMax()
                .Hidden().PreItem("quantum-chip")
                .Position(40f, -15f);
        });
    }
}
