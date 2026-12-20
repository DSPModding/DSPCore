#nullable disable
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DSPCore;

/// <summary>
/// 描述双轴导航面板（原版统计窗 P 面板风格）内的单个子页面及其构建与刷新回调。
/// Describes a single subpage inside a dual-axis navigation window along with its build and update callbacks.
/// </summary>
public sealed class UiDualNavPage
{
    /// <summary>
    /// 创建双轴导航子页面描述。
    /// Creates a dual-axis navigation subpage descriptor.
    /// </summary>
    public UiDualNavPage(string categoryName, string subpageName, Action<UiWindow, RectTransform> build, Action update = null)
    {
        CategoryName = categoryName ?? string.Empty;
        SubpageName = subpageName ?? string.Empty;
        Build = build ?? throw new ArgumentNullException(nameof(build));
        Update = update;
    }

    /// <summary>所属顶部分类名称或本地化键。Owning top category name or localization key.</summary>
    public string CategoryName { get; }

    /// <summary>左侧子页面名称或本地化键。Left subpage name or localization key.</summary>
    public string SubpageName { get; }

    /// <summary>首次进入该子页时调用的构建回调。Lazy UI build callback invoked when the subpage is first shown.</summary>
    public Action<UiWindow, RectTransform> Build { get; }

    /// <summary>该子页处于激活状态时的每帧刷新回调。Per-frame update callback while the subpage is active.</summary>
    public Action Update { get; }
}

/// <summary>
/// 描述双轴导航面板的一个顶部分类及其下属子页面列表。
/// Describes a top-level category and its subpages inside a dual-axis navigation window.
/// </summary>
public sealed class UiDualNavCategory
{
    /// <summary>
    /// 创建双轴导航顶部分类描述。
    /// Creates a dual-axis navigation top category descriptor.
    /// </summary>
    public UiDualNavCategory(string categoryName, IReadOnlyList<UiDualNavPage> pages)
    {
        CategoryName = categoryName ?? string.Empty;
        Pages = pages ?? Array.Empty<UiDualNavPage>();
    }

    /// <summary>顶部分类名称或本地化键。Top category name or localization key.</summary>
    public string CategoryName { get; }

    /// <summary>该分类下的子页面集合。Subpages under this category.</summary>
    public IReadOnlyList<UiDualNavPage> Pages { get; }
}

/// <summary>
/// 原版统计面板（P 面板）风格的可复用双轴导航窗口基类：顶部一级分类栏 + 左侧二级子页栏 + 标准深色内容区。
/// Reusable vanilla statistics-window style base class with dual-axis top-category and left-subpage navigation.
/// </summary>
public abstract class UiDualNavWindow : UiWindow
{
    private readonly struct ButtonPose
    {
        public readonly Vector2 AnchorMin;
        public readonly Vector2 AnchorMax;
        public readonly Vector2 Pivot;
        public readonly Vector2 AnchoredPosition;
        public readonly Vector2 SizeDelta;
        public readonly Vector3 LocalScale;
        public readonly Quaternion LocalRotation;

        public ButtonPose(RectTransform rect)
        {
            AnchorMin = rect.anchorMin;
            AnchorMax = rect.anchorMax;
            Pivot = rect.pivot;
            AnchoredPosition = rect.anchoredPosition;
            SizeDelta = rect.sizeDelta;
            LocalScale = rect.localScale;
            LocalRotation = rect.localRotation;
        }

        public void ApplyTo(RectTransform rect)
        {
            rect.anchorMin = AnchorMin;
            rect.anchorMax = AnchorMax;
            rect.pivot = Pivot;
            rect.anchoredPosition = AnchoredPosition;
            rect.sizeDelta = SizeDelta;
            rect.localScale = LocalScale;
            rect.localRotation = LocalRotation;
        }
    }

    private sealed class DragWindowForwarder : MonoBehaviour, IDragHandler, IPointerDownHandler, IPointerUpHandler
    {
        private const float DragThresholdPixels = 5f;
        private RectTransform windowRect;
        private bool pointerDown;
        private bool dragTriggered;

        public void Init(RectTransform window)
        {
            windowRect = window;
            pointerDown = false;
            dragTriggered = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            pointerDown = true;
            dragTriggered = false;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pointerDown = false;
            dragTriggered = false;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (windowRect == null) return;
            if (pointerDown && !dragTriggered)
            {
                float sqrDist = (eventData.position - eventData.pressPosition).sqrMagnitude;
                if (sqrDist >= DragThresholdPixels * DragThresholdPixels)
                {
                    dragTriggered = true;
                    eventData.eligibleForClick = false;
                }
            }

            float scale = windowRect.parent != null && windowRect.parent.lossyScale.x > 0f
                ? windowRect.parent.lossyScale.x
                : 1f;
            windowRect.anchoredPosition += eventData.delta / scale;
        }
    }

    private const float TopCategoryBaseX = 10f;
    private const float TopCategoryBaseY = 0f;

    private RectTransform windowTrans;
    private RectTransform contentRootContainer;
    private readonly List<UIButton> topCategoryButtons = [];
    private readonly List<UIButton> leftSubpageButtons = [];
    private readonly Dictionary<UIButton, Action<int>> uiButtonClickHandlers = [];
    private readonly Dictionary<int, int> lastSelectedSubpageByCategory = [];

