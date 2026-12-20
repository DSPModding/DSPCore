#nullable enable
using System;
using UnityEngine;
using UnityEngine.UI;

namespace DSPCore;

/// <summary>
/// DSPCore UI 短入口门面。
/// Short entry facade for DSPCore UI controls.
/// </summary>
public static partial class Ui
{
    /// <summary>
    /// 创建分页条控件，提供上一页、下一页按钮和页码文本。
    /// Creates a pager strip with previous and next buttons plus a page label.
    /// </summary>
    /// <param name="parent">父节点。Parent node.</param>
    /// <param name="left">距父节点左上角向右偏移。Left offset from the parent's top-left corner.</param>
    /// <param name="top">距父节点左上角向下偏移。Top offset from the parent's top-left corner.</param>
    /// <param name="width">控件宽度。Control width.</param>
    /// <param name="pageSize">每页条目数。Items per page.</param>
    /// <param name="objectName">节点名称。Node name.</param>
    /// <returns>分页条控件。Pager control.</returns>
    public static UiPager Pager(RectTransform parent, float left, float top, float width,
        int pageSize = UiPagerState.DefaultPageSize, string objectName = "pager")
    {
        if (parent == null) throw new ArgumentNullException(nameof(parent));
        UiPagingValidation.RequirePositiveFinite(width, nameof(width));
        if (pageSize < 1) throw new ArgumentOutOfRangeException(nameof(pageSize));
        return new UiPager(parent, objectName, left, top, width, new UiPagerState(pageSize));
    }
}

/// <summary>
/// 分页条控件，绑定一个分页位置状态并显示当前页。
/// Pager strip control bound to a page window state and showing the current page.
/// </summary>
public sealed class UiPager
{
    private const float ControlHeight = 36f;
    private const float ButtonWidth = 80f;
    private const float LabelWidth = 90f;
    private const string DefaultPreviousLabelKey = "DSPCore.UI.Pager.Previous";
    private const string DefaultNextLabelKey = "DSPCore.UI.Pager.Next";

    private readonly RectTransform root;
    private readonly UiPagingWidgets.ButtonRefs previous;
    private readonly UiPagingWidgets.ButtonRefs next;
    private readonly Text label;
    private string previousLabel = DefaultPreviousLabelKey;
    private string nextLabel = DefaultNextLabelKey;
    private string? renderedPreviousLabel;
    private string? renderedNextLabel;
    private int renderedPreviousLanguageId = int.MinValue;
    private int renderedNextLanguageId = int.MinValue;
    private int renderedPreviousRevision = -1;
    private int renderedNextRevision = -1;
    private string? pageFormat;
    private int renderedPage = -1;
    private int renderedPageCount = -1;
    private bool renderedCanPrevious = true;
    private bool renderedCanNext = true;
    private UiPagingWheel? wheel;

    internal UiPager(RectTransform parent, string objectName, float left, float top, float width, UiPagerState state)
    {
        UiPagingValidation.RequireFinite(width, nameof(width));
        RegisterDefaultLabels();
        State = state;
        root = (RectTransform)new GameObject(objectName, typeof(RectTransform)).transform;
        UiRectTransformUtils.NormalizeRectWithTopLeft(root, left, top, parent);
        root.sizeDelta = new Vector2(width, ControlHeight);
        float labelWidth = Mathf.Min(LabelWidth, width * 0.36f);
        float buttonWidth = Mathf.Min(ButtonWidth, (width - labelWidth) * 0.5f);
        float labelLeft = (width - labelWidth) * 0.5f;
        previous = UiPagingWidgets.CreateButton(root, objectName + "-previous", 0f, 0f, buttonWidth, ControlHeight,
            () => Previous());
        next = UiPagingWidgets.CreateButton(root, objectName + "-next", width - buttonWidth, 0f, buttonWidth,
            ControlHeight, () => Next());
        label = UiPageLayout.AddCenteredText(root, string.Empty, UiPageLayout.BodyFontSize, UiTextTone.Body,
            TextAnchor.MiddleCenter, labelLeft, 0f, labelWidth, ControlHeight, objectName + "-label");
        Refresh();
        var watcher = root.gameObject.AddComponent<UiPagerLocalizationWatcher>();
        watcher.OnLocalizationChanged = Refresh;
        watcher.Sync();
    }

