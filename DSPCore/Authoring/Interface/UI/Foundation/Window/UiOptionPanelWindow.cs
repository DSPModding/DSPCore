#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DSPCore;

/// <summary>
/// 开箱即用的独立模组设置窗口模板：绑定分区或使用窗口的模组身份，自动渲染滚动配置项列表，无需手写布局代码。
/// Ready-to-use standalone mod settings window template that renders an option section or a bound mod’s options automatically with zero layout code.
/// </summary>
public class UiOptionPanelWindow : UiWindow
{
    private const float PanelWidth = 720f;
    private const float PanelHeight = 560f;
    private const float ControlWidth = 220f;

    private Func<IReadOnlyList<OptionDescriptor>> optionSource;
    private RectTransform contentHost;
    private string subtitle = string.Empty;
    private bool rebuildPending;
    private OptionRows rows;
    private GameObject emptyText;
    private IReadOnlyList<OptionDescriptor> options;
    private int layoutRevision;

    /// <summary>
    /// 绑定要在此窗口中展示的配置分区（包含未加入原版设置页的配置项）。
    /// Binds an option section to display in this window, including options hidden from the vanilla settings tab.
    /// </summary>
    public void BindSection(OptionSection section, string summaryText = "")
    {
        if (section == null) throw new ArgumentNullException(nameof(section));
        subtitle = summaryText ?? string.Empty;
        var owner = section.Page.OwnerModGuid;
        var sectionName = section.SectionName;
        optionSource = () => DspCore.Options.GetAll()
            .Where(opt => opt.Kind != OptionValueKind.KeyBinding
                          && string.Equals(opt.OwnerModGuid, owner, StringComparison.Ordinal)
                          && string.Equals(opt.Section, sectionName, StringComparison.Ordinal))
            .OrderBy(opt => opt.Order)
            .ThenBy(opt => opt.Key, StringComparer.Ordinal)
            .ToArray();
        if (gameObject.activeInHierarchy) RebuildOptions();
    }

