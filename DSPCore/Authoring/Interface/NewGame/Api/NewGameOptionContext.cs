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
    /// 设置当前模组在「模组开局设定」子页面中显示的分组名称或本地化键。
    /// Sets the display title or localization key shown for this mod's section in the mod new-game settings page.
    /// </summary>
    /// <param name="title">模组显示名称或本地化键。Mod display name or localization key.</param>
    /// <returns>当前上下文以支持链式调用。Current context for fluent chaining.</returns>
    public NewGameOptionContext SetModTitle(string title)
    {
        NewGameRuntime.RegisterModTitle(OwnerModGuid, title);
        return this;
    }

    /// <summary>
    /// 在星系选择界面的「模组开局设定」子页面注册一个新游戏开关选项并返回描述对象。
    /// Registers a new-game toggle option in the galaxy-select mod new-game settings page and returns its descriptor.
    /// </summary>
    /// <param name="id">模组内选项 ID。Option ID within the mod.</param>
    /// <param name="title">标题文本或本地化键。Title text or localization key.</param>
    /// <param name="tip">提示文本或本地化键。Tooltip text or localization key.</param>
    /// <param name="defaultValue">默认开关值。Default toggle value.</param>
    /// <returns>注册后的选项描述。Registered option descriptor.</returns>
    public NewGameOptionDescriptor Toggle(string id, string title, string tip, bool defaultValue = false)
    {
        return NewGameRuntime.RegisterToggle(OwnerModGuid, id, title, tip, defaultValue);
    }

    /// <summary>
    /// 注册一个由动态默认值提供方与变更回调驱动的新游戏开关选项（适合与配置文件双向联动的开局选项）。
    /// Registers a new-game toggle option backed by a dynamic default provider and optional change callback (ideal for config-backed defaults).
    /// </summary>
    /// <param name="id">模组内选项 ID。Option ID within the mod.</param>
    /// <param name="title">标题文本或本地化键。Title text or localization key.</param>
    /// <param name="tip">提示文本或本地化键。Tooltip text or localization key.</param>
    /// <param name="defaultValueProvider">读取默认值的委托；注册与每次恢复默认时各求值一次，异常时回退默认值。Delegate read once per registration and once per reset; failures fall back to the default value.</param>
    /// <param name="onChanged">玩家切换该开关时触发的回调。Optional callback invoked when the player toggles the option.</param>
    /// <returns>注册后的选项描述。Registered option descriptor.</returns>
    public NewGameOptionDescriptor Toggle(
        string id,
        string title,
        string tip,
        Func<bool> defaultValueProvider,
        Action<bool>? onChanged = null)
    {
        if (defaultValueProvider == null) throw new ArgumentNullException(nameof(defaultValueProvider));
        return NewGameRuntime.RegisterToggle(OwnerModGuid, id, title, tip, false, defaultValueProvider, onChanged);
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

    /// <summary>
    /// 注册当前模组的新游戏创建完成回调。
    /// Registers a new-game-created callback for this mod.
    /// </summary>
    /// <param name="callback">新游戏回调。New-game callback.</param>
    public void OnNewGame(Action<GameData> callback)
    {
        NewGameRuntime.RegisterCallback(OwnerModGuid, callback);
    }
}
