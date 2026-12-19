using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

/// <summary>
/// 直接驱动原版研究结果弹窗实例的运行时桥接，并负责恢复被覆盖的原版标题。
/// Runtime bridge that drives the vanilla research result window instance directly and restores the overridden vanilla title.
/// </summary>
internal static class UiResearchResultDialogRuntime
{
    private const string TitleTextPath = "content/title-text";
    private const float IconSpacing = 90f;
    private const float IconRowHeight = 90f;
    private const float WindowWidth = 400f;
    private const float BottomPadding = 110f;
    private const float LineGap = 5f;

    private static readonly AccessTools.FieldRef<UIResearchResultWindow, int> TechId = AccessTools.FieldRefAccess<UIResearchResultWindow, int>("techId");
    private static readonly FieldInfo? WindowHeightField = AccessTools.Field(typeof(UIResearchResultWindow), "windowHeight");

    private static UIResearchResultWindow? titleWindow;
    private static Text? titleText;
    private static bool titleOverridden;
    private static Localizer? suspendedLocalizer;
    private static string originalTitle = string.Empty;
    private static string currentWindowTitle = string.Empty;
    private static int titleLanguageId = int.MinValue;
    private static int titleRevision = -1;
    private static UIResearchResultWindow? textWindow;
    private static string currentHeading = string.Empty;
    private static string currentConclusion = string.Empty;
    private static bool currentHasIconRow;
    private static int textLanguageId = int.MinValue;
    private static int textRevision = -1;

    internal static bool ShowMessage(string heading, string conclusion, ItemProto[]? items, string? windowTitle)
    {
        var window = ResolveWindow();
        if (window == null) return false;

        Prepare(window, windowTitle);
        ApplyItemIcons(window, items);
        ApplyText(window, heading, conclusion, items != null && items.Length > 0);
        window._Open();
        return true;
    }

    internal static bool ShowSprite(string windowTitle, Sprite? sprite, string conclusion)
    {
        var window = ResolveWindow();
        if (window == null) return false;

        Prepare(window, windowTitle);
        ApplySprite(window, sprite);
        ApplyText(window, string.Empty, conclusion, sprite != null);
        window._Open();
        return true;
    }

    internal static void Tick()
    {
        if (titleOverridden)
        {
            if (titleWindow == null || titleText == null || !titleWindow.active || TechId(titleWindow) > 0)
            {
                RestoreTitle();
            }
            else
            {
                RefreshTitle();
            }
        }

        if (textWindow != null)
        {
            if (!textWindow.active || TechId(textWindow) > 0)
            {
                ClearTextState();
            }
            else
            {
                RefreshText();
            }
        }
    }


    internal static void Reset()
    {
        RestoreTitle();
        ClearTextState();
    }

    private static UIResearchResultWindow? ResolveWindow()
    {
        var uiRoot = UIRoot.instance;
        if (uiRoot == null) return null;
        var uiGame = uiRoot.uiGame;
        if (uiGame == null) return null;
        var window = uiGame.researchResultTip;
        if (window == null || !window.inited) return null;
        if (window.functionText == null || window.conclusionText == null || window.windowTrans == null) return null;
        return window;
    }

    private static void Prepare(UIResearchResultWindow window, string? windowTitle)
    {
        // 先收起当前结果，让原版 _Open 重新播放入场延迟，而不是带着上一次的高度和透明度继续。
        if (window.active) window._Close();
        TechId(window) = 0;
        ApplyTitle(window, windowTitle);
    }

    private static void ApplyTitle(UIResearchResultWindow window, string? windowTitle)
    {
        if (string.IsNullOrEmpty(windowTitle))
        {
            RestoreTitle();
            return;
        }

        if (titleWindow != window || titleText == null)
        {
            RestoreTitle();
            titleWindow = window;
            titleText = FindTitleText(window);
            if (titleText == null) return;
            originalTitle = titleText.text;
            var localizer = titleText.GetComponent<Localizer>();
            if (localizer != null && localizer.enabled)
            {
                suspendedLocalizer = localizer;
                localizer.enabled = false;
            }
        }

        titleOverridden = true;
        currentWindowTitle = windowTitle!;
        RenderTitle();
    }

    private static void RestoreTitle()
    {
        if (titleOverridden && titleText != null)
        {
            var key = suspendedLocalizer != null ? suspendedLocalizer.stringKey : null;
            if (suspendedLocalizer != null) suspendedLocalizer.enabled = true;
            titleText.text = string.IsNullOrEmpty(key) ? originalTitle :
                ModResources.TryTranslate(key!, out var translated) ? translated : key!.Translate();
        }
        suspendedLocalizer = null;
        titleWindow = null;
        titleText = null;
        titleOverridden = false;
        originalTitle = string.Empty;
        currentWindowTitle = string.Empty;
        titleLanguageId = int.MinValue;
        titleRevision = -1;
    }

    private static void RefreshTitle()
    {
        if (!titleOverridden || titleWindow == null || titleText == null) return;
        var language = ResourceRegistry.ResolveCurrentLanguageId();
        var revision = DspCore.Resources.LocalizationRevision;
        if (language == titleLanguageId && revision == titleRevision) return;
        RenderTitle();
    }

