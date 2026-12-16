namespace DSPCore;

/// <summary>给原版按钮绑定动态提示。Binds dynamic tooltips to vanilla buttons.</summary>
public static class UiTooltipExtensions
{
    /// <summary>
    /// 绑定单个按钮的悬停提示，在绑定和鼠标进入时刷新。重复调用替换该按钮的回调。
    /// Refreshes one button's tooltip on binding and pointer entry. Rebinding replaces its callback.
    /// </summary>
    public static void BindTooltip(this UIButton button, System.Action<UIButton> refresh, bool richTitle = false)
    {
        if (button == null) throw new System.ArgumentNullException(nameof(button));
        if (refresh == null) throw new System.ArgumentNullException(nameof(refresh));
        var binding = button.GetComponent<UiTooltipBinding>() ?? button.gameObject.AddComponent<UiTooltipBinding>();
        binding.Button = button;
        binding.Refresh = refresh;
        binding.RichTitle = richTitle;
        refresh(button);
    }
}