    /// <summary>
    /// 绑定当前上下文所属模组的配置项（或按分区名和键筛选）。
    /// Binds all options registered by the bound mod, optionally filtered by section and key.
    /// </summary>
    public void BindMod(Func<string, string, bool> filter = null, string summaryText = "")
    {
        var mod = Owner ?? throw new InvalidOperationException("Create the window with mod.CreateWindow first.");
        subtitle = summaryText ?? string.Empty;
        var owner = OptionRegistry.NormalizeOwner(mod.Guid);
        optionSource = () => DspCore.Options.GetAll()
            .Where(opt => opt.Kind != OptionValueKind.KeyBinding
                          && string.Equals(opt.OwnerModGuid, owner, StringComparison.Ordinal)
                          && (filter == null || filter(opt.Section, opt.Key)))
            .OrderBy(opt => opt.PageId ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(opt => opt.Order)
            .ThenBy(opt => opt.Section, StringComparer.Ordinal)
            .ThenBy(opt => opt.Key, StringComparer.Ordinal)
            .ToArray();
        if (gameObject.activeInHierarchy) RebuildOptions();
    }

    /// <summary>
    /// 使用自定义配置描述列表作为窗口内容来源。
    /// Binds a custom option descriptor provider to this window.
    /// </summary>
    internal void BindOptions(Func<IReadOnlyList<OptionDescriptor>> provider, string summaryText = "")
    {
        optionSource = provider ?? throw new ArgumentNullException(nameof(provider));
        subtitle = summaryText ?? string.Empty;
        if (gameObject.activeInHierarchy) RebuildOptions();
    }

    /// <summary>创建窗口使用的界面节点。Creates the window's UI nodes.</summary>
    protected override void _OnCreate()
    {
        base._OnCreate();
        var root = GetComponent<RectTransform>();
        contentHost = new GameObject("option-panel-body", typeof(RectTransform)).GetComponent<RectTransform>();
        contentHost.SetParent(root, false);
        contentHost.anchorMin = new Vector2(0f, 1f);
        contentHost.anchorMax = new Vector2(0f, 1f);
        contentHost.pivot = new Vector2(0f, 1f);
        contentHost.anchoredPosition = new Vector2(20f, -54f);
        contentHost.sizeDelta = new Vector2(PanelWidth - 40f, PanelHeight - 74f);
    }

    /// <summary>打开窗口时刷新内容。Refreshes the contents when the window opens.</summary>
    protected override void _OnOpen()
    {
        var trans = GetComponent<RectTransform>();
        trans.anchorMin = new Vector2(0.5f, 0.5f);
        trans.anchorMax = new Vector2(0.5f, 0.5f);
        trans.pivot = new Vector2(0.5f, 0.5f);
        trans.anchoredPosition = Vector2.zero;
        trans.sizeDelta = new Vector2(PanelWidth, PanelHeight);
        if (contentHost != null)
        {
            contentHost.sizeDelta = new Vector2(PanelWidth - 40f, PanelHeight - 74f);
        }
        OptionRuntime.PresentationChanged -= OnPresentationChanged;
        OptionRuntime.PresentationChanged += OnPresentationChanged;
        RebuildOptions();
    }

    /// <summary>关闭窗口时清理当前会话。Ends the active session when the window closes.</summary>
    protected override void _OnClose()
    {
        OptionRuntime.PresentationChanged -= OnPresentationChanged;
        rebuildPending = false;
        base._OnClose();
    }

    /// <summary>更新已打开窗口的显示状态。Updates the open window's presentation.</summary>
    protected override void _OnUpdate()
    {
        base._OnUpdate();
        if (!rebuildPending && layoutRevision == DspCore.Options.LayoutRevision) return;
        rebuildPending = false;
        RefreshRows();
    }

    /// <summary>释放窗口订阅并通知清理回调。Releases window subscriptions and notifies cleanup handlers.</summary>
    protected override void _OnFree()
    {
        OptionRuntime.PresentationChanged -= OnPresentationChanged;
        rebuildPending = false;
        base._OnFree();
    }

    private void OnPresentationChanged(string owner, string section, string key)
    {
        if (contentHost != null) rebuildPending = true;
    }

    /// <summary>
    /// 重新构建窗口内的全部配置项控件并同步当前值。
    /// Rebuilds all option controls in this window from current live values.
    /// </summary>
    public void RebuildOptions()
    {
        if (contentHost == null) return;
        for (int i = contentHost.childCount - 1; i >= 0; i--)
        {
            contentHost.GetChild(i).gameObject.SetActive(false);
            Destroy(contentHost.GetChild(i).gameObject);
        }

        float bodyWidth = contentHost.sizeDelta.x;
        float topOffset = 0f;
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            UiPageLayout.AddCenteredText(contentHost, 4f, 0f, bodyWidth - 8f, 28f,
                ModResources.Translate(subtitle, fallback: subtitle), UiPageLayout.BodyFontSize, UiTextTone.Muted,
                TextAnchor.MiddleLeft, "option-panel-subtitle", wrap: true);
            topOffset = 34f;
        }

        float scrollHeight = Math.Max(120f, contentHost.sizeDelta.y - topOffset);
        emptyText = UiPageLayout.AddCenteredText(contentHost, 0f, topOffset, bodyWidth, scrollHeight,
            OptionText.NoOptions, UiPageLayout.BodyFontSize, UiTextTone.Muted, TextAnchor.MiddleCenter,
            "option-panel-empty-text", wrap: true).gameObject;

        if (topOffset > 0f)
        {
            UiPageLayout.AddHorizontalDivider(contentHost, 0f, topOffset - 3f, bodyWidth, UiPageLayout.DividerColor, 1f, "option-panel-subtitle-line");
        }

        var scroll = Ui.ScrollView(contentHost, 0f, topOffset, bodyWidth, scrollHeight, objectName: "option-panel-scroll");
        rows = new OptionRows(scroll, bodyWidth - 16f, ControlWidth, 6f, Read, Commit);
        options = null;
        RefreshRows();
    }

    private void RefreshRows()
    {
        if (rows == null) return;
        if (options == null || layoutRevision != DspCore.Options.LayoutRevision)
        {
            layoutRevision = DspCore.Options.LayoutRevision;
            options = optionSource?.Invoke() ?? Array.Empty<OptionDescriptor>();
        }
        rows.Begin();
        bool any = false;
        foreach (var option in options)
        {
            if (!OptionRuntime.IsVisible(option)) continue;
            rows.Option(option, OptionRuntime.IsEditable(option));
            any = true;
        }
        rows.End();
        emptyText.SetActive(!any);
    }

    private static string Read(OptionDescriptor option) =>
        DspCore.Options.GetStringForOwner(option.OwnerModGuid, option.Section, option.Key);

    private void Commit(OptionDescriptor option, string value)
    {
        if (!active || !OptionRuntime.IsVisible(option) || !OptionRuntime.IsEditable(option)) return;
        if (!OptionRuntime.TryGetString(option.OwnerModGuid, option.Section, option.Key, out _))
            DspCore.Options.SetFallbackValue(option.OwnerModGuid, option.Section, option.Key, value);
        else OptionRuntime.SetString(option.OwnerModGuid, option.Section, option.Key, value);
        rebuildPending = true;
    }
}
