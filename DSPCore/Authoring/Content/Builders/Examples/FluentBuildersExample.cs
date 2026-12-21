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
        speedMultiplier.OnChanged(value => Logger.LogInfo($"Quantum speed updated to {value}x"));

        string Name(string key, string zh, string en)
        {
            mod.Resources.Text(key, "zhCN", zh);
            mod.Resources.Text(key, "enUS", en);
            return key;
        }

        var tab = mod.AddTab("quantum-tab", Name("quantum.tab", "量子机械", "Quantum Machines"), "tab.png");
        var chip = Name("quantum.chip", "量子芯片", "Quantum Chip");

        mod.Data(data =>
        {
            data.CreateItem("quantum-chip", nameKey: chip)
                .StackSize(200)
                .Grid(tab, row: 1, index: 1)
                .IconTag("chip").IconFromEmbedded("ExampleMod.Icons.chip.png");

            data.CloneBuilding("quantum-assembler", sourceItemId: 2305, nameKey: Name("quantum.assembler", "量子制造台", "Quantum Assembler"))
                .Grid(tab, row: 1, index: 2)
                .BuildBar(category: 3)
                .Icon("assembler.png")
                .ConfigurePrefab(prefab => prefab.assemblerSpeed = 10000 * speedMultiplier!.Value);

            data.CreateRecipe("make-quantum-chip", ERecipeType.Assemble, nameKey: chip)
                .TimeSeconds(2).ShowAsExplicit().Icon(mod.Resources, "chip.png")
                .RecipeType("quantum-forging", "Quantum Forging", "quantum-assembler")
                .Input(1305, 1) // Quantum Chip / vanilla item ID
                .Output("quantum-chip", 1)
                .Grid(tab, row: 1, index: 1)
                .UnlockByTech("quantum-tech");

            data.CreateTech("quantum-tech", nameKey: Name("quantum.tech", "量子工程", "Quantum Engineering"), hashNeeded: 7200)
                .AsTechnology()
                .LabTech().Matrix(6005, 10)
                .GrantItems(new[] { 1305 }, new[] { 1 })
                .PreTech(1303)
                .VisibleWhen(history => history.TechUnlocked(1303))
                .Position(40f, -15f);

            data.CreateTech("quantum-upgrade", Name("quantum.upgrade", "量子强化", "Quantum Upgrade"))
                .AsUpgrade().Published()
                .ItemUnlock().Matrix("quantum-chip", 5)
                .PreTechImplicit("quantum-tech").RequirePreTechsMax()
                .Hidden().PreItem("quantum-chip")
                .Position(40f, -15f);
        });
    }
}
