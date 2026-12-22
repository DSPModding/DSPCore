namespace DSPCore;

/// <summary>
/// 描述一个 DSPCore 分页。
/// Describes a DSPCore tab.
/// </summary>
internal sealed record CoreTabDescriptor
{
    internal CoreTabDescriptor(string Id, string OwnerModGuid, string Title, string IconId, int Order = 0)
    {
        this.Id = Id;
        this.OwnerModGuid = OwnerModGuid;
        this.Title = Title;
        this.IconId = IconId;
        this.Order = Order;
    }

    /// <summary>分页 ID。Tab id.</summary>
    public string Id { get; }

    /// <summary>声明方模组 GUID。Declaring mod GUID.</summary>
    public string OwnerModGuid { get; }

    /// <summary>分页标题本地化键或文本。Tab title localization key or text.</summary>
    public string Title { get; }

    /// <summary>分页图标 ID。Tab icon id.</summary>
    public string IconId { get; }

    /// <summary>排序值。Sort order.</summary>
    public int Order { get; }
}
