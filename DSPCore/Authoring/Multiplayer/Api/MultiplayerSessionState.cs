using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>描述当前联机会话快照。Describes the current multiplayer session snapshot.</summary>
public sealed record MultiplayerSessionState
{
    internal MultiplayerSessionState(bool IsActive, bool IsHost, bool IsClient, ushort LocalPlayerId, IReadOnlyList<ushort> PlayerIds)
    {
        this.IsActive = IsActive;
        this.IsHost = IsHost;
        this.IsClient = IsClient;
        this.LocalPlayerId = LocalPlayerId;
        this.PlayerIds = PlayerIds;
    }

    /// <summary>是否处于联机会话中。Indicates whether a multiplayer session is active.</summary>
    public bool IsActive { get; }

    /// <summary>本端是否为主机。Indicates whether the local side is the host.</summary>
    public bool IsHost { get; }

    /// <summary>本端是否为客户端。Indicates whether the local side is a client.</summary>
    public bool IsClient { get; }

    /// <summary>本端玩家编号，尚未分配时为零。Gets the local player ID, or zero until assigned.</summary>
    public ushort LocalPlayerId { get; internal init; }

    internal IReadOnlyList<ushort> PlayerIds { get; init; }

    /// <summary>会话发布时已知的在线玩家，包含已分配编号的本机。Gets known connected players at publication, including the local player once assigned.</summary>
    public IReadOnlyList<MultiplayerPlayer> Players { get; private init; } = Array.Empty<MultiplayerPlayer>();

    internal MultiplayerSessionState CapturePlayers()
    {
        if (!IsActive) return this;
        var players = new List<MultiplayerPlayer>();
        var ids = new HashSet<ushort>();
        void Add(ushort id)
        {
            if (id == 0 || !ids.Add(id)) return;
            bool local = id == LocalPlayerId;
            Multiplayer.TryGetPlayerState(id, out var state);
            players.Add(new MultiplayerPlayer(id, local, local && IsHost, state));
        }
        Add(LocalPlayerId);
        if (PlayerIds != null)
            foreach (var id in PlayerIds) Add(id);
        return this with { Players = players.AsReadOnly() };
    }

    /// <summary>单机状态。Gets the single-player state.</summary>
    public static MultiplayerSessionState Inactive { get; } = new(false, false, false, 0, Array.Empty<ushort>());
}

/// <summary>会话名单中的玩家身份及位置快照。Describes one player's identity and position in the session roster.</summary>
public readonly record struct MultiplayerPlayer
{
    internal MultiplayerPlayer(ushort id, bool local, bool host, MultiplayerPlayerState state)
    {
        Id = id;
        Username = state.Username ?? string.Empty;
        IsLocal = local;
        IsHost = host;
        IsConnected = true;
        PlanetId = state.PlanetId;
        StarId = state.StarId;
        Position = new VectorLF3(state.UPositionX, state.UPositionY, state.UPositionZ);
    }

    /// <summary>本次会话的玩家编号。Gets the player's session ID.</summary>
    public ushort Id { get; }

    /// <summary>玩家名称，未知时为空。Gets the player name, or an empty string when unknown.</summary>
    public string Username { get; }

    /// <summary>该玩家是否为本机。Indicates whether this is the local player.</summary>
    public bool IsLocal { get; }

    /// <summary>该玩家是否为已知主机。Indicates whether this player is the known host.</summary>
    public bool IsHost { get; }

    /// <summary>生成名单时该玩家是否在线。Indicates whether the player was connected when the roster was captured.</summary>
    public bool IsConnected { get; }

    /// <summary>所在星球编号，未知时为零。Gets the planet ID, or zero when unknown.</summary>
    public int PlanetId { get; }

    /// <summary>所在恒星编号，未知时为零。Gets the star ID, or zero when unknown.</summary>
    public int StarId { get; }

    /// <summary>玩家的宇宙坐标，未知时为零向量。Gets the player's universe position, or the zero vector when unknown.</summary>
    public VectorLF3 Position { get; }
}
