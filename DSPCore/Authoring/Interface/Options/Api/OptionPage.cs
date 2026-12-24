namespace DSPCore;

/// <summary>
/// 表示一个已注册的 DSPCore 设置页面上下文。
/// Represents a registered DSPCore option page context.
/// </summary>
public sealed class OptionPage
{
    private bool defaultShowInSettings;

    internal OptionPage(OptionPageDescriptor descriptor)
    {
        Descriptor = descriptor;
    }

    /// <summary>
    /// 在模组设置中显示此页面下各分区后续绑定的选项，并返回当前页面。
    /// Shows subsequent bindings through this page's sections in Mod Settings and returns this page.
    /// </summary>
    public OptionPage ShowInSettings()
    {
        defaultShowInSettings = true;
        return this;
    }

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
