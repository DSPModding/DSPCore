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

/// <summary>为绑定的模组订阅科技树事件并登记解锁效果。Subscribes to tech tree events and registers unlock effects for the bound mod.</summary>
public static class ModTechExtensions
{
    /// <summary>节点信息、布局或连线更新后调用。Runs after node information, layout or connections update.</summary>
    public static IDisposable OnTechNodeUpdate(this ModContext mod, Action<UITechNode, TechNodeUpdate> callback)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return TechPageRuntime.RegisterUpdate(callback ?? throw new ArgumentNullException(nameof(callback)));
    }

    /// <summary>科技解锁后接收科技编号、等级及是否直接解锁。Receives the tech ID, level and direct unlock flag after the game reports an unlock.</summary>
    public static IDisposable OnTechUnlocked(this ModContext mod, Action<int, int, bool> callback)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return TechPageRuntime.RegisterUnlock(callback ?? throw new ArgumentNullException(nameof(callback)));
    }

    /// <summary>在单个科技的节点装饰回调之后接收全局刷新通知。Receives global refresh notifications after the node's own callbacks.</summary>
    public static IDisposable OnTechNodeRefresh(this ModContext mod, Action<UITechNode> callback)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return TechPageRuntime.RegisterGlobalNodeRefresh(callback ?? throw new ArgumentNullException(nameof(callback)));
    }

    /// <summary>为不小于 100 的效果键登记生效回调或面板文本，其他模组已占用时返回 false。Registers an effect callback or panel text for a key of 100 or higher and returns false if another mod owns it.</summary>
    public static bool RegisterTechUnlockEffect(this ModContext mod, int effectKey,
        Action<GameHistoryData, double, int>? callback = null, Func<TechProto, double, string>? text = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return ContentPresentationRuntime.RegisterUnlockEffect(effectKey, mod.Guid, callback, text);
    }
}
