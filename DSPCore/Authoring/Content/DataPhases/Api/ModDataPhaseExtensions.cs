using System;
using System.Linq;
using PhaseAction = DSPCore.ProtoRegistryFacade.ProtoPhaseAction;

namespace DSPCore;

/// <summary>设置单次数据阶段回调的顺序与用途。Configures ordering and purpose for one data phase callback.</summary>
public sealed class DataPhaseOptions
{
    private readonly ProtoRegistryFacade registry;
    private readonly int index;

    internal DataPhaseOptions(ProtoRegistryFacade registry, int index)
    {
        this.registry = registry;
        this.index = index;
    }

    /// <summary>只让本次回调排在对方模组的同阶段回调之后。Runs this callback after the other mod's callbacks in this phase.</summary>
    public DataPhaseOptions After(string otherModGuid) =>
        Update(action => action with { AfterMods = Append(action.AfterMods, otherModGuid) });

    /// <summary>只让本次回调排在对方模组的同阶段回调之前。Runs this callback before the other mod's callbacks in this phase.</summary>
    public DataPhaseOptions Before(string otherModGuid) =>
        Update(action => action with { BeforeMods = Append(action.BeforeMods, otherModGuid) });

    /// <summary>设置本次回调的优先级，就绪时数值小者优先，默认零。Sets this callback's priority, with lower values first among ready callbacks and zero by default.</summary>
    public DataPhaseOptions Priority(int priority) => Update(action => action with { Priority = priority });

    /// <summary>记录本次回调的用途，供诊断使用。Describes this callback for diagnostics.</summary>
    public DataPhaseOptions Purpose(string purpose) => Update(action => action with { Purpose = purpose });

    private DataPhaseOptions Update(Func<PhaseAction, PhaseAction> change)
    {
        registry.UpdatePhaseAction(index, change);
        return this;
    }

    private static string[] Append(string[] existing, string guid)
    {
        if (string.IsNullOrWhiteSpace(guid)) return existing;
        guid = guid.Trim();
        return Array.IndexOf(existing, guid) >= 0 ? existing : existing.Concat(new[] { guid }).ToArray();
    }
}

/// <summary>绑定模组的注册与配置入口。Registers and configures features for a bound mod.</summary>
public static partial class ModExtensions
{
    /// <summary>登记新增原型的回调，在首轮初始化前执行。Registers a callback to create protos before their first initialization.</summary>
    public static DataPhaseOptions CreateProtos(this ModContext mod, Action<ProtoPhaseContext> configure) =>
        Register(mod, CoreDataPhase.Data, configure);

    /// <summary>首轮初始化后修改已有原型。Modifies existing protos after initial preload.</summary>
    public static DataPhaseOptions ModifyProtos(this ModContext mod, Action<ProtoPhaseContext> configure) =>
        Register(mod, CoreDataPhase.DataUpdates, configure);

    /// <summary>重建派生缓存前对已有原型做最终修正。Finalizes existing protos before rebuilding derived caches.</summary>
    public static DataPhaseOptions FinalizeProtos(this ModContext mod, Action<ProtoPhaseContext> configure) =>
        Register(mod, CoreDataPhase.DataFinalFixes, configure);

    /// <summary>在模型加载与派生缓存重建后执行一次只读查询回调。Runs a read-only callback once after model loading and derived cache rebuilds.</summary>
    public static DataPhaseOptions OnProtosLoaded(this ModContext mod, Action<ProtoPhaseContext> configure) =>
        Register(mod, CoreDataPhase.PostLoad, configure);

    private static DataPhaseOptions Register(ModContext mod, CoreDataPhase phase, Action<ProtoPhaseContext> configure)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        var registry = DspCore.ProtoRegistration;
        return new DataPhaseOptions(registry, registry.RegisterPhaseAction(mod.Guid, phase, configure));
    }
}
