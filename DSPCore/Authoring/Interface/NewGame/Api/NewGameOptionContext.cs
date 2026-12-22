using System;

namespace DSPCore;

/// <summary>
/// 表示绑定到单个模组的新游戏选项上下文。
/// Represents the new-game option context bound to one mod.
/// </summary>
public sealed class NewGameOptionContext
{
    internal NewGameOptionContext(string ownerModGuid)
    {
        OwnerModGuid = ownerModGuid;
    }

    /// <summary>
    /// 所属模组 GUID。
    /// Owning mod GUID.
    /// </summary>
    public string OwnerModGuid { get; }

    /// <summary>
    /// 在星系选择界面的「模组开局设定」子页面注册开关并返回本次开局的选择句柄。
    /// Registers a new-game toggle option in the galaxy-select mod new-game settings page and returns its selection handle.
    /// </summary>
    /// <param name="id">模组内选项 ID。Option ID within the mod.</param>
    /// <param name="title">标题文本或本地化键。Title text or localization key.</param>
    /// <param name="defaultValue">默认开关值。Default toggle value.</param>
    /// <param name="tip">提示文本或本地化键。Tooltip text or localization key.</param>
    /// <returns>可读取和订阅的开关。A toggle selection that supports reads and subscriptions.</returns>
    public NewGameSelection<bool> Toggle(string id, string title, bool defaultValue = false, string tip = "")
    {
        var descriptor = NewGameRuntime.RegisterToggle(OwnerModGuid, id, title, tip, defaultValue);
        return new NewGameSelection<bool>(descriptor.Id, () => descriptor.Value);
    }

    /// <summary>
    /// 注册动态默认值开关，可在返回的句柄上订阅变更。
    /// Registers a toggle with a dynamic default and returns a handle for change subscriptions.
    /// </summary>
    /// <param name="id">模组内选项 ID。Option ID within the mod.</param>
    /// <param name="title">标题文本或本地化键。Title text or localization key.</param>
    /// <param name="defaultValueProvider">读取默认值的委托；注册与每次恢复默认时各求值一次，异常时回退默认值。Delegate read once per registration and once per reset; failures fall back to the default value.</param>
    /// <param name="tip">提示文本或本地化键。Tooltip text or localization key.</param>
    /// <returns>可读取和订阅的开关。A toggle selection that supports reads and subscriptions.</returns>
    public NewGameSelection<bool> Toggle(
        string id,
        string title,
        Func<bool> defaultValueProvider,
        string tip = "")
    {
        if (defaultValueProvider == null) throw new ArgumentNullException(nameof(defaultValueProvider));
        var descriptor = NewGameRuntime.RegisterToggle(OwnerModGuid, id, title, tip, false, defaultValueProvider);
        return new NewGameSelection<bool>(descriptor.Id, () => descriptor.Value);
    }

    /// <summary>以枚举声明下拉选项，可按枚举值顺序指定翻译键。Adds an enum dropdown with optional translation keys in enum value order.</summary>
    public NewGameSelection<T> Choice<T>(string id, string title, T defaultValue, string[]? labels = null, string tip = "") where T : struct, Enum
    {
        var values = (T[])Enum.GetValues(typeof(T));
        int index = Array.IndexOf(values, defaultValue);
        if (values.Length < 2 || index < 0) throw new ArgumentOutOfRangeException(nameof(defaultValue));
        labels ??= Array.Empty<string>();
        if ((labels.Length != 0 && labels.Length != values.Length) || Array.Exists(labels, string.IsNullOrWhiteSpace))
            throw new ArgumentException("Expected one non-empty label per enum value.", nameof(labels));
        var names = labels.Length == 0 ? Enum.GetNames(typeof(T)) : (string[])labels.Clone();
        var control = NewGameRuntime.RegisterControl(OwnerModGuid, id, title, tip, new NewGameControl(typeof(T), index, 0, values.Length - 1, true, names));
        return new NewGameSelection<T>(control.Id, () => values[(int)control.Value]);
    }

    /// <summary>添加整数滑条，端点必须在单精度可精确表示的连续整数范围内。Adds an integer slider within the consecutive integer range of a float.</summary>
    public NewGameSelection<int> IntRange(string id, string title, int defaultValue, (int Minimum, int Maximum) range, string tip = "")
    {
        var (min, max) = range;
        if (min < -16777216 || max > 16777216 || defaultValue < min || defaultValue > max) throw new ArgumentOutOfRangeException(nameof(defaultValue));
        var control = NewGameRuntime.RegisterControl(OwnerModGuid, id, title, tip, new NewGameControl(typeof(int), defaultValue, min, max, true));
        return new NewGameSelection<int>(control.Id, () => (int)control.Value);
    }

    /// <summary>添加连续数值滑条，端点、跨度和默认值必须有限。Adds a continuous slider with finite bounds, span and default.</summary>
    public NewGameSelection<float> FloatRange(string id, string title, float defaultValue, (float Minimum, float Maximum) range, string tip = "")
    {
        var (min, max) = range;
        var control = NewGameRuntime.RegisterControl(OwnerModGuid, id, title, tip, new NewGameControl(typeof(float), defaultValue, min, max, false));
        return new NewGameSelection<float>(control.Id, () => control.Value);
    }

    /// <summary>
    /// 查询当前模组某个新游戏开关的当前取值。
    /// Reads the current value of one new-game toggle owned by this mod.
    /// </summary>
    /// <param name="id">模组内选项 ID。Option ID within the mod.</param>
    /// <returns>当前开关值；未注册时返回 false。Current toggle value, or false when unregistered.</returns>
    public bool IsEnabled(string id)
    {
        return NewGameRuntime.IsEnabled(NewGameRuntime.QualifyId(OwnerModGuid, id));
    }
}
