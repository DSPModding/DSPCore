namespace DSPCore;

/// <summary>
/// 表示一个已注册的 DSPCore 设置页面上下文。
/// Represents a registered DSPCore option page context.
/// </summary>
public sealed class OptionPage
{
    private readonly bool defaultShowInSettings;

    internal OptionPage(OptionPageDescriptor descriptor, bool defaultShowInSettings = false)
    {
        Descriptor = descriptor;
        this.defaultShowInSettings = defaultShowInSettings;
    }

    /// <summary>
    /// 返回一个页面视图，在模组设置中显示通过该视图的分区绑定的选项。
    /// Returns a page view that shows options bound through its sections in Mod Settings.
    /// </summary>
    public OptionPage ShowInSettings() => defaultShowInSettings ? this : new OptionPage(Descriptor, true);

    internal OptionPageDescriptor Descriptor { get; }

    /// <summary>
    /// 页面稳定 ID。
    /// Stable page ID.
    /// </summary>
    public string PageId => Descriptor.PageId;

    /// <summary>
    /// 所属模组 GUID。
    /// Owner mod GUID.
    /// </summary>
    public string OwnerModGuid => Descriptor.OwnerModGuid;

    /// <summary>
    /// 页面标题。
    /// Page title.
    /// </summary>
    public string Title => Descriptor.Title;

    /// <summary>
    /// 获取页面内的配置分区上下文。
    /// Gets an option section context within this page.
    /// </summary>
    /// <param name="section">配置分区。Config section.</param>
    /// <returns>配置分区上下文。Option section context.</returns>
    public OptionSection Section(string section)
    {
        return new OptionSection(this, section);
    }

    internal OptionUi WithPage(OptionUi? ui, bool forceShowInSettings = false)
    {
        var metadata = ui ?? OptionUi.Empty;
        return metadata with
        {
            PageId = PageId,
            ShowInSettings = defaultShowInSettings || forceShowInSettings || metadata.ShowInSettings,
            OwnerModGuid = OwnerModGuid
        };
    }
}
