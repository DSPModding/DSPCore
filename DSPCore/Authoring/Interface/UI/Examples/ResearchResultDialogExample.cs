using DSPCore;
using UnityEngine;

namespace DSPCore.Examples;

/// <summary>
/// 展示如何用原版研究结果窗口弹出模组图文提示。
/// Demonstrates how to show mod text and image prompts with the vanilla research result window.
/// </summary>
public static class ResearchResultDialogExample
{
    /// <summary>悬停时更新提示。Refreshes the tooltip on hover.</summary>
    public static void BindBadge(UIButton badge)
    {
        badge.BindTooltip(button =>
        {
            button.tips.tipTitle = "ExampleMod.RankTitle".Translate();
            button.tips.tipText = "ExampleMod.RankConclusion".Translate();
        }, richTitle: true);
    }

    /// <summary>
    /// 弹出带正文标题、结论和物品图标行的提示。
    /// Shows a prompt with a body heading, conclusion, and item icon row.
    /// </summary>
    public static void ShowUnlockNotice(ItemProto unlockedItem)
    {
        UiResearchResultDialog.Show(
            heading: "ExampleMod.UnlockHeading".Translate(),
            conclusion: "ExampleMod.UnlockConclusion".Translate(),
            items: [unlockedItem],
            windowTitle: "ExampleMod.MessageTitle".Translate());
    }

    /// <summary>
    /// 弹出带窗口标题和单张大图的提示，例如等级或徽章解锁。
    /// Shows a prompt with a window title and one large sprite, such as a rank or badge unlock.
    /// </summary>
    public static void ShowRankBadge(string rankTitle, Sprite badge)
    {
        UiResearchResultDialog.ShowSprite(
            windowTitle: rankTitle,
            sprite: badge,
            conclusion: "ExampleMod.RankConclusion".Translate());
    }
}
