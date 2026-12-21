using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static DSPCore.UiRectTransformUtils;

namespace DSPCore;

internal static class NewGameUiProjection
{
    private const string StretchPath = "UI Root/Overlay Canvas/Galaxy Select/setting-group/stretch-transform";
    private const string TemplateName = "sandbox-mode";
    private const string EntryRowName = "dspcore-newgame-entry";
    private const string SubPageObjectName = "dspcore-newgame-subpage";
    private const float RowSpacing = 36f;

    private const float PanelWidth = 920f;
    private const float PanelHeight = 640f;
    private const float HeaderHeight = 64f;
    private const float FooterHeight = 52f;
    private const float ScrollPadX = 16f;
    private const float ScrollPadY = 14f;
    private const float GroupGap = 12f;
    private const float GroupHeaderHeight = 36f;
    private const float GroupBottomPad = 10f;
    private const float OptionTitleHeight = 28f;
    private const float OptionTipLineHeight = 18f;
    private const float OptionVerticalPad = 14f;

    private static readonly Color BackdropColor = new(0.02f, 0.04f, 0.07f, 0.84f);
    private static readonly Color OptionDividerColor = new(1f, 1f, 1f, 0.08f);

    private static readonly List<Action> SyncControls = new();
    private static readonly Dictionary<string, UIToggle> ToggleByOptionId = new(StringComparer.Ordinal);
    private static readonly Dictionary<Transform, Vector3> OriginalPositions = new();
    private static readonly Dictionary<GameObject, bool> HiddenVanillaGroups = new();

    private static GameObject? entryRow;
    private static Text? entryButtonText;
    private static GameObject? subPageRoot;
    private static Text? subPageSummaryText;
    private static GameObject? cachedCheckboxTemplate;
    private static bool syncing;

    internal static bool IsSubPageOpen => subPageRoot != null && subPageRoot.activeSelf;

    internal static void Rebuild(UIGalaxySelect galaxySelect)
    {
        CloseSubPage(galaxySelect);
        DestroySubPage();
        ClearInjectedEntry();

        if (galaxySelect == null) return;

        var groups = NewGameRuntime.GetModGroups();
        if (groups.Length == 0) return;

        var template = FindTemplate(galaxySelect);
        if (template == null || template.transform.parent == null)
        {
            DspCore.Logger?.LogWarning("DSPCore new-game options could not locate the galaxy select sandbox-mode toggle template.");
            return;
        }

        cachedCheckboxTemplate = template;

        var parent = template.transform.parent;
        var templateIndex = template.transform.GetSiblingIndex();
        var templatePosition = template.transform.localPosition;

        entryRow = CreateEntryRow(galaxySelect, template, parent, templatePosition);
        if (entryRow == null) return;

        for (var i = templateIndex + 1; i < parent.childCount; i++)
        {
            var child = parent.GetChild(i);
            if (child == null || child.gameObject == entryRow) continue;
            OriginalPositions[child] = child.localPosition;
            child.localPosition += new Vector3(0f, -RowSpacing, 0f);
        }

        UpdateEntryButtonLabel();
    }

    internal static void Sync(UIGalaxySelect galaxySelect)
    {
        if (galaxySelect == null) return;

        UpdateEntryButtonLabel();

        foreach (var refresh in SyncControls) refresh();
        if (ToggleByOptionId.Count == 0) return;

        syncing = true;
        try
        {
            foreach (var pair in ToggleByOptionId)
            {
                var toggle = pair.Value;
                if (toggle == null) continue;

                var value = NewGameRuntime.IsEnabled(pair.Key);
                if (toggle.isOn != value) toggle.isOn = value;
            }
        }
        finally
        {
            syncing = false;
        }

        UpdateSubPageSummary();
    }

