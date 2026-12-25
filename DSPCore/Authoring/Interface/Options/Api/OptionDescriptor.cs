namespace DSPCore;

/// <summary>
/// 描述一个由 DSPCore 绑定的配置项。
/// Describes a configuration option bound by DSPCore.
/// </summary>
internal sealed record OptionDescriptor
{
    internal OptionDescriptor(
        string Section,
        string Key,
        string DefaultValue,
        string Description,
        string? PageId = null,
        OptionValueKind Kind = OptionValueKind.String,
        string? DisplayName = null,
        OptionChoice[]? Choices = null,
        double? Minimum = null,
        double? Maximum = null,
        double? Step = null)
    {
        this.Section = Section;
        this.Key = Key;
        this.DefaultValue = DefaultValue;
        this.Description = Description;
        this.PageId = PageId;
        this.Kind = Kind;
        this.DisplayName = DisplayName;
        this.Choices = Choices;
        this.Minimum = Minimum;
        this.Maximum = Maximum;
        this.Step = Step;
    }

    /// <summary>按原有顺序解构配置项。Deconstructs the option in its original field order.</summary>
    public void Deconstruct(
        out string Section,
        out string Key,
        out string DefaultValue,
        out string Description,
        out string? PageId,
        out OptionValueKind Kind,
        out string? DisplayName,
        out OptionChoice[]? Choices,
        out double? Minimum,
        out double? Maximum,
        out double? Step)
    {
        Section = this.Section;
        Key = this.Key;
        DefaultValue = this.DefaultValue;
        Description = this.Description;
        PageId = this.PageId;
        Kind = this.Kind;
        DisplayName = this.DisplayName;
        Choices = this.Choices;
        Minimum = this.Minimum;
        Maximum = this.Maximum;
        Step = this.Step;
    }

    /// <summary>配置分区。Config section.</summary>
    public string Section { get; init; }

    /// <summary>配置键。Config key.</summary>
    public string Key { get; init; }

    /// <summary>默认值。Default value.</summary>
    public string DefaultValue { get; init; }

    /// <summary>配置说明。Config description.</summary>
    public string Description { get; init; }

    /// <summary>可选设置页面 ID。Optional settings page ID.</summary>
    public string? PageId { get; init; }

    /// <summary>基础控件类型。Basic control type.</summary>
    public OptionValueKind Kind { get; init; }

    /// <summary>可选显示名称。Optional display name.</summary>
    public string? DisplayName { get; init; }

    /// <summary>可选候选项及显示名称。Optional selectable choices with display names.</summary>
    public OptionChoice[]? Choices { get; init; }

    /// <summary>可选最小值。Optional minimum value.</summary>
    public double? Minimum { get; init; }

    /// <summary>可选最大值。Optional maximum value.</summary>
    public double? Maximum { get; init; }

    /// <summary>可选步进值。Optional step value.</summary>
    public double? Step { get; init; }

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
    public bool ShowInSettings { get; init; }

    internal bool ApplyImmediately { get; init; }

    internal bool UsesExistingEntry { get; init; }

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

    internal string OwnerModGuid { get; init; } = string.Empty;
    internal System.Action? OnClick { get; init; }
}
