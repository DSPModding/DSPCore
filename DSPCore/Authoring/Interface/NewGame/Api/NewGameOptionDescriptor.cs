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
/// <param name="Control">数值或枚举控件，开关为空。Numeric or enum control, null for toggles.</param>
internal readonly record struct NewGameToggleState(string Id, string Title, string Tip, bool Value, NewGameControl? Control = null);

/// <summary>
/// 描述按模组归类的新游戏选项分组。
/// Describes one mod's ordered group of new-game options.
/// </summary>
/// <param name="OwnerModGuid">所属模组 GUID。Owning mod GUID.</param>
/// <param name="ModTitle">模组显示标题或本地化键。Mod display title or localization key.</param>
/// <param name="Options">该模组注册的开关列表。Ordered toggle states registered by this mod.</param>
internal sealed record NewGameModGroup(string OwnerModGuid, string ModTitle, NewGameToggleState[] Options);

/// <summary>读取本次开局选定的数值或枚举。Reads a numeric or enum selection for the current new game.</summary>
public sealed class NewGameSelection<T>
{
    private readonly System.Func<T> read;
    internal NewGameSelection(System.Func<T> read) => this.read = read;

    /// <summary>玩家当前选择，进入星系选择界面时恢复默认值。Current selection, reset on opening galaxy selection.</summary>
    public T Value => read();
}

internal sealed class NewGameControl
{
    internal readonly float Minimum, Maximum, Default;
    internal readonly bool Whole;
    internal readonly string[]? Labels;
    internal readonly System.Type Type;
    internal float Value { get; private set; }

    internal NewGameControl(System.Type type, float initial, float min, float max, bool whole, string[]? labels = null)
    {
        if (float.IsInfinity(max - min) || !(min < max)) throw new System.ArgumentOutOfRangeException(nameof(max));
        if (!(initial >= min && initial <= max)) throw new System.ArgumentOutOfRangeException(nameof(initial));
        Type = type;
        Value = Default = initial;
        Minimum = min;
        Maximum = max;
        Whole = whole;
        Labels = labels;
    }

    internal void Select(float value)
    {
        if (value >= Minimum && value <= Maximum) Value = Whole ? (float)System.Math.Round(value) : value;
    }
}