    internal static void OpenSubPage(UIGalaxySelect galaxySelect)
    {
        if (galaxySelect == null) return;

        if (galaxySelect.uiCombat != null && galaxySelect.uiCombat.active)
        {
            galaxySelect.uiCombat._Close();
        }

        try
        {
            DestroySubPage();
            subPageRoot = BuildSubPage(galaxySelect);
            if (subPageRoot == null)
            {
                RestoreVanillaGroups();
                return;
            }

            HideVanillaGroups(galaxySelect);
            subPageRoot.transform.SetAsLastSibling();
            subPageRoot.SetActive(true);
            Sync(galaxySelect);
        }
        catch
        {
            RestoreVanillaGroups();
            DestroySubPage();
            throw;
        }
    }

    internal static void CloseSubPage(UIGalaxySelect? galaxySelect)
    {
        if (subPageRoot != null)
        {
            subPageRoot.SetActive(false);
        }

        RestoreVanillaGroups();
        if (galaxySelect != null)
        {
            UpdateEntryButtonLabel();
        }
    }

    private static GameObject? CreateEntryRow(UIGalaxySelect galaxySelect, GameObject template, Transform parent, Vector3 templatePosition)
    {
        var clone = UnityEngine.Object.Instantiate(template, parent, false);
        if (clone == null) return null;

        clone.name = EntryRowName;
        clone.SetActive(true);
        clone.transform.localPosition = new Vector3(templatePosition.x, templatePosition.y - RowSpacing, templatePosition.z);

        StripLocalizers(clone);

        var label = clone.GetComponent<Text>();
        if (label != null)
        {
            label.text = LocalizedText("模组开局设定", "Mod Start Options");
        }

        var tipButton = clone.GetComponentInChildren<UIButton>(true);
        if (tipButton != null)
        {
            tipButton.tips.tipTitle = LocalizedText("模组开局设定", "Mod Start Options");
            tipButton.tips.tipText = LocalizedText(
                "点击右侧按钮进入独立子页面，按模组分组配置所有模组的新存档开局设定。",
                "Click the button on the right to open the dedicated sub-page and configure each mod's new-game options independently.");
        }

        // 隐藏克隆自 sandbox-mode 的勾选框，改放与黑雾详情同款的跳转按钮。
        RectTransform? checkboxRect = null;
        var clonedToggle = clone.GetComponentInChildren<UIToggle>(true);
        if (clonedToggle != null)
        {
            checkboxRect = clonedToggle.transform as RectTransform;
            clonedToggle.gameObject.SetActive(false);
        }

        var entryButton = CreateNativeButton(galaxySelect, clone.transform, "dspcore-newgame-entry-btn", string.Empty, () => OpenSubPage(galaxySelect));
        if (entryButton == null)
        {
            UnityEngine.Object.DestroyImmediate(clone);
            return null;
        }

        PositionEntryButton(galaxySelect, template, clone, checkboxRect, entryButton);
        entryButtonText = entryButton.GetComponentInChildren<Text>(true);
        return clone;
    }

