using System;

namespace DSPCore;

/// <summary>向共享的游戏悬浮球添加本模组的操作。Adds this mod's actions to the shared in-game HUD menu.</summary>
public static class ModContextHud
{
    /// <summary>登记一个可点击的入口，释放句柄即移除。Registers a clickable entry and removes it when the handle is disposed.</summary>
    /// <param name="mod">已绑定的模组。The bound mod.</param>
    /// <param name="localId">本模组内唯一的本地编号。A local ID unique within this mod.</param>
    /// <param name="titleKey">随语言切换的标题键。The title key to refresh on language changes.</param>
    /// <param name="iconPath">图标资源路径或相对模组资源根的 PNG 路径。An icon resource path or a PNG path relative to the mod's asset root.</param>
    /// <param name="onClick">收起列表后执行的操作。The action to run after collapsing the menu.</param>
    public static IDisposable AddHudEntry(this ModContext mod, string localId, string titleKey, string iconPath, Action onClick)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (onClick == null) throw new ArgumentNullException(nameof(onClick));
        return HudRuntime.Register(mod, ModContext.RequireText(localId, nameof(localId)),
            ModContext.RequireText(titleKey, nameof(titleKey)), ModContext.RequireText(iconPath, nameof(iconPath)), onClick);
    }
}
