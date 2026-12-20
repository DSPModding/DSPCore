#nullable disable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace DSPCore;

/// <summary>
/// 开箱即用的独立模组设置窗口模板：直接传入 OptionSection 或 ModContext，自动渲染滚动配置项列表，无需手写布局代码。
/// Ready-to-use standalone mod settings window template that renders an option section or a bound mod’s options automatically with zero layout code.
/// </summary>
public class UiOptionPanelWindow : UiWindow
{
    private const float PanelWidth = 720f;
    private const float PanelHeight = 560f;
    private const float RowHeight = 42f;
    private const float TooltipLineHeight = 18f;
    private const float ControlWidth = 220f;
    private const float ResetWidth = 76f;

    private Func<IReadOnlyList<OptionDescriptor>> optionSource;
    private RectTransform contentHost;
    private string subtitle = string.Empty;
    private bool rebuildPending;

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
    /// 绑定当前上下文所属模组的配置项（或按自定义谓词筛选）。
    /// Binds all options registered by the bound mod, optionally filtered by a predicate.
    /// </summary>
    public void BindMod(ModContext mod, Func<OptionDescriptor, bool> filter = null, string summaryText = "")
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        subtitle = summaryText ?? string.Empty;
        var owner = OptionRegistry.NormalizeOwner(mod.Guid);
        optionSource = () => DspCore.Options.GetAll()
            .Where(opt => opt.Kind != OptionValueKind.KeyBinding
                          && string.Equals(opt.OwnerModGuid, owner, StringComparison.Ordinal)
                          && (filter == null || filter(opt)))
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
    public void BindOptions(Func<IReadOnlyList<OptionDescriptor>> provider, string summaryText = "")
    {
        optionSource = provider ?? throw new ArgumentNullException(nameof(provider));
        subtitle = summaryText ?? string.Empty;
        if (gameObject.activeInHierarchy) RebuildOptions();
    }

    /// <summary>
    /// 创建并登记一个绑定到指定配置分区的独立设置窗口。
    /// Creates and registers a standalone option panel window bound to the specified option section.
    /// </summary>
    public static UiOptionPanelWindow CreateForSection(string objectName, string title, OptionSection section, string summaryText = "")
    {
        var window = UiWindowManager.CreateWindow<UiOptionPanelWindow>(objectName, title);
        window.BindSection(section, summaryText);
        return window;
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
        if (!rebuildPending) return;
        rebuildPending = false;
        RebuildOptions();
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
            Destroy(contentHost.GetChild(i).gameObject);
        }