    private static void PositionEntryButton(
        UIGalaxySelect galaxySelect,
        GameObject template,
        GameObject row,
        RectTransform? checkboxRect,
        UIButton entryButton)
    {
        if (entryButton.transform is not RectTransform btnRect) return;

        var sourceBtn = galaxySelect.darkFogDetailBtn;
        var sourceRect = sourceBtn != null ? sourceBtn.transform as RectTransform : null;
        var targetWidth = Mathf.Max(sourceRect != null ? sourceRect.sizeDelta.x : 164f, 168f);
        var targetHeight = sourceRect != null && sourceRect.sizeDelta.y > 10f ? sourceRect.sizeDelta.y : 28f;

        if (sourceRect != null && sourceRect.parent != null && sourceRect.parent != template.transform.parent)
        {
            // darkFogDetailBtn 是 DF-toggle 的子节点，与 sandbox-mode 同坐标系。
            btnRect.anchorMin = sourceRect.anchorMin;
            btnRect.anchorMax = sourceRect.anchorMax;
            btnRect.pivot = sourceRect.pivot;
            btnRect.localScale = Vector3.one;
            btnRect.sizeDelta = new Vector2(targetWidth, targetHeight);
            btnRect.anchoredPosition = new Vector2(sourceRect.anchoredPosition.x, checkboxRect != null ? checkboxRect.anchoredPosition.y : sourceRect.anchoredPosition.y);
            return;
        }

        if (checkboxRect != null)
        {
            btnRect.anchorMin = checkboxRect.anchorMin;
            btnRect.anchorMax = checkboxRect.anchorMax;
            btnRect.pivot = new Vector2(0f, 0.5f);
            btnRect.localScale = Vector3.one;
            btnRect.sizeDelta = new Vector2(targetWidth, targetHeight);
            btnRect.anchoredPosition = new Vector2(checkboxRect.anchoredPosition.x, checkboxRect.anchoredPosition.y);
            return;
        }

        btnRect.anchorMin = new Vector2(0f, 0.5f);
        btnRect.anchorMax = new Vector2(0f, 0.5f);
        btnRect.pivot = new Vector2(0f, 0.5f);
        btnRect.localScale = Vector3.one;
        btnRect.sizeDelta = new Vector2(targetWidth, targetHeight);
        btnRect.anchoredPosition = new Vector2(128f, 0f);
    }

    private static GameObject? BuildSubPage(UIGalaxySelect galaxySelect)
    {
        var groups = NewGameRuntime.GetModGroups();
        if (groups.Length == 0) return null;

        ToggleByOptionId.Clear();
        SyncControls.Clear();

        var rootObj = new GameObject(SubPageObjectName, typeof(RectTransform), typeof(Image));
        var rootRect = rootObj.GetComponent<RectTransform>();
        rootRect.SetParent(galaxySelect.transform, false);
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
        rootRect.localScale = Vector3.one;

        var backdrop = rootObj.GetComponent<Image>();
        backdrop.color = BackdropColor;
        backdrop.raycastTarget = true;

        var panelRect = UiPageLayout.CreateFlatPanel(
            rootRect,
            "newgame-panel",
            0f,
            0f,
            PanelWidth,
            PanelHeight,
            UiPageLayout.PanelBackdropColor,
            showFrame: true,
            frameColor: UiPageLayout.CardBorderColorStrong);
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;

        var header = UiPageLayout.CreatePageHeader(
            null!,
            panelRect,
            LocalizedText("模组开局设定", "Mod New-Game Settings"),
            BuildSummaryText(groups),
            "newgame-header",
            PanelWidth,
            HeaderHeight);
        subPageSummaryText = header.Summary;

        var bodyTop = HeaderHeight + 4f;
        var bodyHeight = PanelHeight - HeaderHeight - FooterHeight - 8f;
        var sectionWidth = PanelWidth - ScrollPadX * 2f - 14f;

        var groupMetrics = MeasureGroups(groups, sectionWidth);
        var contentHeight = ScrollPadY * 2f;
        for (var i = 0; i < groupMetrics.Length; i++)
        {
            contentHeight += groupMetrics[i].TotalHeight;
            if (i + 1 < groupMetrics.Length) contentHeight += GroupGap;
        }

        var scrollContent = UiPageLayout.CreateScrollableArea(
            panelRect,
            "newgame-scroll",
            0f,
            bodyTop,
            PanelWidth,
            bodyHeight,
            contentHeight);

        var cursorY = ScrollPadY;
        for (var i = 0; i < groups.Length; i++)
        {
            var group = groups[i];
            var metrics = groupMetrics[i];
            BuildModGroupCard(galaxySelect, scrollContent, group, metrics, i, ScrollPadX, cursorY, sectionWidth);
            cursorY += metrics.TotalHeight + GroupGap;
        }

        UiPageLayout.ScrollToTop(scrollContent);

        var footer = UiPageLayout.CreateFooterCard(panelRect, "newgame-footer", PanelHeight - FooterHeight, PanelWidth, FooterHeight);
        UiPageLayout.AddCenteredText(
            footer,
            LocalizedText("按 Esc 或点击「返回」回到星系创建界面", "Press Esc or click Back to return to galaxy creation"),
            UiPageLayout.HintFontSize,
            UiTextTone.Muted,
            TextAnchor.MiddleLeft,
            20f,
            0f,
            520f,
            FooterHeight,
            "newgame-footer-hint",
            wrap: false);

        var resetButton = CreateNativeButton(
            galaxySelect,
            footer,
            "newgame-reset-btn",
            LocalizedText("恢复默认", "Reset Defaults"),
            () =>
            {
                NewGameRuntime.ResetAllToDefaults();
                Sync(galaxySelect);
            });
        if (resetButton != null && resetButton.transform is RectTransform resetRect)
        {
            NormalizeRectWithTopLeft(resetRect, PanelWidth - 20f - 136f - 12f - 136f, (FooterHeight - 34f) * 0.5f, footer);
            resetRect.sizeDelta = new Vector2(136f, 34f);
        }

        var backButton = CreateNativeButton(
            galaxySelect,
            footer,
            "newgame-back-btn",
            LocalizedText("返回", "Back"),
            () => CloseSubPage(galaxySelect));
        if (backButton != null && backButton.transform is RectTransform backRect)
        {
            NormalizeRectWithTopLeft(backRect, PanelWidth - 20f - 136f, (FooterHeight - 34f) * 0.5f, footer);
            backRect.sizeDelta = new Vector2(136f, 34f);
        }

        return rootObj;
    }

