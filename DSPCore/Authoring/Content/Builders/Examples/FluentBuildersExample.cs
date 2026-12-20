using BepInEx;
using DSPCore;

namespace ExampleMod;

[BepInPlugin("com.example.quantum", "Quantum Machines", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class QuantumPlugin : BaseUnityPlugin
{
    private OptionEntry<int>? speedMultiplier;

    private void Awake()
    {
        var mod = DspCore.Bind(this, ModKind.Standard, assetsSubdir: "assets");

        var settings = mod.OptionsSection("Quantum", "Quantum Machines");
        speedMultiplier = settings.BindIntRange("SpeedMultiplier", 4, "Assembler speed multiplier", 1, 10);
        speedMultiplier.Changed += value => Logger.LogInfo($"Quantum speed updated to {value}x");

        string Name(string key, string zh, string en)
        {
            mod.Text(key, "zhCN", zh);
            mod.Text(key, "enUS", en);
            return key;
        }

        var tab = mod.AddTab("quantum-tab", Name("quantum.tab", "量子机械", "Quantum Machines"), "tab.png");
        var chip = Name("quantum.chip", "量子芯片", "Quantum Chip");

        mod.Data(data =>
        {
            data.CreateItem("quantum-chip", nameKey: chip)
                .StackSize(200)
                .Grid(tab, row: 1, index: 1)
                .Icon("chip.png");

            data.CloneBuilding("quantum-assembler", sourceItemId: 2305, nameKey: Name("quantum.assembler", "量子制造台", "Quantum Assembler"))
                .Grid(tab, row: 1, index: 2)
                .BuildBar(category: 3, row: 2, index: 1)
                .Icon("assembler.png")
                .ConfigurePrefab(prefab => prefab.assemblerSpeed = 10000 * speedMultiplier!.Value);

            data.CreateRecipe("make-quantum-chip", ERecipeType.Assemble, timeSpend: 120, nameKey: chip)
                .Input(1305, 1) // Quantum Chip / vanilla item ID
                .Output("quantum-chip", 1)
                .Grid(tab, row: 1, index: 1)
                .UnlockByTech("quantum-tech");

            data.CreateTech("quantum-tech", nameKey: Name("quantum.tech", "量子工程", "Quantum Engineering"), hashNeeded: 7200)
                .AsTechnology()
                .LabTech().CostItem(6005, 10)
                .PreTech(1303)
                .VisibleWhen(history => history.TechUnlocked(1303))
                .Position(40f, -15f);

            data.CreateTech("quantum-upgrade", Name("quantum.upgrade", "量子强化", "Quantum Upgrade"))
                .AsUpgrade().Published()
                .ItemUnlock().CostItem("quantum-chip", 5)
                .PreTechImplicit("quantum-tech").RequirePreTechsMax()
                .Hidden().PreItem("quantum-chip")
                .Position(40f, -15f);
        });
    }
}
