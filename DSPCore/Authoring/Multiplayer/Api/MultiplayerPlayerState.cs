namespace DSPCore;

/// <summary>
/// 表示联机会话中某位玩家的只读位置与身份快照。
/// Read-only snapshot of a player's identity and location in a multiplayer session.
/// </summary>
public readonly record struct MultiplayerPlayerState
{
    internal MultiplayerPlayerState(ushort PlayerId, int PlanetId, int StarId, double UPositionX, double UPositionY,
        double UPositionZ, float LocalX, float LocalY, float LocalZ, string Username)
    {
        this.PlayerId = PlayerId;
        this.PlanetId = PlanetId;
        this.StarId = StarId;
        this.UPositionX = UPositionX;
        this.UPositionY = UPositionY;
        this.UPositionZ = UPositionZ;
        this.LocalX = LocalX;
        this.LocalY = LocalY;
        this.LocalZ = LocalZ;
        this.Username = Username;
    }

    /// <summary>联机玩家编号。Gets the player ID.</summary>
    public ushort PlayerId { get; }

    /// <summary>所在星球编号，位于太空时为零。Gets the planet ID, or zero in space.</summary>
    public int PlanetId { get; }

    /// <summary>所在星系编号，未知时为零。Gets the star ID, or zero if unknown.</summary>
    public int StarId { get; }

    /// <summary>宇宙绝对坐标 X。Gets the universe X coordinate.</summary>
    public double UPositionX { get; }

    /// <summary>宇宙绝对坐标 Y。Gets the universe Y coordinate.</summary>
    public double UPositionY { get; }

    /// <summary>宇宙绝对坐标 Z。Gets the universe Z coordinate.</summary>
    public double UPositionZ { get; }

    /// <summary>星球局部坐标 X。Gets the local X coordinate.</summary>
    public float LocalX { get; }

    /// <summary>星球局部坐标 Y。Gets the local Y coordinate.</summary>
    public float LocalY { get; }

    /// <summary>星球局部坐标 Z。Gets the local Z coordinate.</summary>
    public float LocalZ { get; }

    /// <summary>玩家名称。Gets the player's display name.</summary>
    public string Username { get; }
}

/// <summary>
/// 由联机适配器可选实现的只读玩家位置与状态查询能力。
/// Optional read-only player state query capability implemented by multiplayer transports.
/// </summary>
internal interface IMultiplayerPlayerStateProvider
{
    /// <summary>
    /// 尝试查询指定联机玩家的当前只读位置与身份状态。
    /// Tries to query the current read-only location and identity state for a multiplayer player.
    /// </summary>
    /// <param name="playerId">目标玩家 ID。Target player ID.</param>
    /// <param name="state">查得的玩家状态。Resolved player state.</param>
    /// <returns>查到玩家时返回 true。Returns true when the player is found.</returns>
    bool TryGetPlayerState(ushort playerId, out MultiplayerPlayerState state);
}
