#nullable disable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DSPCore;

internal static class OptionPageRuntime
{
    private const string PageObjectName = "dspcore-option-page";
    private const string TabObjectName = "dspcore-option-tab";
    private const float TabWidth = 160f;
    private const float DefaultPageWidth = 1280f;
    private const float DefaultPageHeight = 620f;
    private const float PageMarginX = 24f;
    private const float PageMarginY = 18f;
    private const float HeaderHeight = 36f;
    private const float BodyGap = 8f;
    private const float SidebarWidth = 248f;
    private const float PaneGap = 16f;
    private const float ModItemHeight = 36f;
    private const float RowHeight = 42f;
    private const float TooltipLineHeight = 20f;
    private const float GroupHeight = 34f;
    private const float LabelWidth = 340f;
    private const float ControlWidth = 260f;
    private const float ResetWidth = 76f;
    private static readonly Color InactiveTabTextColor = new Color(1f, 1f, 1f, 0.55f);

    public static int TabIndex { get; private set; } = -1;

    private static readonly Action<UIOptionWindow, int, bool> SelectTab = (Action<UIOptionWindow, int, bool>)
        AccessTools.Method(typeof(UIOptionWindow), "SetTabIndex", new[] { typeof(int), typeof(bool) })
            ?.CreateDelegate(typeof(Action<UIOptionWindow, int, bool>));
    private static readonly Dictionary<(string Owner, string Section, string Key), string> PendingValues = new();
    private static string selectedModKey = string.Empty;
    private static Text customTabText;
    private static UIRoot activeRoot;
    private static UIOptionWindow activeWindow;
    private static UiOptionPageHost activeHost;
    private static float activePageWidth = DefaultPageWidth;
    private static float activePageHeight = DefaultPageHeight;

    public static void EnsurePage(UIOptionWindow window)
    {
        if (!window)
        {
            return;
        }

        EnsureTab(window);
        ApplyVisibility(window);
    }

    public static void SetTabIndex(UIOptionWindow window)
    {
        EnsureTab(window);
        SetPageActive(window, true);
    }

    public static void ApplyVisibility(UIOptionWindow window)
    {
        SetPageActive(window, false);
    }

    internal static void ReleaseRoot(UIRoot root)
    {
        if (!ReferenceEquals(activeRoot, root)) return;
        activeHost?.Detach();
        activeHost = null;
        activeWindow = null;
        activeRoot = null;
        PendingValues.Clear();
        selectedModKey = string.Empty;
        customTabText = null;
        TabIndex = -1;
        activePageWidth = DefaultPageWidth;
        activePageHeight = DefaultPageHeight;
    }

    public static void SaveOptions(UIOptionWindow window)
    {
        if (!ReferenceEquals(window, activeWindow)) return;
        foreach (var option in DspCore.Options.GetAll())
        {
            if (!ReferenceEquals(window, activeWindow)) return;
            if (!UiOptionPageHost.IsRenderableOption(option) || !PendingValues.TryGetValue(OptionRegistry.KeyOf(option.OwnerModGuid, option.Section, option.Key), out var value)
                || !OptionRuntime.IsEditable(option))
            {
                continue;
            }

            OptionRuntime.SetString(option.OwnerModGuid, option.Section, option.Key, value);
        }

        DiscardOptions(window);
    }

    public static void DiscardOptions(UIOptionWindow window)
    {
        if (!ReferenceEquals(window, activeWindow)) return;
        PendingValues.Clear();
    }

    internal static string GetPendingValue(OptionDescriptor option)
    {
        return PendingValues.TryGetValue(OptionRegistry.KeyOf(option.OwnerModGuid, option.Section, option.Key), out var value)
            ? value
            : DspCore.Options.GetStringForOwner(option.OwnerModGuid, option.Section, option.Key);
    }

    internal static void SetPendingValue(OptionDescriptor option, string value)
    {
        if (!OptionRuntime.IsEditable(option)) return;
        if (option.ApplyImmediately)
        {
            OptionRuntime.SetString(option.OwnerModGuid, option.Section, option.Key, value);
            return;
        }

        PendingValues[OptionRegistry.KeyOf(option.OwnerModGuid, option.Section, option.Key)] = value;
    }

