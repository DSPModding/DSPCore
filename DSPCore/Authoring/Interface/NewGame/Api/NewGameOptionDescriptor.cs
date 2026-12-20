namespace DSPCore;

/// <summary>
/// 描述一个显示在星系选择界面的新游戏开关选项。
/// Describes a new-game toggle option shown on the galaxy select screen.
/// </summary>
public sealed record NewGameOptionDescriptor
{
    internal NewGameOptionDescriptor(string OwnerModGuid, string Id, string Title, string Tip, bool DefaultValue)
    {
        this.OwnerModGuid = OwnerModGuid;
        this.Id = Id;
        this.Title = Title;
        this.Tip = Tip;
        this.DefaultValue = DefaultValue;
    }

    /// <summary>所属模组 GUID。Owning mod GUID.</summary>
    public string OwnerModGuid { get; }

    /// <summary>跨模组限定后的选项 ID。Option ID qualified across mods.</summary>
    public string Id { get; }

    /// <summary>标题文本或本地化键。Title text or localization key.</summary>
    public string Title { get; }

    /// <summary>提示文本或本地化键。Tooltip text or localization key.</summary>
    public string Tip { get; }

    /// <summary>默认开关值。Default toggle value.</summary>
    public bool DefaultValue { get; }

    /// <summary>读取本次开局的选择。Reads the selection for this new game.</summary>
    public bool Value => NewGameRuntime.IsEnabled(Id);
}

/// <summary>
/// 描述一个选项在星系选择界面的当前取值。
/// Describes the current value of one option on the galaxy select screen.
/// </summary>
/// <param name="Id">跨模组限定后的选项 ID。Option ID qualified across mods.</param>
/// <param name="Title">标题文本或本地化键。Title text or localization key.</param>
/// <param name="Tip">提示文本或本地化键。Tooltip text or localization key.</param>
/// <param name="Value">当前开关值。Current toggle value.</param>
internal readonly record struct NewGameToggleState(string Id, string Title, string Tip, bool Value);

/// <summary>
/// 描述按模组归类的新游戏选项分组。
/// Describes one mod's ordered group of new-game options.
/// </summary>
/// <param name="OwnerModGuid">所属模组 GUID。Owning mod GUID.</param>
/// <param name="ModTitle">模组显示标题或本地化键。Mod display title or localization key.</param>
/// <param name="Options">该模组注册的开关列表。Ordered toggle states registered by this mod.</param>
internal sealed record NewGameModGroup(string OwnerModGuid, string ModTitle, NewGameToggleState[] Options);
