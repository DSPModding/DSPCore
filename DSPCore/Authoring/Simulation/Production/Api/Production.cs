using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>发布和查询单机稳态生产速率。 Publishes and queries steady-state rates per machine.</summary>
public static class Production
{
    /// <summary>读取全局生产数据版本。 Reads the global production data version.</summary>
    public static long Version => DspCore.Production.Version;

    /// <summary>使计算器缓存失效。 Invalidates calculator caches.</summary>
    public static void NotifyProductionChanged(this ModContext mod)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        NotifyChanged();
    }

    internal static void NotifyChanged() => DspCore.Production.NotifyChanged();

    /// <summary>注册提供器，默认每个模组一个，释放返回值可注销。 Registers a provider, one per mod by default, and returns a removal handle.</summary>
    public static IDisposable RegisterProductionProvider(this ModContext mod, IProductionProcessProvider provider, string? providerId = null) =>
        DspCore.Production.RegisterProvider(mod?.Guid ?? throw new ArgumentNullException(nameof(mod)), provider, providerId);

    /// <summary>按模组和过程 ID 注册或替换单个过程。 Registers or replaces a single process by mod and process ID.</summary>
    public static IDisposable RegisterProductionProcess(this ModContext mod, IProductionProcess process)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return DspCore.Production.RegisterProcess(mod.Guid, process);
    }

    /// <summary>从原版 LDB 适配器排除指定建筑物品（可选限定配方类型），释放返回值可恢复。 Excludes a machine item from the vanilla LDB adapter (optionally scoped to one recipe type) and returns a removal handle.</summary>
    public static IDisposable ExcludeVanillaProductionMachine(this ModContext mod, int machineItemId, ERecipeType? recipeType = null) =>
        DspCore.Production.ExcludeVanillaMachine(mod?.Guid ?? throw new ArgumentNullException(nameof(mod)), machineItemId, recipeType);

    /// <summary>获取全部过程快照，可排除 LDB 适配器。 Gets a snapshot of all processes, optionally excluding the LDB adapter.</summary>
    public static IReadOnlyList<IProductionProcess> GetProcesses(bool includeVanilla = true) => DspCore.Production.GetProcesses(includeVanilla);

    /// <summary>安全求值，异常时记录所属模组并返回不可用结果。 Evaluates a process, reporting failures by owner and returning an unavailable result.</summary>
    public static ProductionRateResult EvaluateSafe(this IProductionProcess process, int machineItemId, in ProductionEvalContext context)
    {
        var owner = DSPCorePlugin.PluginGuid;
        try
        {
            owner = process.OwnerModGuid;
            return process.Evaluate(machineItemId, context) ?? throw new InvalidOperationException("Production evaluator returned no result.");
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(owner, ex);
            return ProductionRateResult.Unavailable;
        }
    }

    /// <summary>读取生效的速度、产出和功率倍率，不可增产时改用加速。 Reads active speed, yield and power multipliers, falling back to acceleration for nonproductive recipes.</summary>
    public static (double SpeedMultiplier, double OutputMultiplier, double PowerMultiplier) ApplyStandardProliferator(
        this in ProductionEvalContext context, bool productive = true)
    {
        var (level, speed, extra) = ReadBonuses(context, productive);
        return (1 + speed, 1 + extra, ReadTable(Cargo.powerTableRatio, level, 1.0));
    }

    // Keep raw bonuses for machines that truncate progress before converting it to rates.
    internal static (int Level, double Speed, double Extra) ReadBonuses(in ProductionEvalContext context, bool productive)
    {
        var level = context.ProliferatorMode == ProliferatorMode.None ? 0 : context.ProliferatorLevel;
        return productive && context.ProliferatorMode != ProliferatorMode.Accelerate
            ? (level, 0, ReadTable(Cargo.incTableMilli, level, 0.0))
            : (level, ReadTable(Cargo.accTableMilli, level, 0.0), 0);
    }

    internal static T ReadTable<T>(T[]? table, int level, T fallback)
    {
        if (table == null || table.Length == 0) return fallback;
        var last = Math.Min(table.Length, ProliferatorRegistry.LevelCount) - 1;
        return table[Math.Max(0, Math.Min(last, level))];
    }
}