    private static void EnsureTab(UIOptionWindow window)
    {
        if (!ReferenceEquals(activeWindow, window) || !ReferenceEquals(activeRoot, UIRoot.instance))
        {
            ReleaseRoot(activeRoot);
            activeRoot = UIRoot.instance;
            activeWindow = window;
        }

        var oldButtons = window.tabButtons ?? Array.Empty<UIButton>();
        var oldTexts = window.tabTexts ?? Array.Empty<Text>();
        if (oldButtons.Length == 0)
        {
            return;
        }

        TabIndex = oldButtons.Length;
        var sourceButton = oldButtons[oldButtons.Length - 1];
        var parent = sourceButton.transform.parent;
        if (parent.Find(TabObjectName) != null)
        {
            customTabText = parent.Find(TabObjectName).GetComponentInChildren<Text>(true);
            return;
        }
        var tab = UnityEngine.Object.Instantiate(sourceButton, parent);
        tab.gameObject.name = TabObjectName;
        tab.data = TabIndex;
        ClearButtonCallbacks(tab);
        tab.onClick += _ => SetPageActive(window, true);
        if (tab.button != null)
        {
            tab.button.onClick.RemoveAllListeners();
        }

        if (tab.transform is RectTransform tabRect && sourceButton.transform is RectTransform sourceRect)
        {
            tabRect.anchorMin = sourceRect.anchorMin;
            tabRect.anchorMax = sourceRect.anchorMax;
            tabRect.pivot = sourceRect.pivot;
            tabRect.sizeDelta = sourceRect.sizeDelta;
            tabRect.anchoredPosition = sourceRect.anchoredPosition + new Vector2(TabWidth, 0f);
        }

        var text = tab.GetComponentInChildren<Text>(true);
        if (text == null && oldTexts.Length > 0)
        {
            text = UnityEngine.Object.Instantiate(oldTexts[oldTexts.Length - 1], tab.transform);
        }

        if (text != null)
        {
            SetTabText(tab, text);
            text.color = InactiveTabTextColor;
            customTabText = text;
        }
    }

    private static RectTransform EnsurePageRoot(UIOptionWindow window)
    {
        RectTransform hostParent = window.transform as RectTransform;
        RectTransform referenceRect = null;
        if (window.tabTweeners != null && window.tabTweeners.Length > 0 && window.tabTweeners[0] != null)
        {
            referenceRect = window.tabTweeners[0].transform as RectTransform;
            if (referenceRect?.parent is RectTransform contentParent)
            {
                hostParent = contentParent;
            }
        }

        var existing = hostParent.Find(PageObjectName) as RectTransform;
        RectTransform rect;
        if (existing != null)
        {
            rect = existing;
        }
        else
        {
            var obj = new GameObject(PageObjectName, typeof(RectTransform), typeof(UiOptionPageHost));
            obj.SetActive(false);
            if (referenceRect != null)
            {
                var source = window.tabTweeners[0];
                var tween = obj.AddComponent<NGPT.Tweener>();
                tween.duration = source.duration;
                tween.startDelay = source.startDelay;
                tween.timeMode = source.timeMode;
                tween._interpolator = source._interpolator;
                var fade = obj.AddComponent<NGPT.TweenCanvasGroupAlpha>();
                fade.from = 0f;
                fade.to = 1f;
                fade.tweener = tween;
            }
            rect = obj.GetComponent<RectTransform>();
            rect.SetParent(hostParent, false);
        }

        if (referenceRect != null)
        {
            rect.anchorMin = referenceRect.anchorMin;
            rect.anchorMax = referenceRect.anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            float refWidth = referenceRect.rect.width > 100f ? referenceRect.rect.width : DefaultPageWidth + PageMarginX * 2f;
            float refHeight = referenceRect.rect.height > 100f ? referenceRect.rect.height : DefaultPageHeight + PageMarginY * 2f;
            activePageWidth = Mathf.Clamp(refWidth - PageMarginX * 2f, 920f, 1520f);
            activePageHeight = Mathf.Clamp(refHeight - PageMarginY * 2f, 520f, 820f);
            if (referenceRect.anchorMin == referenceRect.anchorMax)
            {
                rect.anchoredPosition = referenceRect.anchoredPosition;
                rect.sizeDelta = new Vector2(activePageWidth, activePageHeight);
            }
            else
            {
                rect.offsetMin = new Vector2(PageMarginX, PageMarginY);
                rect.offsetMax = new Vector2(-PageMarginX, -PageMarginY);
            }
        }
        else
        {
            activePageWidth = DefaultPageWidth;
            activePageHeight = DefaultPageHeight;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(activePageWidth, activePageHeight);
            rect.anchoredPosition = Vector2.zero;
        }

        return rect;
    }

    private static void RebuildPage(RectTransform root)
    {
        var host = root.GetComponent<UiOptionPageHost>();
        host.Rebuild(root);
    }

    private static void SetTabText(UIButton button, Text text)
    {
        foreach (var localizer in button.GetComponentsInChildren<Localizer>(true))
        {
            localizer.stringKey = OptionText.Title;
            localizer.translation = OptionText.Title.Translate();
        }

        foreach (var childText in button.GetComponentsInChildren<Text>(true))
        {
            childText.text = OptionText.Title.Translate();
        }

        text.text = OptionText.Title.Translate();
    }

