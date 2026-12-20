using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>为绑定的模组登记原型数据阶段回调。Registers proto phase callbacks for the bound mod.</summary>
public static class ModDataPhaseExtensions
{
    /// <summary>
    /// 注册 Data 阶段回调。
    /// Registers a Data phase callback.
    /// </summary>
    public static void Data(
        this ModContext mod,
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after = null,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.ProtoRegistration.Data(mod.Guid, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 注册 DataUpdates 阶段回调。
    /// Registers a DataUpdates phase callback.
    /// </summary>
    public static void DataUpdates(
        this ModContext mod,
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after = null,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.ProtoRegistration.DataUpdates(mod.Guid, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 注册 DataFinalFixes 阶段回调。
    /// Registers a DataFinalFixes phase callback.
    /// </summary>
    public static void DataFinalFixes(
        this ModContext mod,
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after = null,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.ProtoRegistration.DataFinalFixes(mod.Guid, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 注册 PostLoad 阶段回调，在模型挂载与全部 LDB 派生缓存重建完成后执行。
    /// Registers a PostLoad phase callback executed after model loading and derived LDB cache rebuilds complete.
    /// </summary>
    public static void DataPostLoad(
        this ModContext mod,
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after = null,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.ProtoRegistration.DataPostLoad(mod.Guid, configure, after, before, priority, purpose);
    }
}
