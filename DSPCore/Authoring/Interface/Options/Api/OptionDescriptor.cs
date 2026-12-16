namespace DSPCore;

/// <summary>
/// 描述一个由 DSPCore 绑定的配置项。
/// Describes a configuration option bound by DSPCore.
/// </summary>
/// <param name="Section">配置分区。Config section.</param>
/// <param name="Key">配置键。Config key.</param>
/// <param name="DefaultValue">默认值。Default value.</param>
/// <param name="Description">配置说明。Config description.</param>
/// <param name="PageId">可选设置页面 ID。Optional settings page ID.</param>
/// <param name="Kind">基础控件类型。Basic control type.</param>
/// <param name="DisplayName">可选显示名称。Optional display name.</param>
/// <param name="Choices">可选候选值。Optional selectable choices.</param>
/// <param name="Minimum">可选最小值。Optional minimum value.</param>
/// <param name="Maximum">可选最大值。Optional maximum value.</param>
/// <param name="Step">可选步进值。Optional step value.</param>
public sealed record OptionDescriptor(
    string Section,
    string Key,
    string DefaultValue,
    string Description,
    string? PageId = null,
    OptionValueKind Kind = OptionValueKind.String,
    string? DisplayName = null,
    string[]? Choices = null,
    float? Minimum = null,
    float? Maximum = null,
    float? Step = null)
{
    /// <summary>
    /// 同页内排序值，数值越小越靠前。
    /// Sort order within the page; lower values appear earlier.
    /// </summary>
    public int Order { get; init; }

    /// <summary>
    /// 是否在原版设置窗口 DSPCore 分页显示重置按钮。
    /// Whether the DSPCore page inside the vanilla option window shows a reset button.
    /// </summary>
    public bool CanReset { get; init; }

    /// <summary>
    /// 是否显示在游戏原版设置窗口的「模组设置」分页中；默认为 false，仅作者显式开启时展示。
    /// Whether this option is displayed in the vanilla option window's Mod Settings tab; defaults to false unless explicitly opted in.
    /// </summary>
    public bool ShowInSettingsPage { get; init; }

    internal bool ApplyImmediately { get; init; }

    /// <summary>
    /// 可选悬停提示文本或本地化键。
    /// Optional hover tooltip text or localization key.
    /// </summary>
    public string? Tooltip { get; init; }

    /// <summary>
    /// 可选数值显示格式，例如百分比 "P0"。
    /// Optional numeric display format such as the percent format "P0".
    /// </summary>
    public string? Format { get; init; }

    /// <summary>
    /// 可选离散候选项及显示名称；为空时界面按 Choices 原始值显示。
    /// Optional discrete choices with display names; surfaces fall back to raw Choices values when empty.
    /// </summary>
    public OptionChoice[]? ChoiceOptions { get; init; }

    /// <summary>
    /// 可选可用条件；返回 false 时控件不可编辑，异常时按可用处理。
    /// Optional availability predicate; returning false disables the control, and exceptions fall back to enabled.
    /// </summary>
    public System.Func<bool>? EnabledWhen { get; init; }

    /// <summary>
    /// 可选可见条件；返回 false 时隐藏该配置项，异常时按可见处理。
    /// Optional visibility predicate; returning false hides the option, and exceptions fall back to visible.
    /// </summary>
    public System.Func<bool>? VisibleWhen { get; init; }

    /// <summary>
    /// 可选只读条件；返回 true 时显示但禁止编辑，异常时按可编辑处理。
    /// Optional read-only predicate; returning true blocks editing, and exceptions fall back to editable.
    /// </summary>
    public System.Func<bool>? ReadOnlyWhen { get; init; }

    /// <summary>
    /// 可选渲染页面 ID；为空时使用 PageId。
    /// Optional render page ID; PageId is used when this is empty.
    /// </summary>
    public string? RenderPageId { get; init; }

    /// <summary>
    /// 所属模组 GUID；为空表示旧版全局配置项。
    /// Owning mod GUID; empty for legacy global options.
    /// </summary>
    public string OwnerModGuid { get; init; } = string.Empty;
}