    private static void SetPageActive(UIOptionWindow window, bool active)
    {
        if (!window || !ReferenceEquals(window, activeWindow))
        {
            return;
        }

        var tabButtons = window.tabButtons ?? Array.Empty<UIButton>();
        if (active && (SelectTab == null || TabIndex != tabButtons.Length || TabIndex <= 0))
        {
            DspCore.Logger?.LogWarning("Could not select Mod Settings: vanilla tab controller unavailable or tabs changed.");
            return;
        }

        var page = EnsurePageRoot(window);
        activeHost = page.GetComponent<UiOptionPageHost>();
        if (active && !page.gameObject.activeSelf)
        {
            RebuildPage(page);
            // 原版只遍历已有按钮，额外索引让所有原版页退场，滑块仍由原版每帧插值。
            SelectTab(window, TabIndex, false);
            foreach (var button in tabButtons)
                if (button) button.highlighted = false;
            page.gameObject.SetActive(true);
            page.GetComponent<NGPT.Tweener>()?.Play0To1();
        }
        else if (!active)
        {
            page.gameObject.SetActive(false);
        }

        var tabParent = tabButtons.Length > 0 ? tabButtons[tabButtons.Length - 1]?.transform.parent : null;
        var customTab = tabParent?.Find(TabObjectName)?.GetComponent<UIButton>();
        if (customTab != null)
        {
            customTab.highlighted = active;
            if (customTabText == null)
            {
                customTabText = customTab.GetComponentInChildren<Text>(true);
            }
        }

        if (customTabText != null) customTabText.color = active ? Color.white : InactiveTabTextColor;
    }

    private static void ClearButtonCallbacks(UIButton button)
    {
        ClearEvent(button, "onMouseDown");
        ClearEvent(button, "onClick");
        ClearEvent(button, "onDoubleClick");
        ClearEvent(button, "onRightClick");
        ClearEvent(button, "onClickEnable");
    }

    private static void ClearEvent(UIButton button, string fieldName)
    {
        try
        {
            AccessTools.Field(typeof(UIButton), fieldName)?.SetValue(button, null);
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogWarning($"Failed to clear UIButton.{fieldName} for DSPCore option tab: {ex.Message}");
        }
    }

    internal sealed class ModOptionGroup
    {
        public string ModKey { get; }
        public string Title { get; }
        public int Order { get; }
        public List<(string PageTitle, List<OptionDescriptor> Options)> Pages { get; } = new();
        public int OptionCount => Pages.Sum(p => p.Options.Count);

        public ModOptionGroup(string modKey, string title, int order)
        {
            ModKey = modKey;
            Title = title;
            Order = order;
        }
    }

    internal sealed class UiOptionPageHost : MonoBehaviour
    {
        private bool rebuildPending;
        private int language;
        private int revision;

        private void OnEnable()
        {
            if (!ReferenceEquals(activeHost, this)) return;
            OptionRuntime.PresentationChanged += OnPresentationChanged;
        }

        private void OnDisable()
        {
            Detach();
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(activeHost, this)) ReleaseRoot(activeRoot);
        }

        internal void Detach()
        {
            OptionRuntime.PresentationChanged -= OnPresentationChanged;
            rebuildPending = false;
        }

        private void OnPresentationChanged(string owner, string section, string key)
        {
            rebuildPending = true;
        }

        private void Update()
        {
            if (!ReferenceEquals(activeHost, this)) return;
            if (!rebuildPending && language == ResourceRegistry.ResolveCurrentLanguageId() &&
                revision == DspCore.Resources.LocalizationRevision) return;
            rebuildPending = false;
            if (transform is RectTransform root) Rebuild(root);
        }

        public void Rebuild(RectTransform root)
        {
            language = ResourceRegistry.ResolveCurrentLanguageId();
            revision = DspCore.Resources.LocalizationRevision;
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(root.GetChild(i).gameObject);
            }