    private int selectedTopCategoryIndex = -1;
    private int selectedSubpageIndex = -1;
    private RectTransform currentPageContent;
    private UiDualNavPage currentPage;

    private RectTransform nativeVerticalTab;
    private RectTransform nativeHorizontalTab;
    private RectTransform headerCategoryHost;
    private RectTransform contentPanelHost;
    private readonly List<UIButton> nativeHorizontalButtonSlots = [];
    private readonly List<UIButton> nativeVerticalButtonSlots = [];
    private readonly List<UIButton> nativeLeftSubpageButtonSlots = [];
    private readonly List<ButtonPose> nativeLeftSubpageButtonPoses = [];
    private UIButton nativeTopCategoryTemplateButton;
    private UIButton nativeTopCategoryHighlightStyleTemplateButton;
    private ButtonPose nativeTopCategoryTemplatePose;
    private bool hasNativeTopCategoryTemplatePose;
    private float nativeHorizontalTabOriginalHeight;
    private readonly Dictionary<(string Category, string Page), RectTransform> pageRoots = new();

    /// <summary>内容深色底板宽度（默认 1102）。Dark canvas width inside the dual-navigation window (default 1102).</summary>
    protected virtual float ContentAreaWidth => 1102f;

    /// <summary>内容深色底板高度（默认 787）。Dark canvas height inside the dual-navigation window (default 787).</summary>
    protected virtual float ContentAreaHeight => 787f;

    /// <summary>设计基准区四边内边距（默认 10，对应 1082x767 设计区）。Outer inset around the design root (default 10).</summary>
    protected virtual float ContentGap => 10f;

    /// <summary>顶部一级分类按钮宽度（默认 150）。Width of each top category navigation button (default 150).</summary>
    protected virtual float TopCategoryButtonWidth => 150f;

    /// <summary>
    /// 提供顶部分类与子页面定义列表。
    /// Returns the ordered list of top categories and their subpages.
    /// </summary>
    protected abstract IReadOnlyList<UiDualNavCategory> GetCategories();

    /// <summary>
    /// 当某个子页面显示（含首次构建后）时触发，供子类执行额外页面适配。
    /// Called whenever a subpage is shown (including after lazy creation) for optional subclass hooks.
    /// </summary>
    protected virtual void OnPageShown(UiDualNavPage page, RectTransform pageRoot, RectTransform designRoot)
    {
    }

    /// <summary>
    /// 当前窗口主体的 RectTransform。
    /// Root RectTransform of the dual-navigation window shell.
    /// </summary>
    protected RectTransform ShellRect => windowTrans;

    /// <summary>
    /// 刷新顶部分类与当前分类的左侧子页导航按钮。
    /// Refreshes top category and left subpage navigation buttons.
    /// </summary>
    public void RefreshNavigation()
    {
        ConfigureTopCategoryButtons();
        if (selectedTopCategoryIndex >= 0)
        {
            RefreshLeftSubpages();
        }
    }

    /// <summary>
    /// 读取当前激活页面的顶部分类名与子页面名。
    /// Gets the currently active top category and subpage route names.
    /// </summary>
    public bool TryGetCurrentPageRoute(out string categoryName, out string subpageName)
    {
        categoryName = null;
        subpageName = null;
        var categories = GetCategories() ?? Array.Empty<UiDualNavCategory>();
        if (selectedTopCategoryIndex < 0 || selectedTopCategoryIndex >= categories.Count) return false;
        var pages = categories[selectedTopCategoryIndex].Pages;
        if (selectedSubpageIndex < 0 || selectedSubpageIndex >= pages.Count) return false;
        categoryName = categories[selectedTopCategoryIndex].CategoryName;
        subpageName = pages[selectedSubpageIndex].SubpageName;
        return true;
    }

    /// <summary>
    /// 跳转到指定顶部分类与子页面。
    /// Navigates directly to the specified top category and subpage.
    /// </summary>
    public bool JumpToPage(string categoryName, string subpageName)
    {
        if (string.IsNullOrEmpty(categoryName) || string.IsNullOrEmpty(subpageName)) return false;
        var categories = GetCategories() ?? Array.Empty<UiDualNavCategory>();
        if (!UiWindowRules.TryFindGroupSubpage(
                categories.Count,
                i => categories[i].CategoryName,
                _ => 0,
                i => categories[i].Pages.Count,
                (i, p) => categories[i].Pages[p].SubpageName,
                categoryName,
                subpageName,
                out int categoryIndex,
                out int pageIndex))
        {
            return false;
        }

        OnTopCategoryClick(categoryIndex);
        OnSubpageClick(pageIndex);
        return true;
    }

    /// <summary>
    /// 跳转到指定顶部分类及其第 internalPageIndex 个子页。
    /// Navigates to the specified top category and subpage index.
    /// </summary>
    public void JumpToCategory(string categoryName, int internalPageIndex = 0)
    {
        var categories = GetCategories() ?? Array.Empty<UiDualNavCategory>();
        for (int i = 0; i < categories.Count; i++)
        {
            if (categories[i].CategoryName != categoryName) continue;
            OnTopCategoryClick(i);
            var pages = categories[i].Pages;
            if (internalPageIndex >= 0 && internalPageIndex < pages.Count)
            {
                OnSubpageClick(internalPageIndex);
            }
            return;
        }
    }

