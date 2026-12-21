using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

internal sealed class RecipeProcess : IProductionProcess
{
    private const int TicksPerSecond = 60;
    private const int TicksPerMinute = 60 * TicksPerSecond;
    private readonly ERecipeType type;
    private readonly int recipeId;
    private readonly int timeSpend;
    private readonly int powerFactor;
    private readonly bool productive;
    private readonly int inputId, outputId;
    private readonly float fractionProbability;
    private readonly (int Id, int Consumed, int Produced)[] batch;
    private readonly PrefabDesc[] machines;

    internal RecipeProcess(RecipeProto recipe, ERecipeType type, string category, IEnumerable<ItemProto> candidates)
    {
        this.type = type;
        recipeId = recipe.ID;
        timeSpend = recipe.TimeSpend;
        powerFactor = RecipeProjectionRuntime.GetPowerFactor(recipeId);
        productive = recipe.productive;
        inputId = recipe.Items?.FirstOrDefault() ?? 0;
        outputId = recipe.Results?.FirstOrDefault() ?? 0;
        if (type == ERecipeType.Fractionate && recipe.ItemCounts?.FirstOrDefault() > 0 && recipe.ResultCounts?.FirstOrDefault() > 0)
            fractionProbability = recipe.ResultCounts[0] / (float)recipe.ItemCounts[0];
        batch = BuildBatch(recipe);
        ProcessId = "recipe:" + recipeId;
        Category = category;
        DisplayNameKey = recipe.Name;
        IconPath = recipe.IconPath;
        var buildings = candidates.ToArray();
        MachineItemIds = Array.AsReadOnly(Array.ConvertAll(buildings, item => item.ID));
        machines = Array.ConvertAll(buildings, item => item.prefabDesc!);
        Mechanisms = type switch
        {
            ERecipeType.Fractionate => ProductionMechanisms.BeltThroughput | ProductionMechanisms.SelfLooping |
                ProductionMechanisms.ProliferatorSpeed | ProductionMechanisms.UsesStandardProliferator,
            ERecipeType.PhotonStore => ProductionMechanisms.None,
            ERecipeType.Exchange => ProductionMechanisms.ProliferatorSpeed | ProductionMechanisms.UsesStandardProliferator,
            _ => ProductionMechanisms.ProliferatorSpeed | ProductionMechanisms.UsesStandardProliferator |
                (productive ? ProductionMechanisms.ProliferatorExtra : 0) |
                (batch.Any(item => item.Consumed > 0 && item.Produced > 0) ? ProductionMechanisms.SelfLooping : 0)
        };
    }

    public string ProcessId { get; }
    public string OwnerModGuid => DSPCorePlugin.PluginGuid;
    public string Category { get; }
    public string DisplayNameKey { get; }
    public string? IconPath { get; }
    public IReadOnlyList<int> MachineItemIds { get; }
    public ProductionMechanisms Mechanisms { get; }
    public IReadOnlyList<ProductionParameterSpec> Parameters => Array.Empty<ProductionParameterSpec>();

    private static (int Id, int Consumed, int Produced)[] BuildBatch(RecipeProto recipe)
    {
        if (recipe.Items == null || recipe.Results == null || recipe.Items.Length != recipe.ItemCounts?.Length ||
            recipe.Results.Length != recipe.ResultCounts?.Length) return Array.Empty<(int, int, int)>();

        // Combine repeated slots once. Extra cycles contribute only the produced column.
        var counts = new Dictionary<int, (int Consumed, int Produced)>();
        for (var i = 0; i < recipe.Items.Length; i++)
        {
            var id = recipe.Items[i];
            counts.TryGetValue(id, out var current);
            counts[id] = (current.Consumed + recipe.ItemCounts[i], 0);
        }
        for (var i = 0; i < recipe.Results.Length; i++)
        {
            var id = recipe.Results[i];
            counts.TryGetValue(id, out var current);
            counts[id] = (current.Consumed, current.Produced + recipe.ResultCounts[i]);
        }
        return counts.Select(pair => (pair.Key, pair.Value.Consumed, pair.Value.Produced)).ToArray();
    }

    public ProductionRateResult Evaluate(int machineItemId, in ProductionEvalContext context)
    {
        var index = 0;
        while (index < machines.Length && MachineItemIds[index] != machineItemId) index++;
        if (index == machines.Length || outputId <= 0 || context.History?.RecipeUnlocked(recipeId) == false)
            return ProductionRateResult.Unavailable;

        var machine = machines[index];
        switch (type)
        {
            case ERecipeType.Fractionate:
                return Fractionate(machine, context);
            case ERecipeType.Exchange:
                return Exchange(machine, context);
            case ERecipeType.PhotonStore:
                // MaxOutputCurrent_Gamma at full warmup and full reception, without a lens.
                var capacity = (long)(2.5f * 8 * machine.genEnergyPerTick);
                return new ProductionRateResult(Array.Empty<ItemRate>(),
                    new[] { new ItemRate(outputId, (double)capacity * TicksPerMinute / machine.powerProductHeat) }, 0, 0);
            default:
                return Assemble(machine, context);
        }
    }