            BuildRoot(root);
        }

        public static bool IsRenderableOption(OptionDescriptor option)
        {
            return option.Kind != OptionValueKind.KeyBinding && option.ShowInSettings;
        }

        private static void BuildRoot(RectTransform root)
        {
            float pageWidth = root.rect.width > 100f ? root.rect.width : activePageWidth;
            float pageHeight = root.rect.height > 100f ? root.rect.height : activePageHeight;
            var groups = BuildModGroups();
            float bodyTop = HeaderHeight + BodyGap;
            float bodyHeight = pageHeight - bodyTop;

            // 顶部紧凑说明条 + 1px 横向细线（贴合原版 UIOptionWindow，无套框）
            UiPageLayout.AddCenteredText(root, OptionText.Summary, UiPageLayout.BodyFontSize, UiTextTone.Muted,
                TextAnchor.MiddleLeft, 8f, 0f, pageWidth - 16f, HeaderHeight - 4f, "dspcore-option-page-summary", wrap: true);
            UiPageLayout.AddHorizontalDivider(root, 0f, HeaderHeight - 1f, pageWidth, UiPageLayout.DividerColor, 1f, "dspcore-option-header-line");

            if (groups.Count == 0)
            {
                UiPageLayout.AddCenteredText(root, OptionText.NoOptions, UiPageLayout.BodyFontSize, UiTextTone.Muted,
                    TextAnchor.MiddleCenter, 0f, bodyTop, pageWidth, bodyHeight, "dspcore-option-empty", wrap: true);
                return;
            }

            if (string.IsNullOrEmpty(selectedModKey) || groups.All(g => g.ModKey != selectedModKey))
            {
                selectedModKey = groups[0].ModKey;
            }

            var activeGroup = groups.First(g => g.ModKey == selectedModKey);

            // 左侧模组列表（原版教程栏风格：轻底色 + 左侧青蓝选中竖条 + 右侧 1px 纵分割线，无圆角框）
            float leftContentHeight = Math.Max(bodyHeight, GroupHeight + 8f + groups.Count * (ModItemHeight + 2f) + 8f);
            var sidebarContent = UiPageLayout.CreateScrollableArea(
                root,
                "dspcore-option-mod-list",
                0f,
                bodyTop,
                SidebarWidth,
                bodyHeight,
                leftContentHeight,
                UiPageLayout.SidebarFillColor);

            UiPageLayout.CreateSectionHeader(sidebarContent, OptionText.ModListHeader, 12f, 4f, SidebarWidth - 28f,
                "dspcore-option-mod-list-title", tone: UiTextTone.Muted);

            float modY = GroupHeight + 6f;
            float modButtonWidth = SidebarWidth - 12f;
            foreach (var group in groups)
            {
                bool isSelected = group.ModKey == activeGroup.ModKey;
                string label = OptionRuntime.ResolveLabel(group.Title);
                var modKey = group.ModKey;
                UiPageLayout.CreateNavRow(
                    sidebarContent,
                    0f,
                    modY,
                    modButtonWidth,
                    ModItemHeight,
                    label,
                    isSelected,
                    () =>
                    {
                        if (selectedModKey == modKey) return;
                        selectedModKey = modKey;
                        RebuildAll(root);
                    },
                    "dspcore-option-mod-button",
                    group.OptionCount.ToString(CultureInfo.InvariantCulture));
                modY += ModItemHeight + 2f;
            }

            // 左右栏 1px 纵向细分割线
            UiPageLayout.AddVerticalDivider(root, SidebarWidth + PaneGap * 0.5f, bodyTop, bodyHeight,
                UiPageLayout.DividerColor, 1f, "dspcore-option-split-line");

            // 右侧配置项无框滚动详情面板
            float rightLeft = SidebarWidth + PaneGap;
            float rightWidth = pageWidth - rightLeft;
            float rowWidth = rightWidth - 18f;
            var rows = BuildRowsForGroup(activeGroup, rowWidth);
            float rightContentHeight = Math.Max(bodyHeight, rows.Sum(row => row.Height) + Math.Max(0, rows.Count - 1) * 4f + 20f);
            var detailContent = UiPageLayout.CreateScrollableArea(
                root,
                "dspcore-option-page-content",
                rightLeft,
                bodyTop,
                rightWidth,
                bodyHeight,
                rightContentHeight);

            float y = 4f;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                row.Build(detailContent, y, rowWidth);
                if (row is OptionRow && i + 1 < rows.Count && rows[i + 1] is OptionRow)
                {
                    UiPageLayout.AddHorizontalDivider(detailContent, 12f, y + row.Height + 1f, rowWidth - 16f,
                        UiPageLayout.RowDividerColor, 1f, "dspcore-option-row-line-" + i);
                }
                y += row.Height + 4f;
            }
        }

        private static List<ModOptionGroup> BuildModGroups()
        {
            var pageDescriptors = DspCore.Options.GetPages()
                .OrderBy(page => page.Order)
                .ThenBy(page => page.PageId, StringComparer.Ordinal)
                .ToArray();
            var pageLookup = pageDescriptors.ToDictionary(page => (page.OwnerModGuid, page.PageId));

            OptionPageDescriptor ResolvePage(string ownerModGuid, string pageId)
            {
                if (pageLookup.TryGetValue((ownerModGuid, pageId), out var page)) return page;
                return string.IsNullOrEmpty(ownerModGuid) ? pageDescriptors.FirstOrDefault(p => p.PageId == pageId) : null;
            }

            var options = DspCore.Options.GetPageItems()
                .Where(IsRenderableOption)
                .OrderBy(option => ResolvePage(option.OwnerModGuid, option.PageId ?? string.Empty)?.Order ?? int.MaxValue)
                .ThenBy(option => option.OwnerModGuid, StringComparer.Ordinal)
                .ThenBy(option => option.PageId ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(option => option.Order)
                .ThenBy(option => option.Section, StringComparer.Ordinal)
                .ThenBy(option => option.Key, StringComparer.Ordinal)
                .ToArray();

            var modGroups = new List<ModOptionGroup>();
            foreach (var ownerBucket in options.GroupBy(option =>
                         !string.IsNullOrEmpty(option.OwnerModGuid)
                             ? option.OwnerModGuid
                             : (string.IsNullOrEmpty(option.PageId) ? "__general__" : "page:" + option.PageId)))
            {
                var first = ownerBucket.First();
                var firstPage = ResolvePage(first.OwnerModGuid, first.PageId ?? string.Empty);
                string modTitle = firstPage?.Title ?? (ModDisplayNameRegistry.TryGet(first.OwnerModGuid, out var registeredName)
                    ? registeredName
                    : (!string.IsNullOrEmpty(first.OwnerModGuid) ? first.OwnerModGuid : OptionText.General));
                int minOrder = ownerBucket.Min(opt => ResolvePage(opt.OwnerModGuid, opt.PageId ?? string.Empty)?.Order ?? int.MaxValue);
                var group = new ModOptionGroup(ownerBucket.Key, modTitle, minOrder);

                foreach (var pageBucket in ownerBucket.GroupBy(opt => opt.PageId ?? string.Empty))
                {
                    var page = ResolvePage(first.OwnerModGuid, pageBucket.Key);
                    string pageTitle = page?.Title ?? (string.IsNullOrEmpty(pageBucket.Key) ? modTitle : pageBucket.Key);
                    group.Pages.Add((pageTitle, pageBucket.ToList()));
                }

                modGroups.Add(group);
            }

            return modGroups
                .OrderBy(g => g.Order)
                .ThenBy(g => g.Title, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static List<PageRow> BuildRowsForGroup(ModOptionGroup group, float rowWidth)
        {
            var rows = new List<PageRow>();
            if (group.ModKey == DSPCorePlugin.PluginGuid) rows.Add(new LayoutExportRow());
            foreach (var (pageTitle, pageOptions) in group.Pages)
            {
                rows.Add(new GroupRow(pageTitle));
                foreach (var option in pageOptions)
                {
                    if (!OptionRuntime.IsVisible(option)) continue;
                    if (option.OnClick != null)
                    {
                        rows.Add(new ButtonRow(option));
                        continue;
                    }

                    if (IsFallbackOrderOption(option))
                    {
                        rows.Add(new FallbackOrderRow(option));
                        continue;
                    }

                    float labelWidth = Math.Max(140f, Math.Min(LabelWidth, rowWidth - ControlWidth - (option.CanReset ? ResetWidth + 24f : 16f)));
                    float tooltipHeight = OptionRuntime.ResolveTooltipHeight(option, labelWidth, UiPageLayout.HintFontSize, TooltipLineHeight);
                    float rowHeight = RowHeight + tooltipHeight;
                    rows.Add(new OptionRow(option, rowHeight));
                }
            }
            return rows;
        }
    }

    private abstract record PageRow(float Height)
    {
        public abstract void Build(RectTransform parent, float y, float width);
    }

    private static bool IsFallbackOrderOption(OptionDescriptor option)
    {
        return string.Equals(option.OwnerModGuid, DSPCorePlugin.PluginGuid, StringComparison.Ordinal) &&
               string.Equals(option.Section, LocalizationRuntime.FallbackOptionSection, StringComparison.Ordinal) &&
               string.Equals(option.Key, LocalizationRuntime.FallbackOptionKey, StringComparison.Ordinal);
    }

    private sealed record FallbackOrderRow(OptionDescriptor Option) : PageRow(FallbackHeaderHeight + LocalizationFallbackPolicy.DefaultOrder.Length * FallbackItemHeight + 16f)
    {
        private const float FallbackHeaderHeight = 56f;
        private const float FallbackItemHeight = 32f;

        public override void Build(RectTransform parent, float y, float width)
        {
            var displayName = Option.DisplayName ?? Option.Key;
            displayName = OptionRuntime.ResolveLabel(displayName);
            var tooltip = OptionRuntime.ResolveTooltip(Option);
            tooltip = tooltip != null ? OptionRuntime.ResolveLabel(tooltip) : string.Empty;

            UiPageLayout.AddCenteredText(parent, displayName, UiPageLayout.BodyFontSize, UiTextTone.Title,
                TextAnchor.MiddleLeft, 12f, y, width - ResetWidth - 28f, 24f, "dspcore-fallback-title", wrap: false);
            if (!string.IsNullOrEmpty(tooltip))
            {
                UiPageLayout.AddCenteredText(parent, tooltip, UiPageLayout.HintFontSize, UiTextTone.Muted,
                    TextAnchor.MiddleLeft, 12f, y + 24f, width - ResetWidth - 28f, 26f, "dspcore-fallback-tip", wrap: true);
            }

            if (Option.CanReset && OptionRuntime.IsEditable(Option))
            {
                AddButton(parent, width - ResetWidth, y + 18f, ResetWidth, OptionText.Reset.Translate(), () =>
                {
                    SetPendingValue(Option, LocalizationFallbackPolicy.DefaultOrderString);
                    RebuildAll(parent);
                });
            }

            var currentOrder = GetPendingValue(Option);
            var tokens = LocalizationFallbackPolicy.NormalizeOrder(currentOrder);
            var editable = OptionRuntime.IsEditable(Option);
            var listTop = y + FallbackHeaderHeight;
            var listPanel = UiPageLayout.CreateFlatPanel(parent, "dspcore-fallback-card", 12f, listTop, width - 24f,
                tokens.Length * FallbackItemHeight + 8f, UiPageLayout.SidebarFillColor, showFrame: false);
            UiPageLayout.AddHorizontalDivider(listPanel, 0f, 0f, width - 24f, UiPageLayout.RowDividerColor, 1f, "dspcore-fallback-top-line");
            var isChinese = Localization.isZHCN;
            var upLabel = isChinese ? "上移" : "Up";
            var downLabel = isChinese ? "下移" : "Down";

            for (int i = 0; i < tokens.Length; i++)
            {
                var itemIndex = i;
                var itemY = 4f + i * FallbackItemHeight;
                var label = (i + 1).ToString(CultureInfo.InvariantCulture) + ". " + LocalizationFallbackPolicy.GetTokenDisplayLabel(tokens[i], isChinese);
                var tone = string.Equals(tokens[i], LocalizationFallbackPolicy.KeyToken, StringComparison.Ordinal)
                    ? UiTextTone.Accent
                    : UiTextTone.Body;

                UiPageLayout.AddCenteredText(listPanel, label, UiPageLayout.BodyFontSize, tone,
                    TextAnchor.MiddleLeft, 12f, itemY, width - 196f, FallbackItemHeight, "dspcore-fallback-item-" + i, wrap: false);

                if (editable && i > 0)
                {
                    AddButton(listPanel, width - 166f, itemY + FallbackItemHeight * 0.5f, 64f, upLabel, () =>
                    {
                        var next = LocalizationFallbackPolicy.Move(GetPendingValue(Option), itemIndex, -1);
                        SetPendingValue(Option, next);
                        RebuildAll(parent);
                    });
                }

                if (editable && i + 1 < tokens.Length)
                {
                    AddButton(listPanel, width - 96f, itemY + FallbackItemHeight * 0.5f, 64f, downLabel, () =>
                    {
                        var next = LocalizationFallbackPolicy.Move(GetPendingValue(Option), itemIndex, 1);
                        SetPendingValue(Option, next);
                        RebuildAll(parent);
                    });
                }
            }
        }
    }

    private sealed record GroupRow(string Title) : PageRow(GroupHeight)
    {
        public override void Build(RectTransform parent, float y, float width)
        {
            string translated = OptionRuntime.ResolveLabel(Title);
            UiPageLayout.CreateSectionHeader(parent, translated, 12f, y + 2f, width - 20f, "dspcore-option-group");
        }
    }

    private sealed record LayoutExportRow() : PageRow(RowHeight)
    {
        public override void Build(RectTransform parent, float y, float width)
        {
            const float buttonWidth = 210f;
            if (UiLayoutRuntime.PreviewEnabled)
            {
                AddButton(parent, 12f, y + RowHeight * 0.5f, buttonWidth,
                    OptionText.ReloadPanel.Translate(), UiLayoutRuntime.Reload);
            }
            else
            {
                UiPageLayout.AddCenteredText(parent, OptionText.LayoutEditor, UiPageLayout.BodyFontSize, UiTextTone.Body,
                    TextAnchor.MiddleLeft, 12f, y, width - buttonWidth - 28f, RowHeight, "dspcore-layout-editor", wrap: true);
            }
            AddButton(parent, width - buttonWidth, y + RowHeight * 0.5f, buttonWidth,
                OptionText.ExportLayout.Translate(), LayoutSnapshotExporter.ExportAndOpenFolder);
        }
    }

    private sealed record ButtonRow(OptionDescriptor Option) : PageRow(RowHeight)
    {
        public override void Build(RectTransform parent, float y, float width)
        {
            var window = activeWindow;
            AddButton(parent, 12f, y + RowHeight * 0.5f, Math.Min(ControlWidth, width - 24f),
                OptionRuntime.ResolveLabel(Option.DisplayName), () =>
                {
                    if (ReferenceEquals(window, activeWindow) && parent && parent.gameObject.activeInHierarchy)
                        DspCore.Options.InvokeButton(Option);
                });
        }
    }

    private sealed record OptionRow(OptionDescriptor Option, float RowHeightValue) : PageRow(RowHeightValue)
    {
        public override void Build(RectTransform parent, float y, float width)
        {
            var displayName = Option.DisplayName ?? Option.Key;
            displayName = OptionRuntime.ResolveLabel(displayName);
            float labelW = Math.Min(LabelWidth, width - ControlWidth - (Option.CanReset ? ResetWidth + 24f : 16f));
            UiPageLayout.AddCenteredText(parent, displayName, UiPageLayout.BodyFontSize, UiTextTone.Body,
                TextAnchor.MiddleLeft, 12f, y, Math.Max(140f, labelW), RowHeight, "dspcore-option-label", wrap: true);
            var tooltip = OptionRuntime.ResolveTooltip(Option);
            if (tooltip != null)
            {
                tooltip = OptionRuntime.ResolveLabel(tooltip);
                float tooltipHeight = Math.Max(TooltipLineHeight, RowHeightValue - RowHeight);
                UiPageLayout.AddCenteredText(parent, tooltip, UiPageLayout.HintFontSize, UiTextTone.Muted,
                    TextAnchor.MiddleLeft, 12f, y + RowHeight - 4f, Math.Max(140f, labelW), tooltipHeight, "dspcore-option-tooltip", wrap: true);
            }

            BuildControl(parent, y + RowHeight * 0.5f, width);
            if (Option.CanReset && OptionRuntime.IsEditable(Option))
            {
                AddButton(parent, width - ResetWidth, y + RowHeight * 0.5f, ResetWidth, OptionText.Reset.Translate(), () =>
                {
                    SetPendingValue(Option, Option.DefaultValue);
                    RebuildAll(parent);
                });
            }
        }

        private void BuildControl(RectTransform parent, float middleY, float width)
        {
            float rightReserve = Option.CanReset ? ResetWidth + 16f : 8f;
            float controlX = Math.Max(160f, Math.Min(LabelWidth + 20f, width - ControlWidth - rightReserve));
            bool editable = OptionRuntime.IsEditable(Option);
            if (Option.Kind == OptionValueKind.Bool)
            {
                bool current = bool.TryParse(GetPendingValue(Option), out var value)
                    ? value
                    : bool.TryParse(Option.DefaultValue, out value) && value;
                var checkBox = UiCheckBox.CreateCheckBox(parent, controlX, middleY, current, string.Empty, UiPageLayout.BodyFontSize);
                checkBox.SetEnable(editable);
                if (editable)
                {
                    checkBox.OnChecked += value => SetPendingValue(Option, value.ToString());
                }

                return;
            }

            if (Option.Kind == OptionValueKind.Enum && OptionRuntime.HasChoices(Option))
            {
                var current = GetPendingValue(Option);
                var selected = OptionRuntime.FindChoiceIndex(Option, current);
                if (selected < 0)
                {
                    selected = Math.Max(0, OptionRuntime.FindChoiceIndex(Option, Option.DefaultValue));
                }

                var choiceCount = OptionRuntime.ResolveChoiceCount(Option);
                var combo = UiComboBox.CreateComboBox(parent, controlX, middleY)
                    .WithItems(OptionRuntime.ResolveChoiceLabels(Option))
                    .WithIndex(selected)
                    .WithSize(ControlWidth, 0f)
                    .WithFontSize(UiPageLayout.BodyFontSize);
                combo.SetEditable(editable);
                if (editable)
                {
                    combo.WithOnSelChanged(index =>
                    {
                        if ((uint)index < (uint)choiceCount)
                        {
                            SetPendingValue(Option, OptionRuntime.ResolveChoiceValue(Option, index));
                        }
                    });
                }

                return;
            }

            if ((Option.Kind == OptionValueKind.IntRange || Option.Kind == OptionValueKind.FloatRange || Option.Kind == OptionValueKind.DoubleRange) &&
                Option.Minimum.HasValue &&
                Option.Maximum.HasValue)
            {
                BuildRange(parent, controlX, middleY, editable);
                return;
            }

            var input = CreateInput(parent, controlX, middleY, ControlWidth, GetPendingValue(Option));
            input.interactable = editable;
            if (editable)
            {
                var window = activeWindow;
                input.onEndEdit.AddListener(value =>
                {
                    if (!ReferenceEquals(window, activeWindow)) return;
                    if (!IsValid(Option.Kind, value))
                    {
                        input.text = GetPendingValue(Option);
                        return;
                    }

                    SetPendingValue(Option, value);
                });
            }
        }

        private void BuildRange(RectTransform parent, float controlX, float middleY, bool editable)
        {
            NormalizeRangeBounds(Option.Minimum.GetValueOrDefault(), Option.Maximum.GetValueOrDefault(), out var minimum, out var maximum);
            var value = ReadRangeValue(Option, minimum, maximum);
            var fallbackFormat = Option.Kind == OptionValueKind.IntRange ? "F0" : "0.###";
            var labelFormat = OptionRuntime.ResolveFormat(Option, fallbackFormat);
            var slider = UiSlider.CreateSlider(parent, controlX, middleY, value, minimum, maximum, labelFormat, ControlWidth);
            slider.SetLabelText(OptionRuntime.FormatNumber(Option, value, fallbackFormat));
            slider.SetEnable(editable);
            if (!editable)
            {
                return;
            }

            bool updatingRange = false;
            slider.OnValueChanged += current =>
            {
                if (updatingRange) return;
                updatingRange = true;
                try
                {
                    var stepped = ApplyStep(current, Option.Step.GetValueOrDefault(), minimum, maximum);
                    if (!Mathf.Approximately(stepped, slider.Value))
                    {
                        slider.Value = stepped;
                    }

                    if (Option.Kind == OptionValueKind.IntRange)
                    {
                        var text = Mathf.RoundToInt(stepped).ToString(CultureInfo.InvariantCulture);
                        SetPendingValue(Option, text);
                        slider.SetLabelText(OptionRuntime.FormatNumber(Option, Mathf.RoundToInt(stepped), fallbackFormat));
                        return;
                    }

                    SetPendingValue(Option, stepped.ToString(CultureInfo.InvariantCulture));
                    slider.SetLabelText(OptionRuntime.FormatNumber(Option, stepped, fallbackFormat));
                }
                finally
                {
                    updatingRange = false;
                }
            };
        }
    }

    private static void RebuildAll(RectTransform node)
    {
        var root = node;
        while (root != null && root.name != PageObjectName)
        {
            root = root.parent as RectTransform;
        }

        if (root == null)
        {
            return;
        }

        var host = root.GetComponent<UiOptionPageHost>();
        host?.Rebuild(root);
    }

    private static InputField CreateInput(RectTransform parent, float x, float y, float width, string text)
    {
        var input = UnityEngine.Object.Instantiate(UIRoot.instance.uiGame.stationWindow.nameInput, parent, false);
        input.gameObject.name = "dspcore-option-input";
        var button = input.GetComponent<UIButton>();
        if (button != null)
        {
            UnityEngine.Object.DestroyImmediate(button);
        }

        foreach (var trigger in input.GetComponentsInChildren<UnityEngine.UI.Youthcat.TextEventTrigger>(true))
        {
            if (trigger != null)
            {
                UnityEngine.Object.DestroyImmediate(trigger);
            }
        }

        var image = input.GetComponent<Image>();
        if (image != null)
        {
            image.color = new Color(1f, 1f, 1f, 0.05f);
        }

        var rect = input.transform as RectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
        input.text = text;
        input.textComponent.fontSize = UiPageLayout.BodyFontSize;
        input.onValueChanged.RemoveAllListeners();
        input.onEndEdit.RemoveAllListeners();
        return input;
    }

    private static void AddButton(RectTransform parent, float x, float y, float width, string text, UnityAction onClick)
    {
        var button = UnityEngine.Object.Instantiate(UIRoot.instance.uiGame.statWindow.performancePanelUI.cpuActiveButton, parent, false);
        button.gameObject.name = "dspcore-option-button";
        var rect = button.transform as RectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
        UiButtonCloneCleanup.Sanitize(button.gameObject);
        button.CloseTip();
        button.tips = new UIButton.TipSettings();
        var label = button.transform.Find("button-text")?.GetComponent<Text>();
        if (label != null) label.text = text;
        button.button.onClick.AddListener(onClick);
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    private static bool TryParseFiniteFloat(string value)
    {
        return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && IsFinite(parsed);
    }

    private static bool TryParseFiniteDouble(string value)
    {
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) && IsFinite(parsed);
    }

    private static void NormalizeRangeBounds(float minimum, float maximum, out float safeMinimum, out float safeMaximum)
    {
        safeMinimum = IsFinite(minimum) ? minimum : 0f;
        safeMaximum = IsFinite(maximum) && maximum >= safeMinimum ? maximum : safeMinimum;
    }

    private static float ReadRangeValue(OptionDescriptor option, float inputMinimum, float inputMaximum)
    {
        NormalizeRangeBounds(inputMinimum, inputMaximum, out var minimum, out var maximum);
        var text = GetPendingValue(option);
        if (!TryParseFiniteFloat(text))
        {
            if (!TryParseFiniteFloat(option.DefaultValue))
            {
                return minimum;
            }
        }

        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value);
        if (!IsFinite(value))
        {
            float.TryParse(option.DefaultValue, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
        return Math.Min(maximum, Math.Max(minimum, IsFinite(value) ? value : minimum));
    }

    private static float ApplyStep(float value, float step, float inputMinimum, float inputMaximum)
    {
        NormalizeRangeBounds(inputMinimum, inputMaximum, out var minimum, out var maximum);
        if (!IsFinite(value)) value = minimum;
        if (IsFinite(step) && step > 0f)
        {
            value = minimum + Mathf.Round((value - minimum) / step) * step;
        }

        return Math.Min(maximum, Math.Max(minimum, value));
    }

    private static bool IsValid(OptionValueKind kind, string value)
    {
        return kind switch
        {
            OptionValueKind.Int or OptionValueKind.IntRange => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
            OptionValueKind.Float or OptionValueKind.FloatRange => TryParseFiniteFloat(value),
            OptionValueKind.Double or OptionValueKind.DoubleRange => TryParseFiniteDouble(value),
            _ => true
        };
    }
}

internal static class OptionPageRuntimePatches
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIOptionWindow), "_OnCreate")]
    private static void OnCreatePrefix()
    {
        KeyBindRuntime.EnsureRegisteredToVanilla();
    }

    // 打开时控件模板才已就绪，创建窗口时仅注册快捷键。
    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIOptionWindow), "_OnOpen")]
    private static void OnOpen(UIOptionWindow __instance)
    {
        KeyBindRuntime.EnsureRuntimeArrays();
        OptionPageRuntime.EnsurePage(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIOptionWindow), "OnTabButtonClick")]
    private static void OnTabButtonClick(UIOptionWindow __instance)
    {
        OptionPageRuntime.ApplyVisibility(__instance);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIOptionWindow), nameof(UIOptionWindow.OnApplyClick))]
    private static void OnApply(UIOptionWindow __instance)
    {
        if (__instance.applyButton.button.interactable)
        {
            OptionPageRuntime.SaveOptions(__instance);
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIOptionWindow), "_OnClose")]
    private static void OnClose(UIOptionWindow __instance)
    {
        OptionPageRuntime.DiscardOptions(__instance);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(UIRoot), "_OnDestroy")]
    private static void OnRootDestroy(UIRoot __instance)
    {
        OptionPageRuntime.ReleaseRoot(__instance);
    }
}
