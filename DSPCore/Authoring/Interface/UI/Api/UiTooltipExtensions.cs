namespace DSPCore;

/// <summary>给原版按钮绑定动态提示。Binds dynamic tooltips to vanilla buttons.</summary>
public static class UiTooltipExtensions
{
    /// <summary>
    /// 绑定单个按钮的悬停提示，在绑定和鼠标进入时刷新；初始刷新先于回调挂载，抛错时保留原有绑定。
    /// Refreshes one button's tooltip on binding and pointer entry; the initial refresh runs before committing the callback, preserving any existing binding when it throws.
    /// </summary>
    public static void BindTooltip(this UIButton button, System.Action<UIButton> refresh, bool richTitle = false)
    {
        if (button == null) throw new System.ArgumentNullException(nameof(button));
        if (refresh == null) throw new System.ArgumentNullException(nameof(refresh));
        refresh(button);
        var binding = button.GetComponent<UiTooltipBinding>() ?? button.gameObject.AddComponent<UiTooltipBinding>();
        binding.Button = button;
        binding.Refresh = refresh;
        binding.RichTitle = richTitle;
    }
}