    private static void BuildModGroupCard(
        UIGalaxySelect galaxySelect,
        RectTransform scrollContent,
        NewGameModGroup group,
        GroupMetrics metrics,
        int groupIndex,
        float left,
        float top,
        float width)
    {
        var section = UiPageLayout.CreateFlatPanel(scrollContent, "mod-group-" + groupIndex, left, top, width, metrics.TotalHeight);

        var modTitle = ModResources.Translate(group.ModTitle, fallback: group.ModTitle);
        var countText = Localization.isZHCN
            ? "共 " + group.Options.Length + " 项"
            : group.Options.Length + (group.Options.Length == 1 ? " option" : " options");
        UiPageLayout.CreateSectionHeader(section, modTitle, 4f, 4f, width - 8f, "mod-header-" + groupIndex, countText);

        var rowY = GroupHeaderHeight + 4f;
        for (var i = 0; i < group.Options.Length; i++)
        {
            var option = group.Options[i];
            var rowHeight = metrics.RowHeights[i];
            BuildOptionRow(galaxySelect, section, option, i, rowY, width, rowHeight);

            if (i + 1 < group.Options.Length)
            {
                UiPageLayout.AddHorizontalDivider(section, 44f, rowY + rowHeight - 1f, width - 52f, OptionDividerColor, 1f, "opt-divider-" + i);
            }

            rowY += rowHeight;
        }
    }

