namespace DSPCore;

/// <summary>
/// 描述一个可重绑定按键。
/// Describes a rebindable key binding.
/// </summary>
internal sealed record KeyBindDescriptor
{
    internal KeyBindDescriptor(string Id, string OwnerModGuid, string DisplayName, string DefaultKey,
        CoreKeyAction Action = CoreKeyAction.Press, int ConflictGroup = 0, bool CanOverride = true,
        System.Action? Callback = null)
    {
        this.Id = Id;
        this.OwnerModGuid = OwnerModGuid;
        this.DisplayName = DisplayName;
        this.DefaultKey = DefaultKey;
        this.Action = Action;
        this.ConflictGroup = ConflictGroup;
        this.CanOverride = CanOverride;
        this.Callback = Callback;
    }

    /// <summary>按键 ID。Key binding id.</summary>
    public string Id { get; }

    /// <summary>声明方模组 GUID。Declaring mod GUID.</summary>
    public string OwnerModGuid { get; }

    /// <summary>显示名称本地化键或文本。Display name localization key or text.</summary>
    public string DisplayName { get; }

    /// <summary>默认按键文本。Default key text.</summary>
    public string DefaultKey { get; }

    /// <summary>触发方式。Trigger action.</summary>
    public CoreKeyAction Action { get; }

    /// <summary>冲突组。Conflict group.</summary>
    public int ConflictGroup { get; }

    /// <summary>玩家是否可以重绑定。Whether players can rebind it.</summary>
    public bool CanOverride { get; }

    /// <summary>触发回调。Trigger callback.</summary>
    public System.Action? Callback { get; }
}
