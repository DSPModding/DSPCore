using System;

namespace DSPCore;

/// <summary>配置悬浮球入口的图标、顺序和显示条件。Configures an entry's icon, order and visibility in the HUD menu.</summary>
public sealed class HudEntryOptions
{
    internal HudEntryOptions() { }

    /// <summary>指定资源路径或相对模组资源根的 PNG 路径，默认只显示标题。Specifies a resource path or a PNG path relative to the mod's asset root, defaulting to text only.</summary>
    public string? IconPath { get; set; }

    /// <summary>排序值默认是零，先按值升序，再按模组 GUID 和本地编号排序。Sorts by ascending value (default zero), then by mod GUID and local ID.</summary>
    public int Order { get; set; }

    /// <summary>设置逐帧检查的显示条件，默认可见，异常时隐藏此项。Sets a per-frame visibility check that defaults to visible and hides this entry on failure.</summary>
    public Func<bool>? VisibleWhen { get; set; }
}

/// <summary>向共享的游戏悬浮球添加本模组的操作。Adds this mod's actions to the shared in-game HUD menu.</summary>
public static class ModContextHud
{
    /// <summary>登记一个可点击的入口，释放句柄即移除。Registers a clickable entry and removes it when the handle is disposed.</summary>
    /// <param name="mod">已绑定的模组。The bound mod.</param>
    /// <param name="localId">本模组内唯一的本地编号。A local ID unique within this mod.</param>
    /// <param name="titleKey">随语言切换的标题键。The title key to refresh on language changes.</param>
    /// <param name="onClick">收起列表后执行的操作。The action to run after collapsing the menu.</param>
    /// <param name="configure">登记时配置可选项。Configures optional settings at registration.</param>
    public static IDisposable AddHudEntry(this ModContext mod, string localId, string titleKey, Action onClick,
        Action<HudEntryOptions>? configure = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (onClick == null) throw new ArgumentNullException(nameof(onClick));
        localId = ModContext.RequireText(localId, nameof(localId));
        titleKey = ModContext.RequireText(titleKey, nameof(titleKey));
        var options = new HudEntryOptions();
        configure?.Invoke(options);
        if (options.IconPath != null) options.IconPath = ModContext.RequireText(options.IconPath, nameof(options.IconPath));
        return HudRuntime.Register(mod, localId, titleKey, onClick, options);
    }
}