    private static void RenderTitle()
    {
        if (titleText == null) return;
        titleLanguageId = ResourceRegistry.ResolveCurrentLanguageId();
        titleRevision = DspCore.Resources.LocalizationRevision;
        var rendered = ModResources.Translate(currentWindowTitle, fallback: currentWindowTitle);
        if (!string.Equals(titleText.text, rendered, System.StringComparison.Ordinal)) titleText.text = rendered;
    }

    private static Text? FindTitleText(UIResearchResultWindow window)
    {
        var trans = window.transform;
        var child = trans.Find(TitleTextPath);
        if (child == null && window.windowTrans != null) child = window.windowTrans.Find(TitleTextPath);
        if (child != null)
        {
            var text = child.GetComponent<Text>();
            if (text != null) return text;
        }

        foreach (var text in window.GetComponentsInChildren<Text>(true))
        {
            if (text != null && text.name == "title-text") return text;
        }

        return null;
    }

    private static void ApplyItemIcons(UIResearchResultWindow window, ItemProto[]? items)
    {
        var icons = window.itemIcons;
        if (icons == null) return;

        var count = items != null ? System.Math.Min(items.Length, icons.Length) : 0;
        for (var i = 0; i < icons.Length; i++)
        {
            var icon = icons[i];
            if (icon == null) continue;
            var item = i < count ? items![i] : null;
            if (item != null)
            {
                icon.gameObject.SetActive(true);
                icon.sprite = item.iconSprite;
                SetTipItemId(window, i, item.ID);
                var x = (count - 1f) * -IconSpacing * 0.5f + IconSpacing * i;
                icon.rectTransform.anchoredPosition = new Vector2(x, 0f);
            }
            else
            {
                HideIcon(window, icon, i);
            }
        }
    }

    private static void ApplySprite(UIResearchResultWindow window, Sprite? sprite)
    {
        var icons = window.itemIcons;
        if (icons == null) return;

        for (var i = 0; i < icons.Length; i++)
        {
            var icon = icons[i];
            if (icon == null) continue;
            if (i == 0 && sprite != null)
            {
                icon.gameObject.SetActive(true);
                icon.sprite = sprite;
                SetTipItemId(window, i, 0);
                icon.rectTransform.anchoredPosition = Vector2.zero;
            }
            else
            {
                HideIcon(window, icon, i);
            }
        }
    }

    private static void HideIcon(UIResearchResultWindow window, Image icon, int index)
    {
        icon.gameObject.SetActive(false);
        icon.sprite = null;
        SetTipItemId(window, index, 0);
    }

    private static void SetTipItemId(UIResearchResultWindow window, int index, int itemId)
    {
        var buttons = window.itemButtons;
        if (buttons == null || index >= buttons.Length) return;
        var button = buttons[index];
        if (button == null) return;
        button.tips.itemId = itemId;
    }

    private static void ApplyText(UIResearchResultWindow window, string heading, string conclusion, bool hasIconRow)
    {
        textWindow = window;
        currentHeading = heading ?? string.Empty;
        currentConclusion = conclusion ?? string.Empty;
        currentHasIconRow = hasIconRow;
        textLanguageId = ResourceRegistry.ResolveCurrentLanguageId();
        textRevision = DspCore.Resources.LocalizationRevision;
        RenderText(window);
    }

    private static void RefreshText()
    {
        if (textWindow == null) return;
        var language = ResourceRegistry.ResolveCurrentLanguageId();
        var revision = DspCore.Resources.LocalizationRevision;
        if (language == textLanguageId && revision == textRevision) return;
        textLanguageId = language;
        textRevision = revision;
        RenderText(textWindow);
    }

    private static void ClearTextState()
    {
        textWindow = null;
        currentHeading = string.Empty;
        currentConclusion = string.Empty;
        currentHasIconRow = false;
        textLanguageId = int.MinValue;
        textRevision = -1;
    }

    private static void RenderText(UIResearchResultWindow window)
    {
        var heading = ModResources.Translate(currentHeading, fallback: currentHeading);
        var conclusion = ModResources.Translate(currentConclusion, fallback: currentConclusion);
        var hasIconRow = currentHasIconRow;

        var offset = hasIconRow ? IconRowHeight : 0f;
        var functionText = window.functionText;
        if (functionText != null)
        {
            functionText.text = heading;
            functionText.rectTransform.anchoredPosition = new Vector2(0f, -offset);
            if (!string.IsNullOrEmpty(heading))
            {
                offset += (int)functionText.preferredHeight + LineGap;
            }
        }

        var conclusionText = window.conclusionText;
        if (conclusionText != null)
        {
            conclusionText.text = conclusion;
            conclusionText.rectTransform.anchoredPosition = new Vector2(0f, -offset);
            if (!string.IsNullOrEmpty(conclusion))
            {
                offset += (int)conclusionText.preferredHeight + LineGap;
            }
        }

        offset += BottomPadding;
        WindowHeightField?.SetValue(window, offset);
        if (window.windowTrans != null) window.windowTrans.sizeDelta = new Vector2(WindowWidth, 0f);
    }
}
