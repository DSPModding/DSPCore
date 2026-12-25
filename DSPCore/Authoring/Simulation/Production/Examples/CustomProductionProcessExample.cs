using System;
using System.Collections.Generic;
using DSPCore;

namespace ExampleMod;

// Producer mod. Keep the returned handle until the mod unloads.
internal static class CustomProductionProcessExample
{
    internal static IDisposable Register(ModContext mod, int towerId, int inputId, int outputId, int upgradeRecipeId)
    {
        mod.Localization.SetText("demo.tower", "zh-CN", "循环分馏");
        mod.Localization.SetText("demo.tower", "en-US", "Recirculating fractionation");
        mod.Localization.SetText("demo.stages", "zh-CN", "分离级数");
        mod.Localization.SetText("demo.stages", "en-US", "Separation stages");
        mod.Localization.SetText("demo.boost", "zh-CN", "强化分离");
        mod.Localization.SetText("demo.boost", "en-US", "Enhanced separation");
        if (inputId == outputId) throw new ArgumentException("This process requires distinct input and output items.", nameof(outputId));
        var tower = new Tower(mod, towerId, inputId, outputId, upgradeRecipeId);
        return mod.RegisterProductionProcess(tower);
    }

    private sealed class Tower(ModContext mod, int towerId, int inputId, int outputId, int upgradeRecipeId) : ModProductionProcess(mod), IProductionProcess
    {
        private readonly ProductionParameterSpec stages = ProductionParameterSpec.CreateIntRange("stages", "demo.stages", (1, 4), 1);
        private readonly ProductionParameterSpec boost = ProductionParameterSpec.CreateBool("boost", "demo.boost", false,
            getCurrentValue: history => history?.RecipeUnlocked(upgradeRecipeId) == true);

        public string ProcessId => "tower.separation";
        public string Category => "fractionation";
        public string DisplayNameKey => "demo.tower";
        public string? IconPath => null;
        public IReadOnlyList<int> MachineItemIds { get; } = new[] { towerId };
        public ProductionMechanisms Mechanisms => ProductionMechanisms.BeltThroughput | ProductionMechanisms.SelfLooping |
            ProductionMechanisms.ProliferatorSpeed | ProductionMechanisms.UsesStandardProliferator;
        public IReadOnlyList<ProductionParameterSpec> Parameters => new[] { stages, boost };

        public ProductionRateResult Evaluate(int machineItemId, in ProductionEvalContext context)
        {
            if (machineItemId != MachineItemIds[0] || !(context.BeltItemsPerMinute > 0) || double.IsInfinity(context.BeltItemsPerMinute)) return ProductionRateResult.Unavailable;
            var spray = context.ApplyStandardProliferator(productive: false);
            var chance = 0.01 * stages.Resolve(context) * (1 + boost.Resolve(context)) * spray.SpeedMultiplier;
            var throughput = Math.Min(3600, context.BeltItemsPerMinute);
            var converted = throughput * Math.Min(1, chance);
            // Failed attempts recirculate. Only successful attempts need fresh input.
            return new ProductionRateResult(new[] { new ItemRate(inputId, converted) },
                new[] { new ItemRate(outputId, converted) }, 600000 * spray.PowerMultiplier, 12000)
                { MaxThroughputPerMinute = throughput };
        }
    }
}

// Calculator mod. Implement these controls using the calculator's existing UI toolkit.
internal interface IProductionView
{
    bool Toggle(string labelKey, bool value);
    int Slider(string labelKey, int value, int min, int max);
    int Select(string labelKey, int value, IReadOnlyList<ProductionEnumOption> choices);
    void ShowRate(IProductionProcess process, int machineId, ProductionRateResult rate);
}

internal static class ProductionCalculatorExample
{
    internal static void Refresh(IProductionView view, ProductionEvalContext scenario)
    {
        foreach (var process in Production.GetProcesses())
        {
            var overrides = new Dictionary<string, int>();
            var context = scenario with { Parameters = overrides };
            foreach (var spec in process.Parameters)
            {
                var value = spec.Resolve(context);
                overrides[spec.Key] = spec.Kind switch
                {
                    ProductionParameterKind.Bool => view.Toggle(spec.DisplayNameKey, value != 0) ? 1 : 0,
                    ProductionParameterKind.IntRange => view.Slider(spec.DisplayNameKey, value, spec.Min, spec.Max),
                    ProductionParameterKind.Enum => view.Select(spec.DisplayNameKey, value, spec.Options!),
                    _ => value
                };
            }
            foreach (var machine in process.MachineItemIds)
            {
                var rate = process.EvaluateSafe(machine, context);
                if (!rate.IsAvailable) continue;
                view.ShowRate(process, machine, rate);
            }
        }
    }
}