    internal RectTransform VisiblePanelRoot => windowTrans != null ? windowTrans : (RectTransform)transform;

    /// <summary>创建窗口使用的界面节点。Creates the window's UI nodes.</summary>
    protected override void _OnCreate()
    {
        RectTransform host = GetComponent<RectTransform>();
        windowTrans = host;
        UIStatisticsWindow source = UIRoot.instance?.uiGame?.statWindow;
        if (source != null)
        {
            transform.Find("panel-bg")?.gameObject.SetActive(false);
            transform.Find("shadow")?.gameObject.SetActive(false);
            host.SetParent(source.transform.parent, false);
            host.anchoredPosition = Vector2.zero;
            var stat = Instantiate(source, host);
            windowTrans = stat.GetComponent<RectTransform>();
            CaptureNativeNavigationButtons(stat);
            if (stat.verticalTab != null) nativeVerticalTab = stat.verticalTab.GetComponent<RectTransform>();
            if (stat.horizontalTab != null)
            {
                nativeHorizontalTab = stat.horizontalTab.GetComponent<RectTransform>();
                nativeHorizontalTabOriginalHeight = nativeHorizontalTab != null ? nativeHorizontalTab.rect.height : 0f;
            }

            HideNativeElements(stat);
            DestroyImmediate(stat);
            SetTitle(LayoutTitle);
            windowTrans.gameObject.SetActive(true);
        }

        var btn = windowTrans.Find("panel-bg")?.gameObject.GetComponentInChildren<Button>(true);
        if (btn)
        {
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(Close);
        }

        CreateContainerSkeleton();
        ConfigureTopCategoryButtons();
        gameObject.SetActive(false);
    }

    /// <summary>初始化窗口状态。Initializes the window state.</summary>
    protected override bool _OnInit()
    {
        if (!base._OnInit()) return false;
        if (windowTrans != null && !HasLayoutSize)
        {
            windowTrans.anchorMin = new Vector2(0.5f, 0.5f);
            windowTrans.anchorMax = new Vector2(0.5f, 0.5f);
            windowTrans.pivot = new Vector2(0.5f, 0.5f);
            windowTrans.anchoredPosition = Vector2.zero;
        }
        return true;
    }

    /// <summary>打开窗口时刷新内容。Refreshes the contents when the window opens.</summary>
    protected override void _OnOpen()
    {
        if (!HasLayoutSize) ApplyDualNavWindowSize();
        ConfigureTopCategoryButtons();
        if (selectedTopCategoryIndex == -1 && topCategoryButtons.Count > 0)
        {
            OnTopCategoryClick(0);
        }
        else
        {
            RefreshLeftSubpages();
        }
    }

    /// <summary>更新已打开窗口的显示状态。Updates the open window's presentation.</summary>
    protected override void _OnUpdate()
    {
        base._OnUpdate();
        if (currentPage != null && currentPageContent != null && currentPageContent.gameObject.activeSelf)
        {
            currentPage.Update?.Invoke();
        }
    }

    /// <summary>销毁窗口时清理引用。Releases references when the window is destroyed.</summary>
    protected override void _OnDestroy()
    {
        topCategoryButtons.Clear();
        leftSubpageButtons.Clear();
        foreach (var pair in uiButtonClickHandlers)
        {
            if (pair.Key != null) pair.Key.onClick -= pair.Value;
        }
        uiButtonClickHandlers.Clear();
        pageRoots.Clear();
        nativeHorizontalButtonSlots.Clear();
        nativeVerticalButtonSlots.Clear();
        nativeLeftSubpageButtonSlots.Clear();
        nativeLeftSubpageButtonPoses.Clear();
        nativeTopCategoryTemplateButton = null;
        nativeTopCategoryHighlightStyleTemplateButton = null;
        hasNativeTopCategoryTemplatePose = false;
        contentRootContainer = null;
        windowTrans = null;
        currentPageContent = null;
        currentPage = null;
        base._OnDestroy();
    }

    private void CreateContainerSkeleton()
    {
        RectTransform host = contentPanelHost ?? windowTrans?.Find("panel-bg") as RectTransform;
        if (host == null) return;

        contentRootContainer = CreateContainerRect("stat-content-root", host, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one);
        contentRootContainer.anchorMin = new Vector2(0f, 1f);
        contentRootContainer.anchorMax = new Vector2(0f, 1f);
        contentRootContainer.pivot = new Vector2(0f, 1f);
        contentRootContainer.sizeDelta = new Vector2(ContentAreaWidth, ContentAreaHeight);
        contentRootContainer.anchoredPosition = Vector2.zero;
        contentRootContainer.SetAsLastSibling();
    }

    private RectTransform GetOrCreateDesignRoot(RectTransform pageRoot)
    {
        if (pageRoot == null) return null;
        if (pageRoot.Find("stat-design-root") is RectTransform existing) return existing;
        return CreateContainerRect("stat-design-root", pageRoot,
            new Vector2(ContentGap, ContentGap), new Vector2(-ContentGap, -ContentGap), Vector2.zero, Vector2.one);
    }

