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

/// <summary>订阅科技树事件，释放返回的句柄可退订本次登记。Subscribes to tech tree events until the returned handle is disposed.</summary>
public static class Techs
{
    /// <summary>节点信息、布局或连线更新后调用。Runs after node information, layout or connections update.</summary>
    public static IDisposable OnNodeUpdate(Action<UITechNode, TechNodeUpdate> callback) =>
        TechPageRuntime.RegisterUpdate(callback ?? throw new ArgumentNullException(nameof(callback)));

    /// <summary>科技解锁后接收科技编号、等级及是否直接解锁。Receives the tech ID, level and direct unlock flag after the game reports an unlock.</summary>
    public static IDisposable OnUnlocked(Action<int, int, bool> callback) =>
        TechPageRuntime.RegisterUnlock(callback ?? throw new ArgumentNullException(nameof(callback)));

    /// <summary>在单个科技的节点装饰回调之后接收全局刷新通知。Receives global refresh notifications after the node's own callbacks.</summary>
    public static IDisposable OnNodeRefresh(Action<UITechNode> callback) =>
        TechPageRuntime.RegisterGlobalNodeRefresh(callback ?? throw new ArgumentNullException(nameof(callback)));
}

/// <summary>使用绑定的模组身份登记科技。Registers technologies for the bound mod.</summary>
public static class ModTechExtensions
{
    /// <summary>登记科技并返回原对象。Registers the tech and returns the original object.</summary>
    public static TechProto RegisterTech(this ModContext mod, TechProto proto,
        CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.ProtoRegistration.RegisterTech(proto, mod.Guid, phase, purpose);
        return proto;
    }

    /// <summary>登记带稳定键的科技并返回原对象。Registers the tech with a stable key and returns the original object.</summary>
    public static TechProto RegisterTech(this ModContext mod, TechProto proto, ProtoStableId stableId,
        CoreDataPhase phase = CoreDataPhase.Data, string? purpose = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.ProtoRegistration.RegisterTech(proto, mod.Guid, stableId, phase, purpose);
        return proto;
    }

    /// <summary>
    /// 为自定义科技解锁效果键注册生效回调，效果键须不小于 100 以避开原版效果键；其他模组已占用该键时保留先注册者并记录冲突诊断。
    /// Registers an effect callback for a custom tech unlock function key; keys must be at least 100 to stay clear of vanilla keys, and a key owned by another mod keeps the first registration and records a conflict diagnostic.
    /// </summary>
    /// <param name="mod">已绑定模组。The bound mod.</param>
    /// <param name="effectKey">效果键，写入 TechProto.UnlockFunctions。Effect key stored in TechProto.UnlockFunctions.</param>
    /// <param name="callback">科技解锁后以游戏历史、数值和等级调用的回调。Callback invoked with game history, value, and level after the tech unlocks.</param>
    /// <returns>true 表示已登记；false 表示效果键被其他模组占用。True when registered; false when another mod owns the key.</returns>
    public static bool OnTechUnlockEffect(this ModContext mod, int effectKey, Action<GameHistoryData, double, int> callback)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        return ContentPresentationRuntime.RegisterUnlockEffect(effectKey, mod.Guid, callback, null);
    }

    /// <summary>
    /// 为自定义科技解锁效果键注册科技面板文本，原版文本保留在前，自定义行按 UnlockFunctions 顺序追加到末尾。
    /// Registers the tech panel text for a custom tech unlock function key; vanilla text stays in front and custom lines append in UnlockFunctions order.
    /// </summary>
    /// <param name="mod">已绑定模组。The bound mod.</param>
    /// <param name="effectKey">效果键，写入 TechProto.UnlockFunctions。Effect key stored in TechProto.UnlockFunctions.</param>
    /// <param name="text">按科技原型和效果数值返回一行文本的提供器。Provider returning one line of text from the tech proto and effect value.</param>
    /// <returns>true 表示已登记；false 表示效果键被其他模组占用。True when registered; false when another mod owns the key.</returns>
    public static bool SetTechUnlockEffectText(this ModContext mod, int effectKey, Func<TechProto, double, string> text)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (text == null) throw new ArgumentNullException(nameof(text));
        return ContentPresentationRuntime.RegisterUnlockEffect(effectKey, mod.Guid, null, text);
    }
}
