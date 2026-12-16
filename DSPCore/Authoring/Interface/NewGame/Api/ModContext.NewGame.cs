using System;

namespace DSPCore;

public sealed partial class ModContext
{
    private NewGameOptionContext? newGameOptions;

    /// <summary>
    /// 当前模组的新游戏选项上下文。
    /// New-game option context scoped to this mod.
    /// </summary>
    public NewGameOptionContext NewGameOptions => newGameOptions ??= new NewGameOptionContext(Guid);

    /// <summary>
    /// 注册新游戏创建完成后的回调；演示与读档不会触发。
    /// Registers a callback invoked after a new game is created; demo and save loading never trigger it.
    /// </summary>
    /// <param name="callback">新游戏回调。New-game callback.</param>
    public void OnNewGame(Action<GameData> callback)
    {
        NewGameRuntime.RegisterCallback(Guid, callback);
    }
}