    private void ApplyDualNavWindowSize()
    {
        if (windowTrans == null) return;
        RectTransform statRect = UIRoot.instance?.uiGame?.statWindow?.GetComponent<RectTransform>();
        Vector2 size = statRect != null && statRect.sizeDelta.x > 0f && statRect.sizeDelta.y > 0f
            ? statRect.sizeDelta
            : new Vector2(1366f, 768f);
        windowTrans.sizeDelta = size;
    }

    private void CaptureNativeNavigationButtons(UIStatisticsWindow stat)
    {
        nativeHorizontalButtonSlots.Clear();
        nativeVerticalButtonSlots.Clear();
        nativeLeftSubpageButtonSlots.Clear();
        nativeLeftSubpageButtonPoses.Clear();

        AddSlot(nativeHorizontalButtonSlots, stat.horMilUIBtn);
        AddSlot(nativeHorizontalButtonSlots, stat.horDashUIBtn);
        AddSlot(nativeHorizontalButtonSlots, stat.horProUIBtn);
        AddSlot(nativeHorizontalButtonSlots, stat.horPowUIBtn);
        AddSlot(nativeHorizontalButtonSlots, stat.horResUIBtn);
        AddSlot(nativeHorizontalButtonSlots, stat.horDysUIBtn);
        AddSlot(nativeHorizontalButtonSlots, stat.horKilUIBtn);
        AddSlot(nativeHorizontalButtonSlots, stat.horAchUIBtn);
        AddSlot(nativeHorizontalButtonSlots, stat.horPrpUIBtn);
        AddSlot(nativeHorizontalButtonSlots, stat.horPrfUIBtn);

        AddSlot(nativeVerticalButtonSlots, stat.verMilUIBtn);
        AddSlot(nativeVerticalButtonSlots, stat.verProUIBtn);
        AddSlot(nativeVerticalButtonSlots, stat.verPowUIBtn);
        AddSlot(nativeVerticalButtonSlots, stat.verResUIBtn);
        AddSlot(nativeVerticalButtonSlots, stat.verDysUIBtn);
        AddSlot(nativeVerticalButtonSlots, stat.verAchUIBtn);
        AddSlot(nativeVerticalButtonSlots, stat.verPrpUIBtn);
        AddSlot(nativeVerticalButtonSlots, stat.verPrfUIBtn);

        AddSlot(nativeLeftSubpageButtonSlots, stat.horMilUIBtn);
        AddSlot(nativeLeftSubpageButtonSlots, stat.horProUIBtn);
        AddSlot(nativeLeftSubpageButtonSlots, stat.horPowUIBtn);
        AddSlot(nativeLeftSubpageButtonSlots, stat.horResUIBtn);
        AddSlot(nativeLeftSubpageButtonSlots, stat.horDysUIBtn);
        AddSlot(nativeLeftSubpageButtonSlots, stat.horKilUIBtn);
        AddSlot(nativeLeftSubpageButtonSlots, stat.horPrfUIBtn);
        AddSlot(nativeLeftSubpageButtonSlots, stat.horAchUIBtn);
        AddSlot(nativeLeftSubpageButtonSlots, stat.horPrpUIBtn);

        foreach (var button in nativeLeftSubpageButtonSlots)
        {
            RectTransform rect = button?.GetComponent<RectTransform>();
            if (rect != null) nativeLeftSubpageButtonPoses.Add(new ButtonPose(rect));
        }

        nativeTopCategoryTemplateButton = stat.horDashUIBtn ?? (nativeHorizontalButtonSlots.Count > 0 ? nativeHorizontalButtonSlots[0] : null);
        nativeTopCategoryHighlightStyleTemplateButton = stat.horMilUIBtn ?? (nativeLeftSubpageButtonSlots.Count > 0 ? nativeLeftSubpageButtonSlots[0] : null);

        RectTransform templateRect = nativeTopCategoryTemplateButton?.GetComponent<RectTransform>();
        if (templateRect != null)
        {
            nativeTopCategoryTemplatePose = new ButtonPose(templateRect);
            hasNativeTopCategoryTemplatePose = true;
        }
    }

