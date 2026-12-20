namespace DSPCore;

/// <summary>
/// 表示联机会话中某位玩家的只读位置与身份快照。
/// Read-only snapshot of a player's identity and location in a multiplayer session.
/// </summary>
/// <param name="PlayerId">联机玩家 ID。Multiplayer player ID.</param>
/// <param name="PlanetId">所在星球 ID；位于太空时为 0。Current planet ID, or 0 in space.</param>
/// <param name="StarId">所在星系 ID；未知时为 0。Current star ID, or 0 when unknown.</param>
/// <param name="UPositionX">宇宙绝对坐标 X。Universe position X.</param>
/// <param name="UPositionY">宇宙绝对坐标 Y。Universe position Y.</param>
/// <param name="UPositionZ">宇宙绝对坐标 Z。Universe position Z.</param>
/// <param name="LocalX">星球局部坐标 X。Local planet position X.</param>
/// <param name="LocalY">星球局部坐标 Y。Local planet position Y.</param>
/// <param name="LocalZ">星球局部坐标 Z。Local planet position Z.</param>
/// <param name="Username">玩家名称。Player display name.</param>
public readonly record struct MultiplayerPlayerState(
    ushort PlayerId,
    int PlanetId,
    int StarId,
    double UPositionX,
    double UPositionY,
    double UPositionZ,
    float LocalX,
    float LocalY,
    float LocalZ,
    string Username);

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
