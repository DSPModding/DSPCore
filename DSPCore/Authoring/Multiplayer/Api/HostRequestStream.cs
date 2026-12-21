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
    private readonly Dictionary<ushort, (int Visit, long Sequence)> received = new();
    private readonly int lengthLimit;
    private int generation;

    /// <summary>创建逐次指定长度上限的请求流。Creates a stream with a per-dispatch size limit.</summary>
    public HostRequestStream() : this(int.MaxValue) { }

    internal HostRequestStream(int maxLength)
    {
        if (maxLength < 16) throw new ArgumentOutOfRangeException(nameof(maxLength));
        lengthLimit = maxLength;
        MultiplayerPragmaticRuntime.Initialize();
    }

    /// <summary>按创建时指定的长度上限校验请求。Validates the request against the configured length limit.</summary>
    public bool Dispatch(byte[] payload, MultiplayerPacketContext context, long room, Action<BinaryReader, ushort> handle) =>
        Dispatch(payload, context, room, lengthLimit, handle);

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
        if (context == null || payload == null || payload.Length < 16 || payload.Length > Math.Min(maxLength, lengthLimit)) return false;
        if (room == 0 || !Multiplayer.IsConnectedRemoteClient(context)) return false;
        ushort player = context.SenderPlayerId;
        using var reader = new BinaryReader(new MemoryStream(payload, false));
        if (reader.ReadInt64() != room) return false;
        long sequence = reader.ReadInt64();
        if (generation != MultiplayerPragmaticRuntime.HostGeneration)
        {
            Clear();
            generation = MultiplayerPragmaticRuntime.HostGeneration;
        }
        int visit = MultiplayerSessionRegistry.PlayerVisit(player);
        if (sequence <= 0 || (received.TryGetValue(player, out var last) && last.Visit == visit && sequence <= last.Sequence)) return false;
        received[player] = (visit, sequence);
        handle(reader, player);
        return true;
    }
}