    private void HideNativeElements(UIStatisticsWindow stat)
    {
        Transform panelBg = stat.transform.Find("panel-bg");
        if (panelBg != null)
        {
            string[] toHide = ["name-text", "inf-text", "tab-line", "tab-line-v", "dashboard-text"];
            foreach (var name in toHide)
            {
                panelBg.Find(name)?.gameObject.SetActive(false);
            }

            headerCategoryHost = windowTrans;
            contentPanelHost = ResolveContentPanelHost(stat, panelBg as RectTransform);
        }

        bool reuseProduct = contentPanelHost != null && stat.productPanel != null &&
                            (contentPanelHost == stat.productPanel.transform || contentPanelHost.IsChildOf(stat.productPanel.transform));
        if (stat.productPanel) stat.productPanel.SetActive(reuseProduct);
        if (stat.powerPanel) stat.powerPanel.SetActive(false);
        if (stat.researchPanel) stat.researchPanel.SetActive(false);
        if (stat.dysonPanel) stat.dysonPanel.SetActive(false);
        if (stat.killPanel) stat.killPanel.SetActive(false);
        if (stat.performancePanel) stat.performancePanel.SetActive(false);

        if (stat.powerDetailPanel) stat.powerDetailPanel.gameObject.SetActive(false);
        if (stat.dysonDetailPanel) stat.dysonDetailPanel.gameObject.SetActive(false);
        if (stat.performancePanelUI) stat.performancePanelUI.gameObject.SetActive(false);
        if (stat.achievementPanelUI) stat.achievementPanelUI.gameObject.SetActive(false);
        if (stat.milestonePanelUI) stat.milestonePanelUI.gameObject.SetActive(false);
        if (stat.propertyPanelUI) stat.propertyPanelUI.gameObject.SetActive(false);

        GameObject[] controls = {
            stat.productSortBox?.gameObject, stat.productTimeBox?.gameObject, stat.productAstroBox?.gameObject,
            stat.powerTimeBox?.gameObject, stat.powerAstroBox?.gameObject, stat.researchTimeBox?.gameObject,
            stat.researchAstroBox?.gameObject, stat.dysonTimeBox?.gameObject, stat.dysonAstroBox?.gameObject,
            stat.killSortBox?.gameObject, stat.killTimeBox?.gameObject, stat.killAstroBox?.gameObject,
            stat.productNameInputField?.gameObject, stat.filterTagGo, stat.newFeatureGo,
            stat.favoriteFilter1?.gameObject, stat.favoriteFilter2?.gameObject, stat.favoriteFilter3?.gameObject,
            stat.favoriteFilter4?.gameObject, stat.favoriteFilter5?.gameObject, stat.favoriteFilter6?.gameObject,
            stat.killFavoriteFilter1?.gameObject, stat.killFavoriteFilter2?.gameObject, stat.killFavoriteFilter3?.gameObject
        };
        foreach (var c in controls) if (c) c.SetActive(false);

        Transform productBg = panelBg?.Find("product-bg");
        if (productBg != null) DisableChildren(productBg);

        if (stat.horizontalTab != null) stat.horizontalTab.SetActive(true);
        if (stat.verticalTab != null) stat.verticalTab.SetActive(false);
    }