    private static void BuildOptionRow(
        UIGalaxySelect galaxySelect,
        RectTransform card,
        NewGameToggleState option,
        int index,
        float top,
        float cardWidth,
        float rowHeight)
    {
        var title = ModResources.Translate(option.Title, fallback: option.Title);
        var tip = ModResources.Translate(option.Tip, fallback: option.Tip);
        var optionId = option.Id;

        const float controlWidth = 240f;
        var control = option.Control;
        if (control != null)
        {
            float left = cardWidth - controlWidth - 22f;
            float middle = top + rowHeight * 0.5f;
            if (control.Labels != null)
            {
                var combo = UiComboBox.CreateComboBox(card, left, middle).WithItems(control.Labels)
                    .WithIndex((int)control.Value).WithSize(controlWidth, 0f).WithOnSelChanged(i => control.Select(i));
                SyncControls.Add(() => { if (combo != null) combo.SetIndex((int)control.Value); });
            }
            else
            {
                var slider = UiSlider.CreateSlider(card, left, middle, control.Value, control.Minimum, control.Maximum,
                    control.Whole ? "F0" : "0.###", controlWidth);
                slider.Slider.wholeNumbers = control.Whole;
                slider.OnValueChanged += control.Select;
                SyncControls.Add(() => { if (slider != null) slider.Value = control.Value; });
            }
        }
        var toggle = control != null ? null : CreateCheckbox(card, "opt-toggle-" + index, 18f, top + 8f);
        if (toggle != null && toggle.toggle != null)
        {
            syncing = true;
            try
            {
                toggle.isOn = option.Value;
            }
            finally
            {
                syncing = false;
            }

            toggle.toggle.onValueChanged.AddListener(value =>
            {
                if (syncing) return;
                NewGameRuntime.SetEnabled(optionId, value);
                Sync(galaxySelect);
            });
            ToggleByOptionId[optionId] = toggle;
        }

        var textLeft = 58f;
        var textWidth = cardWidth - textLeft - 20f - (control == null ? 0f : controlWidth + 16f);

        var titleText = UiPageLayout.AddCenteredText(
            card,
            title,
            15,
            UiTextTone.Title,
            TextAnchor.MiddleLeft,
            textLeft,
            top + 4f,
            textWidth,
            OptionTitleHeight,
            "opt-title-" + index,
            wrap: false);

        // 点击整行标题也可切换对应开关，减少精准点小复选框的成本。
        if (toggle != null && toggle.toggle != null && titleText != null)
        {
            titleText.raycastTarget = true;
            var rowClick = titleText.gameObject.AddComponent<Button>();
            rowClick.transition = Selectable.Transition.None;
            rowClick.onClick.AddListener(() =>
            {
                if (toggle != null && toggle.toggle != null)
                {
                    toggle.isOn = !toggle.isOn;
                }
            });
        }

        if (!string.IsNullOrWhiteSpace(tip))
        {
            UiPageLayout.AddCenteredText(
                card,
                tip,
                UiPageLayout.HintFontSize,
                UiTextTone.Muted,
                TextAnchor.UpperLeft,
                textLeft,
                top + OptionTitleHeight + 4f,
                textWidth,
                Mathf.Max(OptionTipLineHeight, rowHeight - OptionTitleHeight - 10f),
                "opt-tip-" + index,
                wrap: true);
        }
    }

    private static UIToggle? CreateCheckbox(RectTransform parent, string objectName, float left, float top)
    {
        if (cachedCheckboxTemplate == null) return null;

        var sourceToggle = cachedCheckboxTemplate.GetComponentInChildren<UIToggle>(true);
        if (sourceToggle == null) return null;

        var clone = UnityEngine.Object.Instantiate(sourceToggle.gameObject, parent, false);
        if (clone == null) return null;

        clone.name = objectName;
        clone.SetActive(true);
        StripLocalizers(clone);

        if (clone.transform is RectTransform rect)
        {
            var size = rect.sizeDelta;
            if (size.x < 16f || size.y < 16f) size = new Vector2(24f, 24f);
            NormalizeRectWithTopLeft(rect, left, top, parent);
            rect.sizeDelta = size;
        }

        var toggle = clone.GetComponent<UIToggle>();
        if (toggle == null || toggle.toggle == null)
        {
            UnityEngine.Object.DestroyImmediate(clone);
            return null;
        }

        // 移除克隆自原版沙盒开关的持久监听器。
        toggle.toggle.onValueChanged = new Toggle.ToggleEvent();
        return toggle;
    }