        var options = (optionSource?.Invoke() ?? Array.Empty<OptionDescriptor>()).Where(OptionRuntime.IsVisible).ToList();
        float bodyWidth = contentHost.sizeDelta.x;
        float topOffset = 0f;
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            UiPageLayout.AddCenteredText(contentHost, ModResources.Translate(subtitle, fallback: subtitle),
                UiPageLayout.BodyFontSize, UiTextTone.Muted, TextAnchor.MiddleLeft, 4f, 0f, bodyWidth - 8f, 28f, "option-panel-subtitle", wrap: true);
            topOffset = 34f;
        }

        float scrollHeight = Math.Max(120f, contentHost.sizeDelta.y - topOffset);
        if (options.Count == 0)
        {
            UiPageLayout.AddCenteredText(contentHost, OptionText.NoOptions, UiPageLayout.BodyFontSize, UiTextTone.Muted,
                TextAnchor.MiddleCenter, 0f, topOffset, bodyWidth, scrollHeight, "option-panel-empty-text", wrap: true);
            return;
        }

        if (topOffset > 0f)
        {
            UiPageLayout.AddHorizontalDivider(contentHost, 0f, topOffset - 3f, bodyWidth, UiPageLayout.DividerColor, 1f, "option-panel-subtitle-line");
        }

        float rowWidth = bodyWidth - 16f;
        var rowHeights = options.Select(option => MeasureRowHeight(option, rowWidth)).ToArray();
        float contentHeight = Math.Max(scrollHeight, rowHeights.Sum() + options.Count * 6f + 12f);
        var scrollContent = UiPageLayout.CreateScrollableArea(contentHost, "option-panel-scroll", 0f, topOffset, bodyWidth, scrollHeight, contentHeight);
        float y = 6f;
        for (int i = 0; i < options.Count; i++)
        {
            float rowHeight = rowHeights[i];
            BuildRow(scrollContent, options[i], y, rowWidth, rowHeight);
            if (i + 1 < options.Count)
            {
                UiPageLayout.AddHorizontalDivider(scrollContent, 12f, y + rowHeight + 2f, rowWidth - 16f, UiPageLayout.RowDividerColor, 1f, "option-row-line-" + i);
            }
            y += rowHeight + 6f;
        }
    }

    private static float ResolveLabelWidth(OptionDescriptor option, float width)
    {
        float rightReserve = option.CanReset ? ResetWidth + 16f : 8f;
        float controlX = Math.Max(180f, width - ControlWidth - rightReserve);
        return Math.Max(140f, controlX - 24f);
    }

    private static float MeasureRowHeight(OptionDescriptor option, float width)
    {
        var tooltip = OptionRuntime.ResolveTooltip(option);
        if (tooltip == null) return RowHeight;
        float labelWidth = ResolveLabelWidth(option, width);
        float tooltipHeight = OptionRuntime.ResolveTooltipHeight(option, labelWidth, UiPageLayout.HintFontSize, TooltipLineHeight);
        return RowHeight + tooltipHeight;
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    private static float ApplyPanelStep(float value, float step, float minimum, float maximum)
    {
        if (!IsFinite(value)) value = minimum;
        if (IsFinite(step) && step > 0f)
        {
            value = minimum + Mathf.Round((value - minimum) / step) * step;
        }
        return Math.Min(maximum, Math.Max(minimum, value));
    }

    private void BuildRow(RectTransform parent, OptionDescriptor option, float y, float width, float rowHeight)
    {
        string displayName = option.DisplayName ?? option.Key;
        displayName = ModResources.Translate(displayName, fallback: displayName);
        float controlX = Math.Max(180f, width - ControlWidth - (option.CanReset ? ResetWidth + 16f : 8f));
        float labelWidth = ResolveLabelWidth(option, width);
        float middleY = y + RowHeight * 0.5f;

        UiPageLayout.AddCenteredText(parent, displayName, UiPageLayout.BodyFontSize, UiTextTone.Body,
            TextAnchor.MiddleLeft, 12f, y, labelWidth, RowHeight, "option-row-label", wrap: true);

        bool editable = OptionRuntime.IsEditable(option);
        var tooltip = OptionRuntime.ResolveTooltip(option);
        if (!string.IsNullOrEmpty(tooltip))
        {
            float tooltipHeight = Math.Max(TooltipLineHeight, rowHeight - RowHeight);
            UiPageLayout.AddCenteredText(parent, ModResources.Translate(tooltip, fallback: tooltip), UiPageLayout.HintFontSize, UiTextTone.Muted,
                TextAnchor.MiddleLeft, 12f, y + RowHeight - 4f, labelWidth, tooltipHeight, "option-row-tooltip", wrap: true);
        }
        string currentRaw = DspCore.Options.GetStringForOwner(option.OwnerModGuid, option.Section, option.Key);
        void Commit(string next)
        {
            if (!OptionRuntime.IsEditable(option)) return;
            if (!OptionRuntime.SetString(option.OwnerModGuid, option.Section, option.Key, next))
            {
                DspCore.Options.SetFallbackValue(option.OwnerModGuid, option.Section, option.Key, next);
            }
        }

        if (option.Kind == OptionValueKind.Bool)
        {
            bool current = bool.TryParse(currentRaw, out var parsed) ? parsed : bool.TryParse(option.DefaultValue, out parsed) && parsed;
            var cb = UiCheckBox.CreateCheckBox(controlX, middleY, parent, current, string.Empty, UiPageLayout.BodyFontSize);
            cb.SetEnable(editable);
            cb.OnChecked += value => Commit(value.ToString());
        }
        else if (option.Kind == OptionValueKind.Enum && OptionRuntime.HasChoices(option))
        {
            int selected = OptionRuntime.FindChoiceIndex(option, currentRaw);
            if (selected < 0) selected = Math.Max(0, OptionRuntime.FindChoiceIndex(option, option.DefaultValue));
            UiComboBox.CreateComboBox(controlX, middleY, parent)
                .WithItems(OptionRuntime.ResolveChoiceLabels(option))
                .WithIndex(selected)
                .WithSize(ControlWidth, 0f)
                .WithFontSize(UiPageLayout.BodyFontSize)
                .WithOnSelChanged(idx =>
                {
                    if ((uint)idx < (uint)OptionRuntime.ResolveChoiceCount(option)) Commit(OptionRuntime.ResolveChoiceValue(option, idx));
                }).SetEditable(editable);
        }
        else if ((option.Kind == OptionValueKind.IntRange || option.Kind == OptionValueKind.FloatRange || option.Kind == OptionValueKind.DoubleRange)
                 && option.Minimum.HasValue && option.Maximum.HasValue)
        {
            float min = option.Minimum.Value;
            float max = option.Maximum.Value;
            if (!IsFinite(min)) min = 0f;
            if (!IsFinite(max) || max < min) max = min;
            if (!float.TryParse(currentRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out float val) || !IsFinite(val))
            {
                if (!float.TryParse(option.DefaultValue, NumberStyles.Float, CultureInfo.InvariantCulture, out val) || !IsFinite(val))
                {
                    val = min;
                }
            }
            val = Math.Min(max, Math.Max(min, val));
            var slider = UiSlider.CreateSlider(controlX, middleY, parent, val, min, max,
                option.Kind == OptionValueKind.IntRange ? "F0" : "0.###", ControlWidth);
            var format = option.Kind == OptionValueKind.IntRange ? "F0" : "0.###";
            slider.SetLabelText(OptionRuntime.FormatNumber(option, val, format));
            slider.SetEnable(editable);
            bool syncingSlider = false;
            slider.OnValueChanged += value =>
            {
                if (syncingSlider) return;
                syncingSlider = true;
                try
                {
                    float step = option.Step.GetValueOrDefault();
                    float stepped = ApplyPanelStep(value, step, min, max);
                    if (!Mathf.Approximately(stepped, slider.Value)) slider.Value = stepped;
                    string formatted = option.Kind == OptionValueKind.IntRange
                        ? Mathf.RoundToInt(stepped).ToString(CultureInfo.InvariantCulture)
                        : stepped.ToString(CultureInfo.InvariantCulture);
                    Commit(formatted);
                    slider.SetLabelText(OptionRuntime.FormatNumber(option, stepped, format));
                }
                finally
                {
                    syncingSlider = false;
                }
            };
        }
        else
        {
            var input = AddInputField(controlX, middleY, parent, currentRaw, UiPageLayout.BodyFontSize, "option-row-input", onEditEnd: value =>
            {
                bool valid = option.Kind switch
                {
                    OptionValueKind.Int or OptionValueKind.IntRange => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _),
                    OptionValueKind.Float or OptionValueKind.FloatRange => float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) && IsFinite(f),
                    OptionValueKind.Double or OptionValueKind.DoubleRange => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && IsFinite(d),
                    _ => true
                };
                if (!valid)
                {
                    RebuildOptions();
                    return;
                }
                Commit(value);
            });
            if (input != null)
            {
                var inputRect = input.GetComponent<RectTransform>();
                if (inputRect != null) inputRect.sizeDelta = new Vector2(ControlWidth, inputRect.sizeDelta.y);
                input.interactable = editable;
                input.text = currentRaw;
            }
        }

        if (editable && option.CanReset)
        {
            AddButton(width - ResetWidth, middleY, ResetWidth, parent, OptionText.Reset, UiPageLayout.BodyFontSize, "option-row-reset", () =>
            {
                Commit(option.DefaultValue);
                RebuildOptions();
            });
        }
    }
}
