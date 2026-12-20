using System;

namespace DSPCore;

/// <summary>科技节点完成的更新步骤。The completed tech node update step.</summary>
public enum TechNodeUpdate
{
    /// <summary>完整信息。Full information.</summary>
    Info,
    /// <summary>动态布局。Dynamic layout.</summary>
    Layout,
    /// <summary>动态连线。Dynamic connections.</summary>
    Connections
}

/// <summary>
/// 科技原型注册入口。
/// Author-facing tech proto registration entry point.
/// </summary>
public static class Techs
{
    /// <summary>节点信息、布局或连线更新后调用。Runs after node information, layout or connections update.</summary>
    public static void OnNodeUpdate(Action<UITechNode, TechNodeUpdate> callback) =>
        TechPageRuntime.RegisterUpdate(callback ?? throw new ArgumentNullException(nameof(callback)));

    /// <summary>科技解锁通知后接收科技编号、等级及是否直接解锁。Receives the tech ID, level and direct unlock flag after the game reports an unlock.</summary>
    public static void OnUnlocked(Action<int, int, bool> callback) =>
        TechPageRuntime.RegisterUnlock(callback ?? throw new ArgumentNullException(nameof(callback)));

    /// <summary>
    /// 注册一个科技原型并返回原对象。
    /// Registers a tech proto and returns the same object.
    /// </summary>
    /// <param name="proto">科技原型。Tech proto.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    /// <returns>同一个科技原型，便于继续链式调用。The same tech proto for chaining.</returns>
    public static TechProto Register(TechProto proto, string ownerModGuid, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        if (proto == null)
        {
            throw new ArgumentNullException(nameof(proto));
        }

        DspCore.ProtoRegistration.RegisterTech(proto, ownerModGuid, phase, purpose);
        return proto;
    }

    /// <summary>
    /// 注册一个带稳定身份的科技原型并返回原对象。
    /// Registers a tech proto with a stable identity and returns the same object.
    /// </summary>
    /// <param name="proto">科技原型。Tech proto.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="stableId">稳定 Proto 身份。Stable proto identity.</param>
    /// <param name="phase">数据阶段。Data phase.</param>
    /// <param name="purpose">注册目的说明。Registration purpose.</param>
    /// <returns>同一个科技原型，便于继续链式调用。The same tech proto for chaining.</returns>
    public static TechProto Register(TechProto proto, string ownerModGuid, ProtoStableId stableId, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        if (proto == null)
        {
            throw new ArgumentNullException(nameof(proto));
        }

        DspCore.ProtoRegistration.RegisterTech(proto, ownerModGuid, stableId, phase, purpose);
        return proto;
    }

    /// <summary>
    /// 注册一个科技原型。
    /// Registers a tech proto.
    /// </summary>
    public static void Register(object proto, string ownerModGuid, CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        DspCore.ProtoRegistration.RegisterTech(proto, ownerModGuid, phase, purpose);
    }

    /// <summary>
    /// 注册全局科技节点 UI 刷新装饰回调（节点动态刷新、切换科技页或解锁科技时触发）。
    /// Registers a global tech node UI refresh callback invoked on dynamic node updates, page switches, and tech unlocks.
    /// </summary>
    public static void OnNodeRefresh(Action<UITechNode> callback)
    {
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        TechPageRuntime.RegisterGlobalNodeRefresh(callback);
    }

    /// <summary>
    /// 为自定义科技解锁效果键注册生效回调，效果键须不小于 100 以避开原版效果键；其他模组已占用该键时保留先注册者并记录冲突诊断。
    /// Registers an effect callback for a custom tech unlock function key; keys must be at least 100 to stay clear of vanilla keys, and a key owned by another mod keeps the first registration and records a conflict diagnostic.
    /// </summary>
    /// <param name="effectKey">效果键，写入 TechProto.UnlockFunctions。Effect key stored in TechProto.UnlockFunctions.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="callback">科技解锁后以游戏历史、数值和等级调用的回调。Callback invoked with game history, value, and level after the tech unlocks.</param>
    /// <returns>true 表示已登记；false 表示效果键被其他模组占用。True when registered; false when another mod owns the key.</returns>
    public static bool OnUnlockEffect(int effectKey, string ownerModGuid, Action<GameHistoryData, double, int> callback)
    {
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        return ContentPresentationRuntime.RegisterUnlockEffect(effectKey, ownerModGuid, callback, null);
    }

    /// <summary>
    /// 为自定义科技解锁效果键注册科技面板文本，原版文本保留在前，自定义行按 UnlockFunctions 顺序追加到末尾。
    /// Registers the tech panel text for a custom tech unlock function key; vanilla text stays in front and custom lines append in UnlockFunctions order.
    /// </summary>
    /// <param name="effectKey">效果键，写入 TechProto.UnlockFunctions。Effect key stored in TechProto.UnlockFunctions.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="text">按科技原型和效果数值返回一行文本的提供器。Provider returning one line of text from the tech proto and effect value.</param>
    /// <returns>true 表示已登记；false 表示效果键被其他模组占用。True when registered; false when another mod owns the key.</returns>
    public static bool SetUnlockEffectText(int effectKey, string ownerModGuid, Func<TechProto, double, string> text)
    {
        if (text == null) throw new ArgumentNullException(nameof(text));
        return ContentPresentationRuntime.RegisterUnlockEffect(effectKey, ownerModGuid, null, text);
    }
}