    private static UIButton? CreateNativeButton(
        UIGalaxySelect galaxySelect,
        Transform parent,
        string objectName,
        string labelText,
        Action onClick)
    {
        var source = galaxySelect.darkFogDetailBtn;
        if (source == null) return null;

        var clone = UnityEngine.Object.Instantiate(source, parent, false);
        if (clone == null) return null;

        clone.gameObject.name = objectName;
        clone.gameObject.SetActive(true);
        StripLocalizers(clone.gameObject);

        if (clone.button != null)
        {
            clone.button.onClick = new Button.ButtonClickedEvent();
            clone.button.onClick.AddListener(() => onClick());
        }
        else
        {
            clone.onClick += _ => onClick();
        }

        clone.tips = new UIButton.TipSettings();

        var text = clone.GetComponentInChildren<Text>(true);
        if (text != null)
        {
            text.text = labelText;
            text.resizeTextForBestFit = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        return clone;
    }

    private static GroupMetrics[] MeasureGroups(NewGameModGroup[] groups, float cardWidth)
    {
        var textWidth = Mathf.Max(200f, cardWidth - 78f);
        var result = new GroupMetrics[groups.Length];
        for (var i = 0; i < groups.Length; i++)
        {
            var options = groups[i].Options;
            var rowHeights = new float[options.Length];
            var total = GroupHeaderHeight + 4f + GroupBottomPad;
            for (var j = 0; j < options.Length; j++)
            {
                var tip = ModResources.Translate(options[j].Tip, fallback: options[j].Tip);
                var rowHeight = MeasureOptionRowHeight(tip, options[j].Control == null ? textWidth : textWidth - 256f);
                rowHeights[j] = rowHeight;
                total += rowHeight;
            }

            result[i] = new GroupMetrics(total, rowHeights);
        }

        return result;
    }

    private static float MeasureOptionRowHeight(string tip, float textWidth)
    {
        if (string.IsNullOrWhiteSpace(tip))
        {
            return OptionTitleHeight + OptionVerticalPad;
        }

        var lines = EstimateWrappedLineCount(tip, textWidth, UiPageLayout.HintFontSize);
        return OptionTitleHeight + 6f + lines * OptionTipLineHeight + OptionVerticalPad;
    }

    private static int EstimateWrappedLineCount(string text, float maxWidth, int fontSize)
    {
        if (string.IsNullOrEmpty(text)) return 0;

        var totalLines = 0;
        var currentWidth = 0f;
        var cjkAdvance = fontSize * 1.04f;
        var asciiAdvance = fontSize * 0.58f;
        var usableWidth = Mathf.Max(80f, maxWidth - 8f);

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (ch == '\r') continue;
            if (ch == '\n')
            {
                totalLines++;
                currentWidth = 0f;
                continue;
            }

            var advance = ch > 127 ? cjkAdvance : asciiAdvance;
            if (currentWidth + advance > usableWidth && currentWidth > 0f)
            {
                totalLines++;
                currentWidth = advance;
            }
            else
            {
                currentWidth += advance;
            }
        }

        return Math.Max(1, totalLines + 1);
    }

    private static void HideVanillaGroups(UIGalaxySelect galaxySelect)
    {
        HideGroup(galaxySelect.settingGroupRect != null ? galaxySelect.settingGroupRect.gameObject : null);
        HideGroup(galaxySelect.leftGroupRect != null ? galaxySelect.leftGroupRect.gameObject : null);
        HideGroup(galaxySelect.rightGroupRect != null ? galaxySelect.rightGroupRect.gameObject : null);
        HideGroup(galaxySelect.starNameGroupRect != null ? galaxySelect.starNameGroupRect.gameObject : null);
        HideGroup(galaxySelect.startButtonRect != null ? galaxySelect.startButtonRect.gameObject : null);
        HideGroup(galaxySelect.randBtnRect != null ? galaxySelect.randBtnRect.gameObject : null);
        HideGroup(galaxySelect.backBtnRect != null ? galaxySelect.backBtnRect.gameObject : null);
        HideGroup(galaxySelect.propertyRect != null ? galaxySelect.propertyRect.gameObject : null);
        HideGroup(galaxySelect.difficultTipGroup);
    }

