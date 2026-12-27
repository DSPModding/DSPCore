using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 提供新标准 Proto 注册入口，并作为旧 LDBTool/CommonAPI API 的内部目标。
/// Provides the new-standard Proto registration entry point and acts as the internal target for legacy LDBTool/CommonAPI APIs.
/// </summary>
internal sealed class ProtoRegistryFacade
{
    private readonly List<ProtoRegistrationEntry> registrations = new();
    private readonly List<ProtoPhaseAction> phaseActions = new();
    private readonly Dictionary<ProtoKind, HashSet<int>> registeredIdsByKind = new();
    private readonly Dictionary<(ProtoKind Kind, string OwnerModGuid, string Key), int> registeredStableIdIndex = new();
    private readonly Dictionary<(string OwnerModGuid, string Key), int> registeredStableIdAnyKindIndex = new();

    internal bool HasModel(int id) => HasRegisteredId(ProtoKind.Model, id);

    internal bool HasRegisteredId(ProtoKind kind, int id) => registeredIdsByKind.TryGetValue(kind, out var ids) && ids.Contains(id);

    // Called under SyncRoot only after the complete legacy group passed Select verification.
    internal void RecordExternal(ProtoRegistrationEntry entry)
    {
        if (!registeredIdsByKind.TryGetValue(entry.Kind, out var ids)) registeredIdsByKind[entry.Kind] = ids = new();
        ids.Add(((Proto)entry.Proto).ID);
        registrations.Add(entry);
    }

    /// <summary>
    /// 注册一个 Data 阶段回调。
    /// Registers a Data phase callback.
    /// </summary>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="configure">阶段回调。Phase callback.</param>
    /// <param name="priority">同阶段执行顺序，数值越小越早。Execution order within the phase; lower runs earlier.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void Data(string ownerModGuid, Action<ProtoPhaseContext> configure, int priority = 0, string? purpose = null)
    {
        RegisterPhaseAction(ownerModGuid, CoreDataPhase.Data, configure, priority, purpose);
    }