    private ProductionRateResult Assemble(PrefabDesc machine, in ProductionEvalContext context)
    {
        if (timeSpend <= 0 || batch.Length == 0) return ProductionRateResult.Unavailable;
        var baseSpeed = type == ERecipeType.Research ? machine.labAssembleSpeed : machine.assemblerSpeed;
        var scaledSpeed = baseSpeed * (context.FactorySpeedMultiplier ?? 1);
        if (!(scaledSpeed >= 1) || double.IsInfinity(scaledSpeed)) return ProductionRateResult.Unavailable;
        var speed = scaledSpeed >= int.MaxValue ? int.MaxValue : (int)scaledSpeed;

        // InternalUpdate and InternalUpdateAssemble advance separate integer clocks. Only the main clock spends inputs.
        var spray = Production.ReadBonuses(inputId == 0 ? context with { ProliferatorLevel = 0 } : context, productive);
        var normal = ProgressClock(speed * (1 + spray.Speed));
        var extra = ProgressClock(speed * spray.Extra * 10);
        // Each clock completes at most once per tick. Both stop advancing while either is backed up.
        var period = Math.Max(timeSpend * 100000.0, Math.Max(normal * 10.0, extra));
        var inputs = new List<ItemRate>();
        var outputs = new List<ItemRate>();
        foreach (var item in batch)
        {
            var net = (((double)item.Produced - item.Consumed) * (normal * 10.0) + item.Produced * (double)extra) * TicksPerMinute / period;
            if (net < 0) inputs.Add(new ItemRate(item.Id, -net));
            if (net > 0) outputs.Add(new ItemRate(item.Id, net));
        }
        // Assemblers and labs read the integer table, whereas fractionators use powerTableRatio.
        var ratio = Production.ReadTable(Cargo.powerTable, spray.Level, 0);
        var watts = machine.isAssembler && powerFactor >= 2
            ? RecipeProjectionRuntime.ComputeRequiredEnergy(powerFactor, normal, ratio, machine.workEnergyPerTick) * TicksPerSecond
            : WorkWatts(machine, 1000 + ratio);
        return new ProductionRateResult(inputs, outputs, watts, machine.idleEnergyPerTick * TicksPerSecond);
    }

    private ProductionRateResult Fractionate(PrefabDesc machine, in ProductionEvalContext context)
    {
        if (inputId <= 0 || fractionProbability <= 0 || double.IsNaN(context.BeltItemsPerMinute) || context.BeltItemsPerMinute < 0)
            return ProductionRateResult.Unavailable;

        // A fractionator always uses the input points, independent of the assembler's mode selector.
        var spray = Production.ApplyStandardProliferator(context with { ProliferatorMode = ProliferatorMode.Accelerate });
        var perSecond = Math.Min(30 * 4, context.BeltItemsPerMinute / 60);
        var probability = Math.Min(1, fractionProbability * spray.SpeedMultiplier);
        var converted = perSecond * 60 * probability;
        var power = (1000 + 50 * Math.Max(0, perSecond - 30)) * spray.PowerMultiplier;
        var noFlow = inputId == outputId || converted == 0;
        return new ProductionRateResult(noFlow ? Array.Empty<ItemRate>() : new[] { new ItemRate(inputId, converted) },
            noFlow ? Array.Empty<ItemRate>() : new[] { new ItemRate(outputId, converted) }, WorkWatts(machine, power),
            machine.idleEnergyPerTick * TicksPerSecond) { MaxThroughputPerMinute = perSecond * 60 };
    }

    private ProductionRateResult Exchange(PrefabDesc machine, in ProductionEvalContext context)
    {
        var energy = machine.exchangeEnergyPerTick;
        if (context.ProliferatorLevel > 0 && context.ProliferatorMode != ProliferatorMode.None)
        {
            var bonus = Production.ReadTable(Cargo.accTableMilli, context.ProliferatorLevel, 0);
            energy += (long)(energy * bonus + 0.1);
        }
        var rate = (double)energy * TicksPerMinute / machine.maxExcEnergy;
        return new ProductionRateResult(new[] { new ItemRate(inputId, rate) }, new[] { new ItemRate(outputId, rate) },
            inputId == machine.emptyId ? energy * TicksPerSecond : 0, 0);
    }

    // SetRequiredEnergy performs integer division before conversion to watts.
    private static double WorkWatts(PrefabDesc machine, double perMille) =>
        machine.workEnergyPerTick * (int)(perMille + 0.5) / 1000 * TicksPerSecond;
    // Clamp integer progress clocks so large speed multipliers cannot wrap into reversed flows.
    private static int ProgressClock(double scaled)
    {
        var value = scaled + 0.1;
        if (!(value > 0)) return 0;
        return value >= int.MaxValue ? int.MaxValue : (int)value;
    }
}