    private static void HideGroup(GameObject? target)
    {
        NewGameUiGroupVisibility.Hide(target, HiddenVanillaGroups);
    }

    private static void RestoreVanillaGroups()
    {
        NewGameUiGroupVisibility.Restore(HiddenVanillaGroups);
    }

    private static void UpdateEntryButtonLabel()
    {
        if (entryButtonText == null) return;

        var enabled = NewGameRuntime.CountEnabled();
        if (Localization.isZHCN)
        {
            entryButtonText.text = enabled > 0
                ? "设置模组开局 (" + enabled + ") >>"
                : "设置模组开局 >>";
        }
        else
        {
            entryButtonText.text = enabled > 0
                ? "Mod Options (" + enabled + ") >>"
                : "Mod Options >>";
        }
    }

    private static void UpdateSubPageSummary()
    {
        if (subPageSummaryText == null) return;
        subPageSummaryText.text = BuildSummaryText(NewGameRuntime.GetModGroups());
    }

    private static string BuildSummaryText(NewGameModGroup[] groups)
    {
        var enabled = NewGameRuntime.CountEnabled();
        var total = 0;
        foreach (var group in groups)
            foreach (var option in group.Options) if (option.Control == null) total++;
        if (total == 0) return LocalizedText($"共 {groups.Length} 个模组提供开局设定。", $"{groups.Length} mods provide new-game options.");

        return Localization.isZHCN
            ? "共 " + groups.Length + " 个模组提供开局设定，当前已启用 " + enabled + " / " + total + " 项；各模组设定彼此独立。"
            : groups.Length + " mod(s) provide new-game options (" + enabled + " / " + total + " enabled). Each mod's options are independent.";
    }

    private static string LocalizedText(string zh, string en)
    {
        return Localization.isZHCN ? zh : en;
    }

    private static void StripLocalizers(GameObject root)
    {
        var localizers = root.GetComponentsInChildren<Localizer>(true);
        for (var i = 0; i < localizers.Length; i++)
        {
            if (localizers[i] != null) UnityEngine.Object.DestroyImmediate(localizers[i]);
        }
    }

    private static GameObject? FindTemplate(UIGalaxySelect galaxySelect)
    {
        var stretch = GameObject.Find(StretchPath);
        if (stretch != null)
        {
            var row = stretch.transform.Find(TemplateName);
            if (row != null) return row.gameObject;
        }

        var sandboxToggle = galaxySelect.sandboxToggle;
        if (sandboxToggle == null) return null;

        var current = sandboxToggle.transform;
        while (current != null && current.parent != null)
        {
            if (current.parent.name == "stretch-transform") return current.gameObject;
            current = current.parent;
        }

        return null;
    }

    private static void ClearInjectedEntry()
    {
        foreach (var pair in OriginalPositions)
            if (pair.Key != null) pair.Key.localPosition = pair.Value;
        OriginalPositions.Clear();

        if (entryRow != null)
        {
            UnityEngine.Object.DestroyImmediate(entryRow);
            entryRow = null;
        }

        entryButtonText = null;
        cachedCheckboxTemplate = null;
    }

    private static void DestroySubPage()
    {
        ToggleByOptionId.Clear();
        SyncControls.Clear();
        subPageSummaryText = null;
        if (subPageRoot != null)
        {
            UnityEngine.Object.DestroyImmediate(subPageRoot);
            subPageRoot = null;
        }
    }

    private readonly struct GroupMetrics
    {
        internal GroupMetrics(float totalHeight, float[] rowHeights)
        {
            TotalHeight = totalHeight;
            RowHeights = rowHeights;
        }

        internal float TotalHeight { get; }

        internal float[] RowHeights { get; }
    }
}