    /// <summary>
    /// 注册一个带前后依赖约束的 Data 阶段回调。
    /// Registers a Data phase callback with before/after mod ordering constraints.
    /// </summary>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="configure">阶段回调。Phase callback.</param>
    /// <param name="after">必须先于当前回调执行的模组 GUID 列表。Mod GUIDs that should run before this callback.</param>
    /// <param name="before">必须在当前回调之后执行的模组 GUID 列表。Mod GUIDs that should run after this callback.</param>
    /// <param name="priority">无依赖约束时的排序优先级，数值越小越早。Tie-breaker priority; lower runs earlier.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void Data(
        string ownerModGuid,
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        RegisterPhaseAction(ownerModGuid, CoreDataPhase.Data, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 注册一个 DataUpdates 阶段回调。
    /// Registers a DataUpdates phase callback.
    /// </summary>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="configure">阶段回调。Phase callback.</param>
    /// <param name="priority">同阶段执行顺序，数值越小越早。Execution order within the phase; lower runs earlier.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void DataUpdates(string ownerModGuid, Action<ProtoPhaseContext> configure, int priority = 0, string? purpose = null)
    {
        RegisterPhaseAction(ownerModGuid, CoreDataPhase.DataUpdates, configure, priority, purpose);
    }

    /// <summary>
    /// 注册一个带前后依赖约束的 DataUpdates 阶段回调。
    /// Registers a DataUpdates phase callback with before/after mod ordering constraints.
    /// </summary>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="configure">阶段回调。Phase callback.</param>
    /// <param name="after">必须先于当前回调执行的模组 GUID 列表。Mod GUIDs that should run before this callback.</param>
    /// <param name="before">必须在当前回调之后执行的模组 GUID 列表。Mod GUIDs that should run after this callback.</param>
    /// <param name="priority">无依赖约束时的排序优先级，数值越小越早。Tie-breaker priority; lower runs earlier.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void DataUpdates(
        string ownerModGuid,
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        RegisterPhaseAction(ownerModGuid, CoreDataPhase.DataUpdates, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 注册一个 DataFinalFixes 阶段回调。
    /// Registers a DataFinalFixes phase callback.
    /// </summary>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="configure">阶段回调。Phase callback.</param>
    /// <param name="priority">同阶段执行顺序，数值越小越早。Execution order within the phase; lower runs earlier.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void DataFinalFixes(string ownerModGuid, Action<ProtoPhaseContext> configure, int priority = 0, string? purpose = null)
    {
        RegisterPhaseAction(ownerModGuid, CoreDataPhase.DataFinalFixes, configure, priority, purpose);
    }

    /// <summary>
    /// 注册一个带前后依赖约束的 DataFinalFixes 阶段回调。
    /// Registers a DataFinalFixes phase callback with before/after mod ordering constraints.
    /// </summary>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="configure">阶段回调。Phase callback.</param>
    /// <param name="after">必须先于当前回调执行的模组 GUID 列表。Mod GUIDs that should run before this callback.</param>
    /// <param name="before">必须在当前回调之后执行的模组 GUID 列表。Mod GUIDs that should run after this callback.</param>
    /// <param name="priority">无依赖约束时的排序优先级，数值越小越早。Tie-breaker priority; lower runs earlier.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void DataFinalFixes(
        string ownerModGuid,
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        RegisterPhaseAction(ownerModGuid, CoreDataPhase.DataFinalFixes, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 注册一个 PostLoad 阶段回调，在模型挂载与全部 LDB 派生缓存重建完成后执行。
    /// Registers a PostLoad phase callback executed after model loading and all derived LDB cache rebuilds complete.
    /// </summary>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="configure">阶段回调。Phase callback.</param>
    /// <param name="priority">同阶段执行顺序，数值越小越早。Execution order within the phase; lower runs earlier.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void DataPostLoad(string ownerModGuid, Action<ProtoPhaseContext> configure, int priority = 0, string? purpose = null)
    {
        RegisterPhaseAction(ownerModGuid, CoreDataPhase.PostLoad, configure, priority, purpose);
    }

    /// <summary>
    /// 注册一个带前后依赖约束的 PostLoad 阶段回调，在模型挂载与全部 LDB 派生缓存重建完成后执行。
    /// Registers a PostLoad phase callback with before/after mod ordering constraints, executed after model loading and derived cache rebuilds.
    /// </summary>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="configure">阶段回调。Phase callback.</param>
    /// <param name="after">必须先于当前回调执行的模组 GUID 列表。Mod GUIDs that should run before this callback.</param>
    /// <param name="before">必须在当前回调之后执行的模组 GUID 列表。Mod GUIDs that should run after this callback.</param>
    /// <param name="priority">无依赖约束时的排序优先级，数值越小越早。Tie-breaker priority; lower runs earlier.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void DataPostLoad(
        string ownerModGuid,
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after,
        IEnumerable<string>? before = null,
        int priority = 0,
        string? purpose = null)
    {
        RegisterPhaseAction(ownerModGuid, CoreDataPhase.PostLoad, configure, after, before, priority, purpose);
    }

    /// <summary>
    /// 注册一个指定数据阶段的回调。
    /// Registers a callback for a specific data phase.
    /// </summary>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="configure">阶段回调。Phase callback.</param>
    /// <param name="priority">同阶段执行顺序，数值越小越早。Execution order within the phase; lower runs earlier.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public int RegisterPhaseAction(string ownerModGuid, CoreDataPhase phase, Action<ProtoPhaseContext> configure, int priority = 0, string? purpose = null)
    {
        return RegisterPhaseAction(ownerModGuid, phase, configure, null, null, priority, purpose);
    }

    /// <summary>
    /// 注册一个带前后依赖约束的指定数据阶段回调。
    /// Registers a callback for a specific data phase with before/after mod ordering constraints.
    /// </summary>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="configure">阶段回调。Phase callback.</param>
    /// <param name="after">必须先于当前回调执行的模组 GUID 列表。Mod GUIDs that should run before this callback.</param>
    /// <param name="before">必须在当前回调之后执行的模组 GUID 列表。Mod GUIDs that should run after this callback.</param>
    /// <param name="priority">无依赖约束时的排序优先级，数值越小越早。Tie-breaker priority; lower runs earlier.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public int RegisterPhaseAction(
        string ownerModGuid,
        CoreDataPhase phase,
        Action<ProtoPhaseContext> configure,
        IEnumerable<string>? after,
        IEnumerable<string>? before,
        int priority = 0,
        string? purpose = null)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid))
        {
            throw new ArgumentException("Owner mod GUID is required.", nameof(ownerModGuid));
        }

        ownerModGuid = StableProtoIdRuntime.ValidateOwner(ownerModGuid);
        if (configure == null)
        {
            throw new ArgumentNullException(nameof(configure));
        }

        var normalizedAfter = NormalizeModGuids(after);
        var normalizedBefore = NormalizeModGuids(before);
        lock (StableProtoIdRuntime.SyncRoot)
        {
            ProtoRegistrationRuntime.CheckRegistrationPhase(phase, callback: true, ownerModGuid);
            // The append-only list keeps the registration index stable even when dispatch sorts a snapshot.
            int index = phaseActions.Count;
            phaseActions.Add(new ProtoPhaseAction(ownerModGuid, phase, configure, priority, purpose,
                index, normalizedAfter, normalizedBefore));
            return index;
        }
    }

    internal void UpdatePhaseAction(int index, Func<ProtoPhaseAction, ProtoPhaseAction> change)
    {
        lock (StableProtoIdRuntime.SyncRoot)
        {
            var action = phaseActions[index];
            ProtoRegistrationRuntime.CheckRegistrationPhase(action.Phase, callback: true, action.OwnerModGuid);
            phaseActions[index] = change(action);
        }
    }

    /// <summary>
    /// 尝试把跨模组稳定标识符（modGuid:key）解析为运行时整数 ID。
    /// Tries to resolve a cross-mod stable identifier (modGuid:key) into a runtime integer ID.
    /// </summary>
    /// <param name="kind">原型种类。Proto kind.</param>
    /// <param name="qualifiedKey">跨模组稳定标识符。Cross-mod stable identifier.</param>
    /// <param name="runtimeId">解析出的运行时整数 ID。Resolved runtime integer ID.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    public bool TryResolveId(ProtoKind kind, string qualifiedKey, out int runtimeId)
    {
        if (!ProtoStableId.TryParseQualified(qualifiedKey, out var ownerModGuid, out var stableKey))
        {
            runtimeId = 0;
            return false;
        }

        return TryResolveId(kind, ownerModGuid, stableKey, out runtimeId);
    }

    /// <summary>
    /// 尝试把模组 GUID 和稳定键解析为运行时整数 ID。
    /// Tries to resolve an owner mod GUID and stable key into a runtime integer ID.
    /// </summary>
    /// <param name="kind">原型种类。Proto kind.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="stableKey">稳定键。Stable key.</param>
    /// <param name="runtimeId">解析出的运行时整数 ID。Resolved runtime integer ID.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    public bool TryResolveId(ProtoKind kind, string ownerModGuid, string stableKey, out int runtimeId)
    {
        if (!string.IsNullOrWhiteSpace(ownerModGuid) && !string.IsNullOrWhiteSpace(stableKey))
        {
            var normalizedOwner = ownerModGuid.Trim();
            var normalizedKey = stableKey.Trim();
            lock (StableProtoIdRuntime.SyncRoot)
            {
                bool found = kind == ProtoKind.Unknown
                    ? registeredStableIdAnyKindIndex.TryGetValue((normalizedOwner, normalizedKey), out runtimeId)
                    : registeredStableIdIndex.TryGetValue((kind, normalizedOwner, normalizedKey), out runtimeId);
                if (found) return true;
            }
        }

        return StableProtoIdRuntime.TryResolveId(kind, ownerModGuid, stableKey, out runtimeId);
    }

    /// <summary>
    /// 尝试从运行时整数 ID 反查跨模组稳定标识符（modGuid:key）。
    /// Tries to look up the cross-mod stable identifier (modGuid:key) from a runtime integer ID.
    /// </summary>
    /// <param name="kind">原型种类。Proto kind.</param>
    /// <param name="runtimeId">运行时整数 ID。Runtime integer ID.</param>
    /// <param name="qualifiedKey">反查到的跨模组稳定标识符。Resolved cross-mod stable identifier.</param>
    /// <returns>存在映射时返回 true。Returns true when a mapping exists.</returns>
    public bool TryGetStableKey(ProtoKind kind, int runtimeId, out string qualifiedKey)
    {
        if (StableProtoIdRuntime.TryGetStableKey(kind, runtimeId, out var ownerModGuid, out var stableKey))
        {
            qualifiedKey = ProtoStableId.Qualify(ownerModGuid, stableKey);
            return true;
        }

        qualifiedKey = string.Empty;
        return false;
    }

    /// <summary>
    /// 注册一个原型对象。
    /// Registers a proto object.
    /// </summary>
    /// <param name="protoType">Proto 类型。Proto type.</param>
    /// <param name="proto">Proto 对象。Proto object.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="kind">原型功能类型。Proto feature kind.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void Register(Type protoType, object proto, string ownerModGuid, CoreDataPhase phase = CoreDataPhase.Data, ProtoKind kind = ProtoKind.Unknown, string? purpose = null)
    {
        Register(protoType, proto, ownerModGuid, phase, kind, purpose, null);
    }

    /// <summary>
    /// 注册一个带稳定身份的原型对象。
    /// Registers a proto object with a stable identity.
    /// </summary>
    /// <param name="protoType">Proto 类型。Proto type.</param>
    /// <param name="proto">Proto 对象。Proto object.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="kind">原型功能类型。Proto feature kind.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    /// <param name="stableId">稳定 Proto 身份。Stable proto identity.</param>
    public void Register(
        Type protoType,
        object proto,
        string ownerModGuid,
        CoreDataPhase phase,
        ProtoKind kind,
        string? purpose,
        ProtoStableId? stableId)
    {
        if (protoType == null) throw new ArgumentNullException(nameof(protoType));
        if (proto == null) throw new ArgumentNullException(nameof(proto));
        if (proto is not Proto typedProto || !protoType.IsInstanceOfType(proto))
            throw new ArgumentException($"Expected a proto compatible with {protoType}.", nameof(proto));
        var actualKind = proto switch
        {
            ItemProto => ProtoKind.Item, RecipeProto => ProtoKind.Recipe, TechProto => ProtoKind.Tech,
            TutorialProto => ProtoKind.Tutorial, ModelProto => ProtoKind.Model, SignalProto => ProtoKind.Signal,
            _ => ProtoKind.Unknown
        };
        if (kind == ProtoKind.Unknown) kind = actualKind;
        if (kind != actualKind) throw new ArgumentException($"Expected {actualKind} for {protoType}.", nameof(kind));
        ownerModGuid = StableProtoIdRuntime.ValidateOwner(ownerModGuid);
        if (proto is ModelProto model) ProtoIdSnapshot.CheckBinding(model.PrefabPath ?? string.Empty);

        lock (StableProtoIdRuntime.SyncRoot)
        {
            ProtoRegistrationRuntime.CheckRegistrationPhase(phase, callback: false, ownerModGuid,
                $"{kind} {stableId?.Key ?? typedProto.ID.ToString()}");
            if (!registeredIdsByKind.TryGetValue(kind, out var kindIds)) kindIds = new HashSet<int>();
            if (stableId != null)
            {
                // Resolve checks the entire range against clone descriptors before publishing the mapping.
                typedProto.ID = StableProtoIdRuntime.ResolveForRegistration(kind, ownerModGuid, stableId,
                    typedProto.ID, kindIds, stableId.RangeLength);
                IndexRegisteredStableId(kind, ownerModGuid, stableId, typedProto.ID);
            }
            else if (kind != ProtoKind.Unknown && kindIds.Contains(typedProto.ID))
            {
                var previous = registrations.LastOrDefault(entry => entry.Kind == kind && ((Proto)entry.Proto).ID == typedProto.ID);
                throw new InvalidOperationException($"Duplicate {kind} ID {typedProto.ID} during {phase}: {previous?.OwnerModGuid}/{kind} and {ownerModGuid}/{kind}.");
            }
            else if (kind == ProtoKind.Model && DspCore.Models.Contains(typedProto.ID))
                throw new InvalidOperationException($"Model {typedProto.ID} is already claimed by a clone descriptor.");

            if (typedProto.ID > 0) kindIds.Add(typedProto.ID);
            registeredIdsByKind[kind] = kindIds;
            registrations.Add(new ProtoRegistrationEntry(protoType, proto, ownerModGuid, phase, kind, purpose, stableId));
        }
    }

    private static Type GetProtoType(object proto) => proto?.GetType() ?? throw new ArgumentNullException(nameof(proto));

    private void IndexRegisteredStableId(ProtoKind kind, string ownerModGuid, ProtoStableId stableId, int runtimeId)
    {
        if (runtimeId <= 0)
        {
            return;
        }

        var normalizedOwner = ownerModGuid.Trim();
        var primaryKey = stableId.Key;
        registeredStableIdIndex[(kind, normalizedOwner, primaryKey)] = runtimeId;
        registeredStableIdAnyKindIndex[(normalizedOwner, primaryKey)] = runtimeId;
        foreach (var alias in stableId.Aliases)
        {
            registeredStableIdIndex[(kind, normalizedOwner, alias)] = runtimeId;
            registeredStableIdAnyKindIndex[(normalizedOwner, alias)] = runtimeId;
        }
    }

    /// <summary>
    /// 注册一个物品原型。
    /// Registers an item proto.
    /// </summary>
    /// <param name="proto">物品 Proto 对象。Item proto object.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void RegisterItem(object proto, string ownerModGuid, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        Register(GetProtoType(proto), proto, ownerModGuid, phase, ProtoKind.Item, purpose);
    }

    /// <summary>
    /// 注册一个带稳定身份的物品原型。
    /// Registers an item proto with a stable identity.
    /// </summary>
    /// <param name="proto">物品 Proto 对象。Item proto object.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="stableId">稳定 Proto 身份。Stable proto identity.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void RegisterItem(object proto, string ownerModGuid, ProtoStableId stableId, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        Register(GetProtoType(proto), proto, ownerModGuid, phase, ProtoKind.Item, purpose, stableId ?? throw new ArgumentNullException(nameof(stableId)));
    }

    /// <summary>
    /// 注册一个配方原型。
    /// Registers a recipe proto.
    /// </summary>
    /// <param name="proto">配方 Proto 对象。Recipe proto object.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void RegisterRecipe(object proto, string ownerModGuid, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        Register(GetProtoType(proto), proto, ownerModGuid, phase, ProtoKind.Recipe, purpose);
    }

    /// <summary>
    /// 注册一个带稳定身份的配方原型。
    /// Registers a recipe proto with a stable identity.
    /// </summary>
    /// <param name="proto">配方 Proto 对象。Recipe proto object.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="stableId">稳定 Proto 身份。Stable proto identity.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void RegisterRecipe(object proto, string ownerModGuid, ProtoStableId stableId, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        Register(GetProtoType(proto), proto, ownerModGuid, phase, ProtoKind.Recipe, purpose, stableId ?? throw new ArgumentNullException(nameof(stableId)));
    }

    /// <summary>
    /// 注册一个科技原型。
    /// Registers a tech proto.
    /// </summary>
    /// <param name="proto">科技 Proto 对象。Tech proto object.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void RegisterTech(object proto, string ownerModGuid, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        Register(GetProtoType(proto), proto, ownerModGuid, phase, ProtoKind.Tech, purpose);
    }

    /// <summary>
    /// 注册一个带稳定身份的科技原型。
    /// Registers a tech proto with a stable identity.
    /// </summary>
    /// <param name="proto">科技 Proto 对象。Tech proto object.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="stableId">稳定 Proto 身份。Stable proto identity.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void RegisterTech(object proto, string ownerModGuid, ProtoStableId stableId, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        Register(GetProtoType(proto), proto, ownerModGuid, phase, ProtoKind.Tech, purpose, stableId ?? throw new ArgumentNullException(nameof(stableId)));
    }

    /// <summary>
    /// 注册一个指引或教程原型。
    /// Registers a guide or tutorial proto.
    /// </summary>
    /// <param name="proto">指引或教程 Proto 对象。Guide or tutorial proto object.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void RegisterTutorial(object proto, string ownerModGuid, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        Register(GetProtoType(proto), proto, ownerModGuid, phase, ProtoKind.Tutorial, purpose);
    }

    /// <summary>
    /// 注册一个带稳定身份的指引或教程原型。
    /// Registers a guide or tutorial proto with a stable identity.
    /// </summary>
    /// <param name="proto">指引或教程 Proto 对象。Guide or tutorial proto object.</param>
    /// <param name="ownerModGuid">声明方模组 GUID。Declaring mod GUID.</param>
    /// <param name="stableId">稳定 Proto 身份。Stable proto identity.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    public void RegisterTutorial(object proto, string ownerModGuid, ProtoStableId stableId, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        Register(GetProtoType(proto), proto, ownerModGuid, phase, ProtoKind.Tutorial, purpose, stableId ?? throw new ArgumentNullException(nameof(stableId)));
    }

    /// <summary>
    /// 获取指定阶段的原型注册。
    /// Gets proto registrations for a phase.
    /// </summary>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <returns>原型注册快照。Snapshot of proto registrations.</returns>
    public IReadOnlyList<ProtoRegistrationEntry> GetByPhase(CoreDataPhase phase)
    {
        lock (StableProtoIdRuntime.SyncRoot) return registrations.FindAll(item => item.Phase == phase).ToArray();
    }

    /// <summary>
    /// 获取所有已注册的原型注册项。
    /// Gets all registered proto registration entries.
    /// </summary>
    /// <returns>原型注册项快照。Snapshot of proto registration entries.</returns>
    public IReadOnlyList<ProtoRegistrationEntry> GetAll()
    {
        lock (StableProtoIdRuntime.SyncRoot) return registrations.ToArray();
    }

    internal IReadOnlyList<ProtoPhaseAction> GetActionsByPhase(CoreDataPhase phase)
    {
        List<ProtoPhaseAction> actions;
        lock (StableProtoIdRuntime.SyncRoot) actions = phaseActions.FindAll(item => item.Phase == phase);
        if (actions.Count <= 1)
        {
            return actions.ToArray();
        }

        var hasConstraints = actions.Any(item => item.AfterMods.Length > 0 || item.BeforeMods.Length > 0);
        if (!hasConstraints)
        {
            actions.Sort(CompareActions);
            return actions.ToArray();
        }

        return TopologicalSortActions(actions, phase);
    }

    internal IReadOnlyList<ProtoRegistrationEntry> GetVisibleEntries(CoreDataPhase phase)
    {
        lock (StableProtoIdRuntime.SyncRoot) return registrations.FindAll(item => item.Phase <= phase).ToArray();
    }

    internal void DiscardStaged(HashSet<ProtoRegistrationEntry> rejected)
    {
        if (rejected.Count == 0) return;
        lock (StableProtoIdRuntime.SyncRoot)
        {
            registrations.RemoveAll(rejected.Contains);
            foreach (var entry in rejected) StableProtoIdRuntime.Discard(entry);
            registeredStableIdIndex.Clear();
            registeredStableIdAnyKindIndex.Clear();
            foreach (var ids in registeredIdsByKind.Values) ids.Clear();
            foreach (var entry in registrations)
            {
                if (entry.Proto is not Proto proto || proto.ID <= 0) continue;
                registeredIdsByKind[entry.Kind].Add(proto.ID);
                if (entry.StableId != null) IndexRegisteredStableId(entry.Kind, entry.OwnerModGuid, entry.StableId, proto.ID);
            }
        }
    }

    internal void RetainApplied(CoreDataPhase phase, HashSet<ProtoRegistrationEntry> applied)
    {
        lock (StableProtoIdRuntime.SyncRoot)
        {
            var rejected = new HashSet<ProtoRegistrationEntry>();
            foreach (var entry in registrations)
                if (entry.Phase == phase && !applied.Contains(entry)) rejected.Add(entry);
            DiscardStaged(rejected);
        }
    }

    private static IReadOnlyList<ProtoPhaseAction> TopologicalSortActions(List<ProtoPhaseAction> actions, CoreDataPhase phase)
    {
        var count = actions.Count;
        var indegree = new int[count];
        var edges = new List<int>[count];
        var byMod = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        for (var i = 0; i < count; i++)
        {
            edges[i] = new List<int>();
            var owner = actions[i].OwnerModGuid;
            if (!byMod.TryGetValue(owner, out var indices))
            {
                indices = new List<int>();
                byMod[owner] = indices;
            }

            indices.Add(i);
        }

        for (var i = 0; i < count; i++)
        {
            var action = actions[i];
            foreach (var afterMod in action.AfterMods)
            {
                if (string.Equals(afterMod, action.OwnerModGuid, StringComparison.Ordinal) ||
                    !byMod.TryGetValue(afterMod, out var producers))
                {
                    continue;
                }

                foreach (var producer in producers)
                {
                    if (!edges[producer].Contains(i))
                    {
                        edges[producer].Add(i);
                        indegree[i]++;
                    }
                }
            }

            foreach (var beforeMod in action.BeforeMods)
            {
                if (string.Equals(beforeMod, action.OwnerModGuid, StringComparison.Ordinal) ||
                    !byMod.TryGetValue(beforeMod, out var consumers))
                {
                    continue;
                }

                foreach (var consumer in consumers)
                {
                    if (!edges[i].Contains(consumer))
                    {
                        edges[i].Add(consumer);
                        indegree[consumer]++;
                    }
                }
            }
        }

        var ready = new List<int>();
        for (var i = 0; i < count; i++)
        {
            if (indegree[i] == 0)
            {
                ready.Add(i);
            }
        }

        var ordered = new List<ProtoPhaseAction>(count);
        while (ready.Count > 0)
        {
            ready.Sort((left, right) => CompareActions(actions[left], actions[right]));
            var next = ready[0];
            ready.RemoveAt(0);
            ordered.Add(actions[next]);

            foreach (var dependent in edges[next])
            {
                indegree[dependent]--;
                if (indegree[dependent] == 0)
                {
                    ready.Add(dependent);
                }
            }
        }

        if (ordered.Count < count)
        {
            var remaining = new List<ProtoPhaseAction>();
            var emitted = new HashSet<int>(ordered.Select(item => item.Order));
            for (var i = 0; i < count; i++)
            {
                if (!emitted.Contains(actions[i].Order))
                {
                    remaining.Add(actions[i]);
                }
            }

            remaining.Sort(CompareActions);
            var cycleMods = string.Join(", ", remaining.Select(item => item.OwnerModGuid).Distinct(StringComparer.Ordinal));
            DspCore.Logger?.LogWarning($"Detected circular before/after dependency in {phase} phase actions ({cycleMods}); falling back to priority order for cyclic entries.");
            DspCore.Diagnostics.Warn(
                DSPCorePlugin.PluginGuid,
                "proto.phase.cycle",
                $"Circular before/after ordering constraint detected in {phase} phase actions.",
                cycleMods);
            ordered.AddRange(remaining);
        }

        return ordered.ToArray();
    }

    private static int CompareActions(ProtoPhaseAction left, ProtoPhaseAction right)
    {
        var priorityCompare = left.Priority.CompareTo(right.Priority);
        return priorityCompare != 0 ? priorityCompare : left.Order.CompareTo(right.Order);
    }

    private static string[] NormalizeModGuids(IEnumerable<string>? modGuids)
    {
        if (modGuids == null)
        {
            return Array.Empty<string>();
        }

        return modGuids
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    internal sealed record ProtoPhaseAction(
        string OwnerModGuid,
        CoreDataPhase Phase,
        Action<ProtoPhaseContext> Configure,
        int Priority,
        string? Purpose,
        int Order,
        string[] AfterMods,
        string[] BeforeMods);
}
