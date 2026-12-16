using System;

namespace DSPCore;

/// <summary>
/// 描述一个离散候选项的存储值与可选显示名称。
/// Describes the stored value and optional display name of a discrete choice.
/// </summary>
/// <param name="Value">写入配置的原始值。Raw value written to config.</param>
/// <param name="DisplayName">可选显示名称或本地化键；为空时显示原始值。Optional display name or localization key; the raw value is shown when empty.</param>
public sealed record OptionChoice(string Value, string? DisplayName = null)
{
    /// <summary>
    /// 把原始字符串值转换为仅含原始值的候选项。
    /// Converts a raw string value into a choice that only carries the raw value.
    /// </summary>
    /// <param name="value">写入配置的原始值。Raw value written to config.</param>
    public static implicit operator OptionChoice(string value)
    {
        return new OptionChoice(value ?? string.Empty);
    }
}

/// <summary>
/// 描述短配置入口在原版设置窗口 DSPCore 分页中的展示元数据。
/// Describes presentation metadata for short option entries on the DSPCore page inside the vanilla option window.
/// </summary>
/// <param name="PageId">可选设置页面 ID。Optional settings page id.</param>
/// <param name="DisplayName">可选显示名称。Optional display name.</param>
public sealed record OptionUi(string? PageId = null, string? DisplayName = null)
{
    /// <summary>
    /// 空展示元数据。
    /// Empty presentation metadata.
    /// </summary>
    public static OptionUi Empty { get; } = new();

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
    /// 是否在游戏原版设置窗口的「模组设置」分页中显示此配置项；默认为 false，仅作者显式开启时才显示。
    /// Whether this option appears in the vanilla option window's Mod Settings tab; defaults to false so only author-opted-in options are shown.
    /// </summary>
    public bool ShowInSettingsPage { get; init; }

    /// <summary>
    /// 可选悬停提示文本或本地化键，两个设置界面按同一份文本展示。
    /// Optional hover tooltip text or localization key shown identically by both settings surfaces.
    /// </summary>
    public string? Tooltip { get; init; }

    /// <summary>
    /// 可选数值显示格式，例如百分比 "P0"；两个设置界面按同一格式显示数值标签。
    /// Optional numeric display format such as the percent format "P0"; both settings surfaces render value labels with it.
    /// </summary>
    public string? Format { get; init; }

    /// <summary>
    /// 可选离散候选项及其显示名称，顺序即下拉列表与滑条顺序。
    /// Optional discrete choices with display names; the order defines dropdown and slider order.
    /// </summary>
    public OptionChoice[]? Choices { get; init; }

    /// <summary>
    /// 可选可用条件；返回 false 时两个设置界面的控件都变为不可编辑，异常时按可用处理。
    /// Optional availability predicate; returning false disables the control in both settings surfaces, and exceptions fall back to enabled.
    /// </summary>
    public Func<bool>? EnabledWhen { get; init; }

    /// <summary>
    /// 可选可见条件；返回 false 时两个设置界面都不显示该配置项，异常时按可见处理。
    /// Optional visibility predicate; returning false hides the option in both settings surfaces, and exceptions fall back to visible.
    /// </summary>
    public Func<bool>? VisibleWhen { get; init; }

    /// <summary>
    /// 可选只读条件；返回 true 时两个设置界面保持显示但禁止编辑，异常时按可编辑处理。
    /// Optional read-only predicate; returning true keeps the option visible but blocks editing in both settings surfaces, and exceptions fall back to editable.
    /// </summary>
    public Func<bool>? ReadOnlyWhen { get; init; }

    internal bool ApplyImmediately { get; init; }

    internal string OwnerModGuid { get; init; } = string.Empty;
}
