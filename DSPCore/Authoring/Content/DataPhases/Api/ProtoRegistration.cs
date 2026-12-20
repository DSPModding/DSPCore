using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者侧原型注册入口。
/// Author-facing proto registration entry point.
/// </summary>
public static class ProtoRegistration
{
    /// <summary>
    /// 注册一个 Data 阶段回调。
    /// Registers a Data phase callback.
    /// </summary>
    public static void Data(string ownerModGuid, Action<ProtoPhaseContext> configure, int priority = 0, string? purpose = null)
    {
        DspCore.ProtoRegistration.Data(ownerModGuid, configure, priority, purpose);
    }

    /// <summary>
    /// 注册一个带前后依赖约束的 Data 阶段回调。
    /// Registers a Data phase callback with before/after mod ordering constraints.
    /// </summary>
    public static void Data(
        string ownerModGuid,
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        DspCore.ProtoRegistration.Data(ownerModGuid, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 注册一个 DataUpdates 阶段回调。
    /// Registers a DataUpdates phase callback.
    /// </summary>
    public static void DataUpdates(string ownerModGuid, Action<ProtoPhaseContext> configure, int priority = 0, string? purpose = null)
    {
        DspCore.ProtoRegistration.DataUpdates(ownerModGuid, configure, priority, purpose);
    }

    /// <summary>
    /// 注册一个带前后依赖约束的 DataUpdates 阶段回调。
    /// Registers a DataUpdates phase callback with before/after mod ordering constraints.
    /// </summary>
    public static void DataUpdates(
        string ownerModGuid,
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        DspCore.ProtoRegistration.DataUpdates(ownerModGuid, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 注册一个 DataFinalFixes 阶段回调。
    /// Registers a DataFinalFixes phase callback.
    /// </summary>
    public static void DataFinalFixes(string ownerModGuid, Action<ProtoPhaseContext> configure, int priority = 0, string? purpose = null)
    {
        DspCore.ProtoRegistration.DataFinalFixes(ownerModGuid, configure, priority, purpose);
    }

    /// <summary>
    /// 注册一个带前后依赖约束的 DataFinalFixes 阶段回调。
    /// Registers a DataFinalFixes phase callback with before/after mod ordering constraints.
    /// </summary>
    public static void DataFinalFixes(
        string ownerModGuid,
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        DspCore.ProtoRegistration.DataFinalFixes(ownerModGuid, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 注册一个 PostLoad 阶段回调，在模型挂载与全部 LDB 派生缓存重建完成后执行。
    /// Registers a PostLoad phase callback executed after model loading and derived LDB cache rebuilds.
    /// </summary>
    public static void DataPostLoad(string ownerModGuid, Action<ProtoPhaseContext> configure, int priority = 0, string? purpose = null)
    {
        DspCore.ProtoRegistration.DataPostLoad(ownerModGuid, configure, priority, purpose);
    }

    /// <summary>
    /// 注册一个带前后依赖约束的 PostLoad 阶段回调，在模型挂载与全部 LDB 派生缓存重建完成后执行。
    /// Registers a PostLoad phase callback with before/after mod ordering constraints, executed after model loading and derived cache rebuilds.
    /// </summary>
    public static void DataPostLoad(
        string ownerModGuid,
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        DspCore.ProtoRegistration.DataPostLoad(ownerModGuid, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 重新预加载未被 DSPCore 注册的原版原型，便于原地修改原版数据后统一刷新派生字段。
    /// Re-preloads vanilla protos not registered through DSPCore so in-place vanilla mutations refresh derived fields cleanly.
    /// </summary>
    public static void RefreshVanillaProtos()
    {
        ProtoRegistrationRuntime.RefreshVanillaProtos();
    }

    /// <summary>
    /// 尝试把跨模组稳定标识符（modGuid:key）解析为运行时整数 ID。
    /// Tries to resolve a cross-mod stable identifier (modGuid:key) into a runtime integer ID.
    /// </summary>
    public static bool TryResolveId(ProtoKind kind, string qualifiedKey, out int runtimeId)
    {
        return DspCore.ProtoRegistration.TryResolveId(kind, qualifiedKey, out runtimeId);
    }

    /// <summary>
    /// 尝试把跨模组稳定标识符解析为物品运行时整数 ID。
    /// Tries to resolve a cross-mod stable identifier into a runtime item ID.
    /// </summary>
    public static bool TryResolveItemId(string qualifiedKey, out int itemId)
    {
        return DspCore.ProtoRegistration.TryResolveId(ProtoKind.Item, qualifiedKey, out itemId);
    }

    /// <summary>
    /// 尝试把跨模组稳定标识符解析为配方运行时整数 ID。
    /// Tries to resolve a cross-mod stable identifier into a runtime recipe ID.
    /// </summary>
    public static bool TryResolveRecipeId(string qualifiedKey, out int recipeId)
    {
        return DspCore.ProtoRegistration.TryResolveId(ProtoKind.Recipe, qualifiedKey, out recipeId);
    }

    /// <summary>
    /// 尝试把跨模组稳定标识符解析为科技运行时整数 ID。
    /// Tries to resolve a cross-mod stable identifier into a runtime tech ID.
    /// </summary>
    public static bool TryResolveTechId(string qualifiedKey, out int techId)
    {
        return DspCore.ProtoRegistration.TryResolveId(ProtoKind.Tech, qualifiedKey, out techId);
    }

    /// <summary>
    /// 尝试从运行时整数 ID 反查跨模组稳定标识符（modGuid:key）。
    /// Tries to look up the cross-mod stable identifier (modGuid:key) from a runtime integer ID.
    /// </summary>
    public static bool TryGetStableKey(ProtoKind kind, int runtimeId, out string qualifiedKey)
    {
        return DspCore.ProtoRegistration.TryGetStableKey(kind, runtimeId, out qualifiedKey);
    }

    /// <summary>
    /// 注册一个指定数据阶段的回调。
    /// Registers a callback for a specific data phase.
    /// </summary>
    public static void RegisterPhaseAction(string ownerModGuid, CoreDataPhase phase, Action<ProtoPhaseContext> configure, int priority = 0, string? purpose = null)
    {
        DspCore.ProtoRegistration.RegisterPhaseAction(ownerModGuid, phase, configure, priority, purpose);
    }

    /// <summary>
    /// 从分页槽位、行和格子编号生成物品或配方 GridIndex。
    /// Creates an item or recipe GridIndex from a tab slot, row, and index.
    /// </summary>
    public static int GetGridIndex(TabSlot tab, int row, int index)
    {
        return GridIndexes.From(tab, row, index);
    }

    /// <summary>
    /// 从游戏分类编号、行和格子编号生成物品或配方 GridIndex。
    /// Creates an item or recipe GridIndex from a game category value, row, and index.
    /// </summary>
    public static int GetGridIndex(int tab, int row, int index)
    {
        return GridIndexes.From(tab, row, index);
    }

    /// <summary>
    /// 注册一个原型对象。
    /// Registers a proto object.
    /// </summary>
    public static void Register(Type protoType, object proto, string ownerModGuid, CoreDataPhase phase = CoreDataPhase.Data, ProtoKind kind = ProtoKind.Unknown, string? purpose = null)
    {
        DspCore.ProtoRegistration.Register(protoType, proto, ownerModGuid, phase, kind, purpose);
    }

    /// <summary>
    /// 注册一个物品原型。
    /// Registers an item proto.
    /// </summary>
    public static void RegisterItem(object proto, string ownerModGuid, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        DspCore.ProtoRegistration.RegisterItem(proto, ownerModGuid, phase, purpose);
    }

    /// <summary>
    /// 注册一个带稳定身份的物品原型。
    /// Registers an item proto with a stable identity.
    /// </summary>
    public static void RegisterItem(object proto, string ownerModGuid, ProtoStableId stableId, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        DspCore.ProtoRegistration.RegisterItem(proto, ownerModGuid, stableId, phase, purpose);
    }

    /// <summary>
    /// 注册一个配方原型。
    /// Registers a recipe proto.
    /// </summary>
    public static void RegisterRecipe(object proto, string ownerModGuid, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        DspCore.ProtoRegistration.RegisterRecipe(proto, ownerModGuid, phase, purpose);
    }

    /// <summary>
    /// 注册一个带稳定身份的配方原型。
    /// Registers a recipe proto with a stable identity.
    /// </summary>
    public static void RegisterRecipe(object proto, string ownerModGuid, ProtoStableId stableId, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        DspCore.ProtoRegistration.RegisterRecipe(proto, ownerModGuid, stableId, phase, purpose);
    }

    /// <summary>
    /// 注册一个科技原型。
    /// Registers a tech proto.
    /// </summary>
    public static void RegisterTech(object proto, string ownerModGuid, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        DspCore.ProtoRegistration.RegisterTech(proto, ownerModGuid, phase, purpose);
    }

    /// <summary>
    /// 注册一个带稳定身份的科技原型。
    /// Registers a tech proto with a stable identity.
    /// </summary>
    public static void RegisterTech(object proto, string ownerModGuid, ProtoStableId stableId, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        DspCore.ProtoRegistration.RegisterTech(proto, ownerModGuid, stableId, phase, purpose);
    }

    /// <summary>
    /// 注册一个指引或教程原型。
    /// Registers a guide or tutorial proto.
    /// </summary>
    public static void RegisterTutorial(object proto, string ownerModGuid, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        DspCore.ProtoRegistration.RegisterTutorial(proto, ownerModGuid, phase, purpose);
    }

    /// <summary>
    /// 注册一个带稳定身份的指引或教程原型。
    /// Registers a guide or tutorial proto with a stable identity.
    /// </summary>
    public static void RegisterTutorial(object proto, string ownerModGuid, ProtoStableId stableId, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        DspCore.ProtoRegistration.RegisterTutorial(proto, ownerModGuid, stableId, phase, purpose);
    }

    /// <summary>
    /// 旧 PreAdd 兼容入口，后续可能无法等价映射到 DSPCore 新阶段。
    /// Legacy PreAdd bridge; it may not map exactly to DSPCore's new phases later.
    /// </summary>
    [Obsolete("Use Register(..., CoreDataPhase.Data, ...) or a typed RegisterItem/RegisterRecipe/RegisterTech method instead.")]
    public static void RegisterPreload(Type protoType, object proto, string ownerModGuid)
    {
        DspCore.ProtoRegistration.RegisterPreload(protoType, proto, ownerModGuid);
    }

    /// <summary>
    /// 旧 PostAdd 兼容入口，后续可能无法等价映射到 DSPCore 新阶段。
    /// Legacy PostAdd bridge; it may not map exactly to DSPCore's new phases later.
    /// </summary>
    [Obsolete("Use Register(..., CoreDataPhase.DataFinalFixes, ...) or a typed RegisterItem/RegisterRecipe/RegisterTech method instead.")]
    public static void RegisterPostload(Type protoType, object proto, string ownerModGuid)
    {
        DspCore.ProtoRegistration.RegisterPostload(protoType, proto, ownerModGuid);
    }

    /// <summary>
    /// 获取指定阶段的原型注册。
    /// Gets proto registrations for a phase.
    /// </summary>
    public static IReadOnlyList<ProtoRegistrationEntry> GetByPhase(CoreDataPhase phase)
    {
        return DspCore.ProtoRegistration.GetByPhase(phase);
    }

    /// <summary>
    /// 获取所有已注册的原型注册项。
    /// Gets all registered proto registration entries.
    /// </summary>
    public static IReadOnlyList<ProtoRegistrationEntry> GetAll()
    {
        return DspCore.ProtoRegistration.GetAll();
    }

    /// <summary>按指定类型为已绑定模组注册原型。Registers a proto of the specified type for the bound mod.</summary>
    public static void RegisterProto(this ModContext mod, Type protoType, object proto,
        CoreDataPhase phase = CoreDataPhase.Data, ProtoKind kind = ProtoKind.Unknown, string? purpose = null) =>
        Register(protoType, proto, (mod ?? throw new ArgumentNullException(nameof(mod))).Guid, phase, kind, purpose);
}