    /// <summary>绑定的分页位置状态。Bound page window state.</summary>
    internal UiPagerState State { get; }

    /// <summary>当前页下标，从零开始。Gets the zero-based page index.</summary>
    public int PageIndex => State.PageIndex;

    /// <summary>总页数，空列表为零。Gets the page count, or zero for an empty list.</summary>
    public int PageCount => State.PageCount;

    /// <summary>每页条目数。Gets the number of items per page.</summary>
    public int PageSize => State.PageSize;

    /// <summary>控件根节点。Control root node.</summary>
    public RectTransform Root => root;

    /// <summary>上一页按钮文案。Previous-page button label.</summary>
    public string PreviousLabel
    {
        get => previousLabel;
        set
        {
            var next = value ?? string.Empty;
            if (string.Equals(previousLabel, next, StringComparison.Ordinal)) return;
            previousLabel = next;
            Refresh();
        }
    }

    /// <summary>下一页按钮文案。Next-page button label.</summary>
    public string NextLabel
    {
        get => nextLabel;
        set
        {
            var next = value ?? string.Empty;
            if (string.Equals(nextLabel, next, StringComparison.Ordinal)) return;
            nextLabel = next;
            Refresh();
        }
    }

    /// <summary>页码格式或本地化键，{0} 为当前页，{1} 为总页数。Page format or translation key with current page {0} and total pages {1}.</summary>
    public string? PageFormat
    {
        get => pageFormat;
        set
        {
            if (pageFormat == value) return;
            pageFormat = value;
            renderedPage = -1;
            Refresh();
        }
    }

    /// <summary>当前显示的页码文本。Gets the displayed page label.</summary>
    public string PageLabel => label.text;

    private string FormatPage()
    {
        if (string.IsNullOrWhiteSpace(pageFormat)) return State.ToString();
        var format = ModResources.Translate(pageFormat!, fallback: pageFormat!);
        if (string.IsNullOrWhiteSpace(format)) return State.ToString();
        try
        {
            return string.Format(format, State.IsEmpty ? 0 : State.PageIndex + 1, State.PageCount);
        }
        catch (FormatException)
        {
            return State.ToString();
        }
    }

    /// <summary>翻页后触发，回调参数为当前分页条。Raised after a page turn; the callback receives this pager.</summary>
    public event Action<UiPager>? PageChanged;

    /// <summary>
    /// 更新条目总数并按需刷新页码与按钮状态。
    /// Updates the item count and refreshes the page label and button state when needed.
    /// </summary>
    /// <param name="count">条目总数。Total item count.</param>
    public void SetCount(int count)
    {
        State.SetCount(count);
        Refresh();
    }

    /// <summary>
    /// 翻到上一页。
    /// Turns to the previous page.
    /// </summary>
    /// <returns>页下标是否改变。Whether the page index changed.</returns>
    public bool Previous() => Step(-1);

    /// <summary>
    /// 翻到下一页。
    /// Turns to the next page.
    /// </summary>
    /// <returns>页下标是否改变。Whether the page index changed.</returns>
    public bool Next() => Step(1);

    /// <summary>
    /// 相对当前页翻页并在改变时触发回调。
    /// Turns pages relative to the current page and raises the callback when it changes.
    /// </summary>
    /// <param name="delta">翻页步数。Page step.</param>
    /// <returns>页下标是否改变。Whether the page index changed.</returns>
    public bool Step(int delta)
    {
        if (!State.Move(delta)) return false;
        Refresh();
        PageChanged?.Invoke(this);
        return true;
    }

    /// <summary>
    /// 跳到指定页并在改变时触发回调。
    /// Jumps to a page and raises the callback when it changes.
    /// </summary>
    /// <param name="page">目标页下标。Target page index.</param>
    /// <returns>页下标是否改变。Whether the page index changed.</returns>
    public bool SetPage(int page)
    {
        if (!State.SetPage(page)) return false;
        Refresh();
        PageChanged?.Invoke(this);
        return true;
    }