    private RectTransform ResolveContentPanelHost(UIStatisticsWindow stat, RectTransform panelBg)
    {
        if (panelBg == null) return null;
        RectTransform nativeShell = stat?.productPanel?.GetComponent<RectTransform>() ?? stat?.scrollViewportRect?.parent as RectTransform;
        if (nativeShell != null)
        {
            nativeShell.SetParent(panelBg, false);
            nativeShell.gameObject.SetActive(true);
            stat.scrollContentRect?.gameObject.SetActive(false);
            stat.killScrollContentRect?.gameObject.SetActive(false);
            stat.scrollVbarRect?.gameObject.SetActive(false);
            stat.killScrollVbarRect?.gameObject.SetActive(false);
            stat.productEntry?.gameObject.SetActive(false);
            stat.killEntry?.gameObject.SetActive(false);
            stat.powerEntry?.gameObject.SetActive(false);
            stat.researchEntry?.gameObject.SetActive(false);
            stat.dysonEntry1?.gameObject.SetActive(false);
            stat.dysonEntry2?.gameObject.SetActive(false);
            stat.dysonEntry3?.gameObject.SetActive(false);
            if (stat.scrollRect != null) stat.scrollRect.enabled = false;
            if (stat.killScrollRect != null) stat.killScrollRect.enabled = false;
            return nativeShell;
        }

        RectTransform fallback = CreateContainerRect("stat-content-panel-fallback", panelBg,
            new Vector2(236f, 60f), new Vector2(-36f, -120f), Vector2.zero, Vector2.one);
        fallback.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.62f);
        return fallback;
    }

    private void ConfigureTopCategoryButtons()
    {
        var categories = GetCategories() ?? Array.Empty<UiDualNavCategory>();
        if (categories.Count == 0)
        {
            foreach (var button in topCategoryButtons) if (button != null) button.gameObject.SetActive(false);
            selectedTopCategoryIndex = -1;
            RefreshLeftSubpages();
            return;
        }

        foreach (var slot in nativeHorizontalButtonSlots) slot?.gameObject.SetActive(false);
        EnsureTopCategoryButtonCapacity(categories.Count);
        if (topCategoryButtons.Count == 0) return;

        int visibleCount = Math.Min(categories.Count, topCategoryButtons.Count);
        for (int i = 0; i < visibleCount; i++)
        {
            int index = i;
            UIButton button = topCategoryButtons[i];
            button.gameObject.SetActive(true);
            RestoreImageTransitionTargets(button);
            ApplyTopCategoryTemplateStyle(button);
            NormalizeTopCategoryTextTransitions(button);
            if (button.button != null)
            {
                button.button.enabled = true;
                button.button.interactable = true;
            }
            BindButtonClick(button, () => OnTopCategoryClick(index));
            SetButtonLabelKeepStyle(button, categories[i].CategoryName);
            RestoreTopCategoryButtonPose(button, i);
            AttachDragForwarding(button);
        }

        for (int i = visibleCount; i < topCategoryButtons.Count; i++) topCategoryButtons[i]?.gameObject.SetActive(false);
        if (selectedTopCategoryIndex < 0 || selectedTopCategoryIndex >= visibleCount) selectedTopCategoryIndex = 0;
        UpdateHighlights(topCategoryButtons, selectedTopCategoryIndex);
    }

    private void EnsureTopCategoryButtonCapacity(int requiredCount)
    {
        if (nativeTopCategoryTemplateButton == null || headerCategoryHost == null) return;
        for (int i = topCategoryButtons.Count - 1; i >= 0; i--)
        {
            if (topCategoryButtons[i] == null) topCategoryButtons.RemoveAt(i);
        }
        while (topCategoryButtons.Count < requiredCount)
        {
            UIButton clone = Instantiate(nativeTopCategoryTemplateButton, headerCategoryHost);
            clone.name = $"stat-top-category-{topCategoryButtons.Count}";
            topCategoryButtons.Add(clone);
        }
        foreach (var slot in nativeHorizontalButtonSlots)
        {
            if (slot != null && !topCategoryButtons.Contains(slot)) slot.gameObject.SetActive(false);
        }
    }

    private void OnTopCategoryClick(int index)
    {
        var categories = GetCategories() ?? Array.Empty<UiDualNavCategory>();
        if (index < 0 || index >= categories.Count) return;

        bool changed = selectedTopCategoryIndex != index;
        if (changed && selectedTopCategoryIndex >= 0 && selectedSubpageIndex >= 0)
        {
            lastSelectedSubpageByCategory[selectedTopCategoryIndex] = selectedSubpageIndex;
        }
        selectedTopCategoryIndex = index;
        if (changed)
        {
            selectedSubpageIndex = lastSelectedSubpageByCategory.TryGetValue(index, out int remembered) ? remembered : 0;
        }

        RefreshLeftSubpages();
        UpdateHighlights(topCategoryButtons, selectedTopCategoryIndex);
    }

    private void RefreshLeftSubpages()
    {
        leftSubpageButtons.Clear();
        nativeHorizontalTab?.gameObject.SetActive(true);
        nativeVerticalTab?.gameObject.SetActive(false);
        foreach (var b in nativeVerticalButtonSlots) b?.gameObject.SetActive(false);
        foreach (var b in nativeLeftSubpageButtonSlots) b?.gameObject.SetActive(false);

        var categories = GetCategories() ?? Array.Empty<UiDualNavCategory>();
        if (selectedTopCategoryIndex < 0 || selectedTopCategoryIndex >= categories.Count)
        {
            currentPage = null;
            selectedSubpageIndex = -1;
            HideAllPageContent();
            return;
        }

        var pages = categories[selectedTopCategoryIndex].Pages;
        EnsureLeftButtonCapacity(pages.Count);
        int visibleCount = Math.Min(pages.Count, leftSubpageButtons.Count);
        for (int i = 0; i < visibleCount; i++)
        {
            int index = i;
            UIButton button = leftSubpageButtons[i];
            button.gameObject.SetActive(true);
            EnsureButtonRaycast(button);
            BindButtonClick(button, () => OnSubpageClick(index));
            SetButtonLabelKeepStyle(button, pages[i].SubpageName);
            RestoreLeftSubpageButtonPose(button, i);
        }

        for (int i = visibleCount; i < leftSubpageButtons.Count; i++) leftSubpageButtons[i]?.gameObject.SetActive(false);

        if (visibleCount > 0)
        {
            if (selectedSubpageIndex < 0 || selectedSubpageIndex >= visibleCount) selectedSubpageIndex = 0;
            OnSubpageClick(selectedSubpageIndex);
        }
        else
        {
            currentPage = null;
            HideAllPageContent();
        }

        AdjustHorizontalTabHeight(visibleCount);
        UpdateHighlights(leftSubpageButtons, selectedSubpageIndex);
    }

    private void EnsureLeftButtonCapacity(int requiredCount)
    {
        foreach (var slot in nativeLeftSubpageButtonSlots)
        {
            if (slot == null) continue;
            if (nativeHorizontalTab != null && slot.transform.parent != nativeHorizontalTab)
            {
                slot.transform.SetParent(nativeHorizontalTab, false);
            }
            leftSubpageButtons.Add(slot);
        }

        if (requiredCount <= leftSubpageButtons.Count || nativeHorizontalTab == null || leftSubpageButtons.Count == 0) return;
        UIButton template = leftSubpageButtons[0];
        while (leftSubpageButtons.Count < requiredCount)
        {
            UIButton clone = Instantiate(template, nativeHorizontalTab);
            clone.name = $"stat-left-subpage-{leftSubpageButtons.Count}";
            nativeLeftSubpageButtonSlots.Add(clone);
            leftSubpageButtons.Add(clone);
        }
    }

    private void OnSubpageClick(int index)
    {
        var categories = GetCategories() ?? Array.Empty<UiDualNavCategory>();
        if (selectedTopCategoryIndex < 0 || selectedTopCategoryIndex >= categories.Count) return;
        var pages = categories[selectedTopCategoryIndex].Pages;
        if (index < 0 || index >= pages.Count) return;

        selectedSubpageIndex = index;
        lastSelectedSubpageByCategory[selectedTopCategoryIndex] = index;
        UpdateHighlights(leftSubpageButtons, selectedSubpageIndex);
        ShowPageContent(pages[index]);
    }

    private void HideAllPageContent()
    {
        if (contentRootContainer != null)
        {
            for (int i = 0; i < contentRootContainer.childCount; i++)
            {
                contentRootContainer.GetChild(i)?.gameObject.SetActive(false);
            }
        }
        currentPageContent?.gameObject.SetActive(false);
    }

    private void ShowPageContent(UiDualNavPage page)
    {
        if (contentRootContainer == null) return;
        currentPageContent?.gameObject.SetActive(false);
        currentPage = page;

        string contentName = $"stat-content-{page.CategoryName}-{page.SubpageName}";
        var key = (page.CategoryName, page.SubpageName);
        pageRoots.TryGetValue(key, out var existing);
        RectTransform designRoot;
        if (existing == null)
        {
            currentPageContent = CreateContainerRect(contentName, contentRootContainer, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.one);
            designRoot = GetOrCreateDesignRoot(currentPageContent);
            page.Build(this, designRoot);
            pageRoots[key] = currentPageContent;
        }
        else
        {
            currentPageContent = existing;
            designRoot = GetOrCreateDesignRoot(currentPageContent);
        }

        if (currentPageContent != null)
        {
            currentPageContent.gameObject.SetActive(true);
            OnPageShown(page, currentPageContent, designRoot);
        }
    }

    private void RestoreTopCategoryButtonPose(UIButton button, int index)
    {
        if (button == null || !hasNativeTopCategoryTemplatePose) return;
        RectTransform rect = button.GetComponent<RectTransform>();
        if (rect == null) return;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(TopCategoryButtonWidth, nativeTopCategoryTemplatePose.SizeDelta.y);
        rect.localScale = nativeTopCategoryTemplatePose.LocalScale;
        rect.localRotation = nativeTopCategoryTemplatePose.LocalRotation;
        rect.anchoredPosition = new Vector2(TopCategoryBaseX + TopCategoryButtonWidth * index, TopCategoryBaseY);
    }

    private void RestoreLeftSubpageButtonPose(UIButton button, int index)
    {
        if (button == null) return;
        RectTransform rect = button.GetComponent<RectTransform>();
        if (rect != null && nativeLeftSubpageButtonPoses.Count > 0)
        {
            if (index < nativeLeftSubpageButtonPoses.Count)
            {
                nativeLeftSubpageButtonPoses[index].ApplyTo(rect);
            }
            else
            {
                ButtonPose template = nativeLeftSubpageButtonPoses[0];
                template.ApplyTo(rect);
                Vector2 step = nativeLeftSubpageButtonPoses.Count >= 2
                    ? nativeLeftSubpageButtonPoses[1].AnchoredPosition - nativeLeftSubpageButtonPoses[0].AnchoredPosition
                    : new Vector2(0f, -36f);
                rect.anchoredPosition = template.AnchoredPosition + step * index;
            }
        }
        LayoutElement stale = button.GetComponent<LayoutElement>();
        if (stale != null) Destroy(stale);
    }

    private void AdjustHorizontalTabHeight(int visibleCount)
    {
        if (nativeHorizontalTab == null) return;
        if (visibleCount <= 0 || leftSubpageButtons.Count == 0)
        {
            if (nativeHorizontalTabOriginalHeight > 0f)
            {
                nativeHorizontalTab.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, nativeHorizontalTabOriginalHeight);
            }
            return;
        }

        bool hasBound = false;
        float top = 0f, bottom = 0f;
        for (int i = 0; i < visibleCount && i < leftSubpageButtons.Count; i++)
        {
            RectTransform rect = leftSubpageButtons[i]?.GetComponent<RectTransform>();
            if (rect == null || !leftSubpageButtons[i].gameObject.activeSelf) continue;
            float h = rect.rect.height;
            float t = rect.anchoredPosition.y + (1f - rect.pivot.y) * h;
            float b = rect.anchoredPosition.y - rect.pivot.y * h;
            if (!hasBound) { top = t; bottom = b; hasBound = true; }
            else { if (t > top) top = t; if (b < bottom) bottom = b; }
        }
        if (hasBound) nativeHorizontalTab.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(1f, top - bottom));
    }

    private void AttachDragForwarding(UIButton button)
    {
        if (button == null || windowTrans == null) return;
        DragWindowForwarder forwarder = button.GetComponent<DragWindowForwarder>() ?? button.gameObject.AddComponent<DragWindowForwarder>();
        forwarder.Init(windowTrans);
    }

    private void ApplyTopCategoryTemplateStyle(UIButton targetButton)
    {
        UIButton template = nativeTopCategoryTemplateButton;
        if (template == null || targetButton == null || targetButton == template) return;
        if (template.button != null && targetButton.button != null)
        {
            targetButton.button.transition = template.button.transition;
            targetButton.button.colors = template.button.colors;
            targetButton.button.spriteState = template.button.spriteState;
            targetButton.button.navigation = template.button.navigation;
        }

        UIButton.Transition srcBg = FindFirstImageTransition(nativeTopCategoryHighlightStyleTemplateButton);
        if (srcBg != null)
        {
            UIButton.Transition[] transitions = targetButton.transitions ?? Array.Empty<UIButton.Transition>();
            bool copied = false;
            for (int i = 0; i < transitions.Length; i++)
            {
                if (transitions[i]?.target is Image)
                {
                    CopyTransitionParams(srcBg, transitions[i]);
                    copied = true;
                }
            }
            if (!copied)
            {
                Image targetImg = targetButton.GetComponent<Image>() ?? targetButton.GetComponentInChildren<Image>(true);
                if (targetImg != null)
                {
                    var added = new UIButton.Transition { target = targetImg };
                    CopyTransitionParams(srcBg, added);
                    var expanded = new UIButton.Transition[transitions.Length + 1];
                    Array.Copy(transitions, expanded, transitions.Length);
                    expanded[expanded.Length - 1] = added;
                    targetButton.transitions = expanded;
                }
            }
        }

        Image dstImg = targetButton.GetComponent<Image>();
        Image srcImg = template.GetComponent<Image>();
        if (dstImg != null && srcImg != null)
        {
            dstImg.sprite = srcImg.sprite;
            dstImg.type = srcImg.type;
            dstImg.material = srcImg.material;
            dstImg.color = srcImg.color;
        }

        UIButton audioTemplate = nativeTopCategoryHighlightStyleTemplateButton ?? template;
        if (audioTemplate != null) targetButton.audios = audioTemplate.audios;
    }

    private void BindButtonClick(UIButton button, Action onClick)
    {
        if (button == null) return;
        if (uiButtonClickHandlers.TryGetValue(button, out var old))
        {
            button.onClick -= old;
            uiButtonClickHandlers.Remove(button);
        }
        Action<int> handler = _ => onClick?.Invoke();
        button.onClick += handler;
        uiButtonClickHandlers[button] = handler;
        button.button?.onClick.RemoveAllListeners();
    }

    private static void AddSlot(List<UIButton> list, UIButton button) { if (button != null) list.Add(button); }

    private static void DisableChildren(Transform parent)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            DisableChildren(child);
            child.gameObject.SetActive(false);
        }
    }

    private static UIButton.Transition FindFirstImageTransition(UIButton button)
    {
        if (button?.transitions == null) return null;
        for (int i = 0; i < button.transitions.Length; i++)
            if (button.transitions[i]?.target is Image) return button.transitions[i];
        return null;
    }

    private static void CopyTransitionParams(UIButton.Transition src, UIButton.Transition dst)
    {
        dst.damp = src.damp;
        dst.mouseoverSize = src.mouseoverSize;
        dst.pressedSize = src.pressedSize;
        dst.normalColor = src.normalColor;
        dst.mouseoverColor = src.mouseoverColor;
        dst.pressedColor = src.pressedColor;
        dst.disabledColor = src.disabledColor;
        dst.alphaOnly = src.alphaOnly;
        dst.highlightSizeMultiplier = src.highlightSizeMultiplier;
        dst.highlightColorMultiplier = src.highlightColorMultiplier;
        dst.highlightAlphaMultiplier = src.highlightAlphaMultiplier;
        dst.highlightColorOverride = src.highlightColorOverride;
    }

    private static void NormalizeTopCategoryTextTransitions(UIButton button)
    {
        if (button?.transitions == null) return;
        for (int i = 0; i < button.transitions.Length; i++)
        {
            if (button.transitions[i]?.target is Text)
            {
                button.transitions[i].highlightSizeMultiplier = 1f;
                button.transitions[i].highlightColorMultiplier = 1f;
                button.transitions[i].highlightAlphaMultiplier = 1f;
                button.transitions[i].highlightColorOverride = button.transitions[i].mouseoverColor;
            }
        }
    }

    private static void RestoreImageTransitionTargets(UIButton button)
    {
        if (button?.transitions == null) return;
        Image localImage = button.GetComponent<Image>() ?? button.GetComponentInChildren<Image>(true);
        if (localImage == null) return;
        for (int i = 0; i < button.transitions.Length; i++)
        {
            var t = button.transitions[i];
            if (t?.target is Image && t.target.transform != button.transform && !t.target.transform.IsChildOf(button.transform))
            {
                t.target = localImage;
            }
        }
    }

    private static void EnsureButtonRaycast(UIButton button)
    {
        if (button == null) return;
        if (button.button != null) { button.button.interactable = true; button.button.enabled = true; }
        Image img = button.GetComponent<Image>();
        if (img != null) img.raycastTarget = true;
    }

    private static void SetButtonLabelKeepStyle(UIButton button, string label)
    {
        Transform textNode = button?.transform.Find("button-text") ?? button?.transform.Find("Text") ?? button?.GetComponentInChildren<Text>(true)?.transform;
        if (textNode == null) return;
        string translated = label.Translate();
        Localizer loc = textNode.GetComponent<Localizer>();
        if (loc != null) { loc.stringKey = label; loc.translation = translated; }
        Text text = textNode.GetComponent<Text>();
        if (text != null) text.text = translated;
    }

    private static void UpdateHighlights(List<UIButton> buttons, int selectedIndex)
    {
        for (int i = 0; i < buttons.Count; i++)
        {
            if (buttons[i] != null && buttons[i].gameObject.activeSelf)
            {
                buttons[i].highlighted = i == selectedIndex;
            }
        }
    }

    private static RectTransform CreateContainerRect(string objectName, RectTransform parent, Vector2 offsetMin,
        Vector2 offsetMax, Vector2 anchorMin, Vector2 anchorMax)
    {
        var obj = new GameObject(objectName, typeof(RectTransform));
        var rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        return rect;
    }
}
