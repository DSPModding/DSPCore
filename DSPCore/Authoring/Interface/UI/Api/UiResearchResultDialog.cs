using UnityEngine;

namespace DSPCore;

/// <summary>
/// 复用原版研究结果窗口展示模组图文提示的通用弹窗入口。
/// Common entry point that reuses the vanilla research result window to show mod text and image prompts.
/// </summary>
public static partial class Ui
{
    /// <summary>
    /// 用原版研究结果窗口展示正文标题、结论和可选物品图标行。
    /// Shows a body heading, conclusion, and optional item icon row in the vanilla research result window.
    /// </summary>
    /// <param name="heading">正文标题；为空时只显示结论。Body heading; empty shows the conclusion alone.</param>
    /// <param name="conclusion">正文结论。Body conclusion.</param>
    /// <param name="items">可选的物品图标行；图标与物品提示取自这些原型。Optional item icon row; icons and item tooltips come from these protos.</param>
    /// <param name="windowTitle">可选的窗口标题；为空时保留当前标题。Optional window title; empty keeps the current title.</param>
    /// <returns>成功显示时返回 true；游戏界面未就绪时返回 false。Returns true when shown; false when the game UI is not ready.</returns>
    public static bool ShowResearchResult(string heading, string conclusion, ItemProto[]? items = null, string? windowTitle = null) =>
        UiResearchResultDialogRuntime.ShowMessage(heading ?? string.Empty, conclusion ?? string.Empty, items, windowTitle);

    /// <summary>
    /// 用原版研究结果窗口展示单张大图、窗口标题和可选结论。
    /// Shows a single large sprite, a window title, and an optional conclusion in the vanilla research result window.
    /// </summary>
    /// <param name="windowTitle">窗口标题。Window title.</param>
    /// <param name="sprite">显示在图标区中央的大图；为空时不显示图标。Large sprite centered in the icon row; empty hides the icon.</param>
    /// <param name="conclusion">可选的正文结论。Optional body conclusion.</param>
    /// <returns>成功显示时返回 true；游戏界面未就绪时返回 false。Returns true when shown; false when the game UI is not ready.</returns>
    public static bool ShowResearchSprite(string windowTitle, Sprite? sprite, string? conclusion = null) =>
        UiResearchResultDialogRuntime.ShowSprite(windowTitle ?? string.Empty, sprite, conclusion ?? string.Empty);
}
