using System;
using System.Collections.Generic;
using System.IO;

namespace DSPCore;

/// <summary>
/// 校验共享同一房间号和递增序号的主机请求，按发送玩家去重。
/// Validates host requests sharing a room and monotonically increasing sequence, deduplicating per sender.
/// </summary>
public sealed class HostRequestStream
{
    private readonly Dictionary<ushort, long> received = new();

    /// <summary>玩家离开时释放该编号的序号。Forgets a departing player's sequence.</summary>
    public void Remove(ushort player) => received.Remove(player);

    /// <summary>切换世界时清空全部玩家的序号。Clears all sequences when changing worlds.</summary>
    public void Clear() => received.Clear();

    /// <summary>
    /// 在主机主线程读取两个 Int64 和请求正文。长度上限包含 16 字节头，序号在调用业务处理器前消耗。
    /// Reads two Int64 fields and the body on the host main thread. The limit includes the 16-byte header and the sequence is consumed before dispatch.
    /// </summary>
    public bool Dispatch(byte[] payload, MultiplayerPacketContext context, long room, int maxLength, Action<BinaryReader, ushort> handle)
    {
        if (handle == null) throw new ArgumentNullException(nameof(handle));
        if (context == null || payload == null || payload.Length < 16 || payload.Length > maxLength) return false;
        var session = Multiplayer.Session;
        ushort player = context.SenderPlayerId;
        if (!session.IsActive || !session.IsHost || context.IsLocalEcho || context.SenderIsHost || room == 0
            || player == 0 || player == session.LocalPlayerId) return false;
        var players = session.Players;
        if (players == null) return false;
        if (players.Count > 0)
        {
            int i = 0;
            while (i < players.Count && players[i] != player) i++;
            if (i == players.Count) return false;
        }
        using var reader = new BinaryReader(new MemoryStream(payload, false));
        if (reader.ReadInt64() != room) return false;
        long sequence = reader.ReadInt64();
        received.TryGetValue(player, out long last);
        if (sequence <= last) return false;
        received[player] = sequence;
        handle(reader, player);
        return true;
    }
}