    /// <summary>
    /// 把滚轮翻页绑定到一个矩形区域。
    /// Binds wheel paging to a rectangle area.
    /// </summary>
    /// <param name="area">滚轮监听区域。Wheel area.</param>
    public void AttachWheel(RectTransform area)
    {
        if (area == null) return;
        if (wheel != null && wheel.Area == area) return;
        DetachWheel();
        wheel = area.gameObject.AddComponent<UiPagingWheel>();
        wheel.Area = area;
        wheel.OnStep = delta =>
        {
            if (root == null) DetachWheel();
            else if (root.gameObject.activeInHierarchy) Step(delta);
        };
    }

    /// <summary>解除滚轮翻页绑定。Detaches wheel paging.</summary>
    public void DetachWheel()
    {
        if (wheel == null) return;
        wheel.OnStep = null;
        UnityEngine.Object.Destroy(wheel);
        wheel = null;
    }

    /// <summary>
    /// 把状态写入页码文本与按钮，仅在内容变化时改写。
    /// Writes state into the page label and buttons, only touching changed values.
    /// </summary>
    public void Refresh()
    {
        var language = ResourceRegistry.ResolveCurrentLanguageId();
        var revision = DspCore.Resources.LocalizationRevision;
        if (renderedPage != State.PageIndex || renderedPageCount != State.PageCount ||
            renderedPreviousLanguageId != language || renderedPreviousRevision != revision)
        {
            renderedPage = State.PageIndex;
            renderedPageCount = State.PageCount;
            UiPagingWidgets.SetText(label, FormatPage());
        }
        if (renderedPreviousLanguageId != language || renderedPreviousRevision != revision ||
            !string.Equals(renderedPreviousLabel, previousLabel, StringComparison.Ordinal))
        {
            renderedPreviousLanguageId = language;
            renderedPreviousRevision = revision;
            renderedPreviousLabel = previousLabel;
            UiPagingWidgets.SetText(previous.Label, ModResources.Translate(previousLabel, fallback: previousLabel));
        }
        if (renderedNextLanguageId != language || renderedNextRevision != revision ||
            !string.Equals(renderedNextLabel, nextLabel, StringComparison.Ordinal))
        {
            renderedNextLanguageId = language;
            renderedNextRevision = revision;
            renderedNextLabel = nextLabel;
            UiPagingWidgets.SetText(next.Label, ModResources.Translate(nextLabel, fallback: nextLabel));
        }
        bool canPrevious = State.CanGoPrevious;
        if (renderedCanPrevious != canPrevious)
        {
            renderedCanPrevious = canPrevious;
            UiPagingWidgets.SetInteractable(previous.Button, canPrevious);
        }
        bool canNext = State.CanGoNext;
        if (renderedCanNext != canNext)
        {
            renderedCanNext = canNext;
            UiPagingWidgets.SetInteractable(next.Button, canNext);
        }
    }

    private static void RegisterDefaultLabels()
    {
        RegisterDefaultLabel(DefaultPreviousLabelKey, "zhCN", "上一页");
        RegisterDefaultLabel(DefaultPreviousLabelKey, "enUS", "Previous");
        RegisterDefaultLabel(DefaultNextLabelKey, "zhCN", "下一页");
        RegisterDefaultLabel(DefaultNextLabelKey, "enUS", "Next");
    }

    private static void RegisterDefaultLabel(string key, string language, string value)
    {
        if (DspCore.Resources.TryTranslate(key, out _, language)) return;
        DspCore.Resources.RegisterLocalization(new LocalizationEntry(key, language, value, DSPCorePlugin.PluginGuid));
    }
}

internal sealed class UiPagerLocalizationWatcher : MonoBehaviour
{
    internal Action? OnLocalizationChanged;
    private int languageId = int.MinValue;
    private int revision = -1;

    internal void Sync()
    {
        languageId = ResourceRegistry.ResolveCurrentLanguageId();
        revision = DspCore.Resources.LocalizationRevision;
    }

    private void Update()
    {
        var language = ResourceRegistry.ResolveCurrentLanguageId();
        var currentRevision = DspCore.Resources.LocalizationRevision;
        if (language == languageId && currentRevision == revision) return;
        languageId = language;
        revision = currentRevision;
        OnLocalizationChanged?.Invoke();
    }

    private void OnDestroy()
    {
        OnLocalizationChanged = null;
    }
}
