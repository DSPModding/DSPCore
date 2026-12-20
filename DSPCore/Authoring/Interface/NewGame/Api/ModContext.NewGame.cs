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
}

/// <summary>订阅本模组的新游戏回调。Subscribes to new games for the bound mod.</summary>
public static class NewGameExtensions
{
    /// <summary>订阅新游戏创建成功事件，演示与读档时跳过。Subscribes to successful new-game creation, skipping demos and loads.</summary>
    /// <returns>释放后不再接收后续新游戏事件。Dispose to skip future new-game events.</returns>
    public static IDisposable OnNewGame(this ModContext mod, Action<GameData> callback)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return NewGameRuntime.RegisterCallback(mod.Guid, callback);
    }
}
