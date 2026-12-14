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
        var mod = DspCore.Bind(this, assetsSubdir: "assets");

        var settings = mod.OptionsSection("Quantum", "Quantum Machines");
        speedMultiplier = settings.BindIntRange("SpeedMultiplier", 4, "Assembler speed multiplier", 1, 10);
        speedMultiplier.Changed += value => Logger.LogInfo($"Quantum speed updated to {value}x");

        var tab = mod.AddTab("quantum-tab", zhTitle: "量子机械", enTitle: "Quantum Machines", iconAssetPath: "tab.png");

        mod.Data(data =>
        {
            data.CreateItem("quantum-chip", zh: "量子芯片", en: "Quantum Chip")
                .StackSize(200)
                .Grid(tab, row: 1, index: 1)
                .Icon("chip.png");

            data.CloneBuilding("quantum-assembler", sourceItemId: 2305, zh: "量子制造台", en: "Quantum Assembler")
                .Grid(tab, row: 1, index: 2)
                .BuildBar(category: 3, row: 2, index: 1)
                .Icon("assembler.png")
                .ConfigurePrefab(prefab => prefab.assemblerSpeed = 10000 * speedMultiplier!.Value);

            data.CreateRecipe("make-quantum-chip", ERecipeType.Assemble, timeSpend: 120, zh: "量子芯片", en: "Quantum Chip")
                .Input(1305, 1) // Quantum Chip / vanilla item ID
                .Output("quantum-chip", 1)
                .Grid(tab, row: 1, index: 1)
                .UnlockByTech("quantum-tech");

            data.CreateTech("quantum-tech", zh: "量子工程", en: "Quantum Engineering", hashNeeded: 7200)
                .AsTechnology()
                .LabTech().CostItem(6005, 10)
                .PreTech(1303)
                .VisibleWhen(history => history.TechUnlocked(1303))
                .Position(40f, -15f);

            data.CreateTech("quantum-upgrade", "量子强化", "Quantum Upgrade")
                .AsUpgrade().Published()
                .ItemUnlock().CostItem("quantum-chip", 5)
                .PreTechImplicit("quantum-tech").RequirePreTechsMax()
                .Hidden().PreItem("quantum-chip")
                .Position(40f, -15f);
        });
    }
}
