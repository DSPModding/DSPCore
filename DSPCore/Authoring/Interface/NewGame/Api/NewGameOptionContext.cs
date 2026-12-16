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
    /// 在星系选择界面注册一个新游戏开关选项并返回描述对象。
    /// Registers a new-game toggle option on the galaxy select screen and returns its descriptor.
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
