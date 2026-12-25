using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>设置单次数据阶段回调的顺序与用途。Configures ordering and purpose for one data phase callback.</summary>
public sealed class DataPhaseOptions
{
    internal DataPhaseOptions() { }
    internal List<string> AfterMods { get; } = new();
    internal List<string> BeforeMods { get; } = new();

    /// <summary>在指定模组之后执行。Runs after the specified mods.</summary>
    public DataPhaseOptions After(params string[] modGuids)
    {
        AfterMods.AddRange(modGuids);
        return this;
    }

    /// <summary>在指定模组之前执行。Runs before the specified mods.</summary>
    public DataPhaseOptions Before(params string[] modGuids)
    {
        BeforeMods.AddRange(modGuids);
        return this;
    }

    /// <summary>可执行回调中数值小者优先，默认为零。Lower values run first among ready callbacks and default to zero.</summary>
    public int Priority { get; set; }

    /// <summary>记录本次回调的用途。Describes the purpose of this callback.</summary>
    public string? Purpose { get; set; }
}

/// <summary>绑定模组的注册与配置入口。Registers and configures features for a bound mod.</summary>
public static partial class ModExtensions
{
    /// <summary>获取原型视图。只有调度前的 Data 视图允许即时登记。Gets a proto view. Only a startup Data view permits immediate registration.</summary>
    public static ProtoPhaseContext GetData(this ModContext mod, CoreDataPhase phase = CoreDataPhase.Data)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (phase is < CoreDataPhase.Data or > CoreDataPhase.PostLoad) throw new ArgumentOutOfRangeException(nameof(phase));
        return new ProtoPhaseContext(mod.Guid, phase, DspCore.ProtoRegistration);
    }

    /// <summary>注册初始数据声明回调。Registers an initial data declaration callback.</summary>
    public static void Data(this ModContext mod, Action<ProtoPhaseContext> configure, Action<DataPhaseOptions>? options = null) =>
        Register(mod, CoreDataPhase.Data, configure, options);

    /// <summary>注册跨模组数据更新回调。Registers a cross-mod data update callback.</summary>
    public static void DataUpdates(this ModContext mod, Action<ProtoPhaseContext> configure, Action<DataPhaseOptions>? options = null) =>
        Register(mod, CoreDataPhase.DataUpdates, configure, options);

    /// <summary>注册最终数据修正回调。Registers a final data adjustment callback.</summary>
    public static void DataFinalFixes(this ModContext mod, Action<ProtoPhaseContext> configure, Action<DataPhaseOptions>? options = null) =>
        Register(mod, CoreDataPhase.DataFinalFixes, configure, options);

    /// <summary>在模型加载与派生缓存重建后执行。Runs after model loading and derived cache rebuilds.</summary>
    public static void DataPostLoad(this ModContext mod, Action<ProtoPhaseContext> configure, Action<DataPhaseOptions>? options = null) =>
        Register(mod, CoreDataPhase.PostLoad, configure, options);

    private static void Register(ModContext mod, CoreDataPhase phase, Action<ProtoPhaseContext> configure, Action<DataPhaseOptions>? options)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (configure == null) throw new ArgumentNullException(nameof(configure));
        if (options == null)
        {
            DspCore.ProtoRegistration.RegisterPhaseAction(mod.Guid, phase, configure);
            return;
        }

        var settings = new DataPhaseOptions();
        options(settings);
        DspCore.ProtoRegistration.RegisterPhaseAction(mod.Guid, phase, configure, settings.AfterMods, settings.BeforeMods,
            settings.Priority, settings.Purpose);
    }
}
