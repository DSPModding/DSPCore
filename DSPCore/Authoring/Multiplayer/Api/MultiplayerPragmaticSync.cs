using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace DSPCore;

/// <summary>
/// 低代码、允许适度延迟误差的主机权威自动快照同步通道：主机标脏后按最小间隔节流推送给客户端，新玩家进房自动同步。
/// Low-code host-authoritative snapshot sync channel: throttles dirty updates from host to clients and syncs joining players automatically.
/// </summary>
public sealed class AutoSyncChannel
{
    private readonly string packetId;
    private readonly string ownerModGuid;
    private readonly Action<BinaryWriter> writeSnapshot;
    private readonly Action<BinaryReader> readSnapshot;
    private readonly long minIntervalTicks;
    private long lastSentTicks;
    private volatile bool dirty;
    private volatile bool retired;

    internal AutoSyncChannel(
        string id,
        string ownerModGuid,
        Action<BinaryWriter> writeSnapshot,
        Action<BinaryReader> readSnapshot,
        float minIntervalSeconds)
    {
        Id = id;
        this.ownerModGuid = ownerModGuid;
        this.writeSnapshot = writeSnapshot;
        this.readSnapshot = readSnapshot;
        packetId = $"dspcore.autosync.{ownerModGuid}.{id}";
        minIntervalTicks = (long)(Math.Max(0.05d, minIntervalSeconds) * Stopwatch.Frequency);
    }

    /// <summary>通道稳定 ID。Stable channel ID.</summary>
    public string Id { get; }

    /// <summary>当前是否有待推送的脏状态。Whether a dirty snapshot is pending broadcast.</summary>
    public bool IsDirty => dirty;

    internal string PacketId => packetId;
    internal bool UsesJoinState { get; init; }

    internal void RegisterPackets()
    {
        Multiplayer.RegisterPacket(packetId, ownerModGuid, (payload, context) =>
        {
            if (!Multiplayer.IsClient || !context.SenderIsHost || context.IsLocalEcho) return;
            try
            {
                Multiplayer.Read(payload, readSnapshot);
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(ownerModGuid, ex, new ErrorDiagnosticContext(Note: $"AutoSync {Id} import failed"));
            }
        });
    }

    /// <summary>
    /// 标记状态已变化；单机或客户端调用为零开销空操作，主机端将按节流间隔自动推送快照给所有客户端。
    /// Marks state dirty; no-op in single-player or on clients, and throttles a host broadcast to clients.
    /// </summary>
    public void MarkDirty()
    {
        if (retired || !Multiplayer.IsHost) return;
        if (!dirty)
        {
            dirty = true;
            MultiplayerPragmaticRuntime.NotifyDirty();
        }
    }

    /// <summary>
    /// 主机端立即无视节流推送当前快照给所有客户端。
    /// Immediately broadcasts the current snapshot from host to all clients regardless of throttle interval.
    /// </summary>
    public bool FlushNow()
    {
        if (retired || !Multiplayer.IsHost) return false;
        return Broadcast(Stopwatch.GetTimestamp());
    }

    internal void Retire()
    {
        retired = true;
        ResetPending();
    }

    internal void ResetPending()
    {
        dirty = false;
        lastSentTicks = 0;
    }

    private bool Broadcast(long nowTicks)
    {
        // Clear first so a callback that changes state during serialization can schedule another send.
        dirty = false;
        lastSentTicks = nowTicks;
        try
        {
            var payload = Multiplayer.Write(writeSnapshot);
            if (retired || !Multiplayer.IsHost) return false;
            if (Multiplayer.SendPacket(packetId, payload)) return true;
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(ownerModGuid, ex, new ErrorDiagnosticContext(Note: $"AutoSync {Id} export failed"));
        }
        MarkDirty();
        return false;
    }

    /// <summary>
    /// 主机端向指定玩家定向发送一次当前快照（常用于新玩家入房补全）。
    /// Sends the current snapshot from host to a single target player.
    /// </summary>
    public bool SyncToPlayer(ushort playerId)
    {
        if (retired || !Multiplayer.IsHost || playerId == 0 || playerId == Multiplayer.Session.LocalPlayerId) return false;
        byte[] payload = Multiplayer.Write(writeSnapshot);
        return !retired && Multiplayer.IsHost && Multiplayer.SendPacketToPlayer(playerId, packetId, payload);
    }

    internal bool TryFlushIfDue(long nowTicks)
    {
        if (!dirty) return false;
        if (!Multiplayer.IsHost)
        {
            dirty = false;
            return false;
        }

        if (lastSentTicks != 0 && nowTicks - lastSentTicks < minIntervalTicks)
        {
            return true; // still dirty, check again next tick
        }

        Broadcast(nowTicks);
        return dirty;
    }
}

/// <summary>
/// 主机权威托管同步值：主机赋值后自动节流广播给所有客户端并在客户端触发 Changed，单机下作为普通响应式值零开销运行。
/// Host-authoritative synced value: host writes broadcast to clients with throttling and raise Changed; runs locally with zero overhead in single-player.
/// </summary>
/// <typeparam name="T">同步值类型。Synchronized value type.</typeparam>
public sealed class SyncedValue<T>
{
    private readonly AutoSyncChannel channel;
    private T currentValue;

    internal SyncedValue(
        string id,
        string ownerModGuid,
        T defaultValue,
        Action<BinaryWriter, T> write,
        Func<BinaryReader, T> read,
        float minIntervalSeconds)
    {
        Id = id;
        DefaultValue = defaultValue;
        currentValue = defaultValue;
        channel = MultiplayerPragmaticRuntime.RegisterChannel(
            "val." + id,
            ownerModGuid,
            w => write(w, currentValue),
            r =>
            {
                var next = read(r);
                SetFromNetwork(next);
            },
            minIntervalSeconds,
            registerJoinSync: false);
    }

    /// <summary>同步值稳定 ID。Stable synced value ID.</summary>
    public string Id { get; }

    /// <summary>默认值。Default value.</summary>
    public T DefaultValue { get; }

    /// <summary>
    /// 当前值；主机端修改时自动标脏并节流广播，客户端赋值仅修改本地缓存且不反向覆盖主机。
    /// Gets or sets the current value; host mutations mark dirty for throttled broadcast.
    /// </summary>
    public T Value
    {
        get => currentValue;
        set
        {
            if (EqualityComparer<T>.Default.Equals(currentValue, value))
            {
                return;
            }

            currentValue = value;
            RaiseChanged(value);
            if (Multiplayer.IsHost)
            {
                channel.MarkDirty();
            }
        }
    }

    /// <summary>
    /// 当值在本地变更或收到主机同步更新时触发。
    /// Raised when the value changes locally or from a host sync update.
    /// </summary>
    public event Action<T>? Changed;

    /// <summary>
    /// 主机端立即同步当前值到所有客户端。
    /// Immediately flushes the current value from host to all clients.
    /// </summary>
    public void FlushNow() => channel.FlushNow();

    /// <summary>
    /// 重置为默认值（主机端同步给客户端）。
    /// Resets to the default value and syncs to clients when called on host.
    /// </summary>
    public void Reset() => Value = DefaultValue;

    /// <summary>隐式读取当前值。Implicitly reads the current value.</summary>
    public static implicit operator T(SyncedValue<T> synced) => synced == null ? default! : synced.currentValue;

    private void SetFromNetwork(T next)
    {
        if (EqualityComparer<T>.Default.Equals(currentValue, next))
        {
            return;
        }

        currentValue = next;
        RaiseChanged(next);
    }

    private void RaiseChanged(T value)
    {
        try
        {
            Changed?.Invoke(value);
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException("DSPCore.Multiplayer.SyncValue", ex, new ErrorDiagnosticContext(Note: $"SyncedValue {Id} handler failed"));
        }
    }
}

/// <summary>
/// 无参数主机权威操作命令：单机或主机直接执行，客户端调用时自动发给主机执行并可选触发指定 AutoSyncChannel 标脏同步。
/// Parameterless host-authoritative command: runs locally in single-player/host, relays from client to host, and optionally marks an AutoSyncChannel dirty.
/// </summary>
public sealed class HostCommand
{
    private readonly string packetId;
    private readonly Action<ushort> executeOnHost;
    private readonly AutoSyncChannel? dirtyChannel;

    internal HostCommand(string id, string ownerModGuid, Action<ushort> executeOnHost, AutoSyncChannel? dirtyChannel)
    {
        Id = id;
        packetId = $"dspcore.hostcmd.{ownerModGuid}.{id}";
        this.executeOnHost = executeOnHost;
        this.dirtyChannel = dirtyChannel;

        Multiplayer.RegisterHostRelay(packetId, ownerModGuid, (_, context) =>
        {
            if (!Multiplayer.IsHost || context.IsLocalEcho || context.SenderIsHost || context.SenderPlayerId == 0 ||
                context.SenderPlayerId == Multiplayer.LocalPlayerId) return;
            ushort actor = context.SenderPlayerId;
            executeOnHost(actor);
            dirtyChannel?.MarkDirty();
        });
    }

    /// <summary>命令稳定 ID。Stable command ID.</summary>
    public string Id { get; }

    /// <summary>
    /// 触发命令：单机/主机直接执行，客户端自动转发至主机执行。
    /// Invokes the command locally on host/single-player or relays it from client to host.
    /// </summary>
    public bool Invoke()
    {
        if (!Multiplayer.IsMultiplayerActive || Multiplayer.IsHost)
        {
            executeOnHost(Multiplayer.Session.LocalPlayerId);
            dirtyChannel?.MarkDirty();
            return true;
        }

        return Multiplayer.SendHostRelay(packetId, Array.Empty<byte>());
    }
}

/// <summary>
/// 带参数主机权威操作命令：单机或主机直接执行，客户端自动序列化发给主机执行并可选标脏同步。
/// Typed host-authoritative command: runs locally in single-player/host, relays serialized arguments from client to host, and optionally marks an AutoSyncChannel dirty.
/// </summary>
/// <typeparam name="TArg">参数类型。Argument type.</typeparam>
public sealed class HostCommand<TArg>
{
    private readonly string packetId;
    private readonly Action<BinaryWriter, TArg> write;
    private readonly Action<TArg, ushort> executeOnHost;
    private readonly AutoSyncChannel? dirtyChannel;

    internal HostCommand(
        string id,
        string ownerModGuid,
        Action<BinaryWriter, TArg> write,
        Func<BinaryReader, TArg> read,
        Action<TArg, ushort> executeOnHost,
        AutoSyncChannel? dirtyChannel)
    {
        Id = id;
        packetId = $"dspcore.hostcmd.{ownerModGuid}.{id}";
        this.write = write;
        this.executeOnHost = executeOnHost;
        this.dirtyChannel = dirtyChannel;

        Multiplayer.RegisterHostRelay(packetId, ownerModGuid, (payload, context) =>
        {
            if (!Multiplayer.IsHost || context.IsLocalEcho || context.SenderIsHost || context.SenderPlayerId == 0 ||
                context.SenderPlayerId == Multiplayer.LocalPlayerId) return;
            TArg arg = default!;
            Multiplayer.Read(payload, r => arg = read(r));
            ushort actor = context.SenderPlayerId;
            executeOnHost(arg, actor);
            dirtyChannel?.MarkDirty();
        });
    }

    /// <summary>命令稳定 ID。Stable command ID.</summary>
    public string Id { get; }

    /// <summary>
    /// 带参数触发命令：单机/主机直接执行，客户端自动转发至主机执行。
    /// Invokes the command with arguments locally on host/single-player or relays it from client to host.
    /// </summary>
    public bool Invoke(TArg arg)
    {
        if (!Multiplayer.IsMultiplayerActive || Multiplayer.IsHost)
        {
            executeOnHost(arg, Multiplayer.Session.LocalPlayerId);
            dirtyChannel?.MarkDirty();
            return true;
        }

        byte[] payload = Multiplayer.Write(w => write(w, arg));
        return Multiplayer.SendHostRelay(packetId, payload);
    }
}

internal static class MultiplayerPragmaticRuntime
{
    private static readonly object Sync = new();
    private static readonly List<AutoSyncChannel> Channels = new();
    private static volatile AutoSyncChannel[] snapshot = Array.Empty<AutoSyncChannel>();
    private static volatile bool hasDirtyChannels;
    private static bool initialized;

    internal static void Initialize()
    {
        if (initialized) return;
        initialized = true;
        Multiplayer.OnPlayerJoined(OnPlayerJoined);
        Multiplayer.OnSessionChanged(state =>
        {
            if (state.IsActive && state.IsHost) return;
            hasDirtyChannels = false;
            foreach (var channel in snapshot) channel.ResetPending();
        });
    }

    internal static AutoSyncChannel RegisterChannel(
        string id,
        string ownerModGuid,
        Action<BinaryWriter> writeSnapshot,
        Action<BinaryReader> readSnapshot,
        float minIntervalSeconds,
        bool registerJoinSync)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Channel id cannot be empty.", nameof(id));
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException("Owner mod GUID cannot be empty.", nameof(ownerModGuid));
        if (writeSnapshot == null) throw new ArgumentNullException(nameof(writeSnapshot));
        if (readSnapshot == null) throw new ArgumentNullException(nameof(readSnapshot));

        var channel = new AutoSyncChannel(id.Trim(), ownerModGuid.Trim(), writeSnapshot, readSnapshot, minIntervalSeconds)
        {
            UsesJoinState = registerJoinSync
        };
        channel.RegisterPackets();

        lock (Sync)
        {
            int previous = Channels.FindIndex(c => string.Equals(c.PacketId, channel.PacketId, StringComparison.Ordinal));
            if (previous >= 0)
            {
                Channels[previous].Retire();
                Channels.RemoveAt(previous);
            }
            Channels.Add(channel);
            snapshot = Channels.ToArray();
        }

        if (registerJoinSync)
        {
            Multiplayer.RegisterModSyncWhenWorldReady(channel.PacketId, "autosync-1", writeSnapshot, readSnapshot);
        }
        else
        {
            DspCore.Multiplayer.RemoveAutoSync(channel.PacketId);
        }

        return channel;
    }

    internal static void NotifyDirty() => hasDirtyChannels = true;

    internal static void Update()
    {
        if (!hasDirtyChannels) return;
        if (!Multiplayer.IsHost)
        {
            hasDirtyChannels = false;
            return;
        }

        long now = Stopwatch.GetTimestamp();
        hasDirtyChannels = false;
        foreach (var channel in snapshot)
            if (channel.TryFlushIfDue(now)) hasDirtyChannels = true;
    }

    private static void OnPlayerJoined(ushort playerId)
    {
        if (!Multiplayer.IsHost || playerId == 0 || playerId == Multiplayer.Session.LocalPlayerId) return;
        foreach (var channel in snapshot)
        {
            if (channel.UsesJoinState) continue;
            try { channel.SyncToPlayer(playerId); }
            catch (Exception ex) { DspCore.Errors.ReportException(channel.PacketId, ex); }
        }
    }

    internal static (Action<BinaryWriter, T> Write, Func<BinaryReader, T> Read) ResolveCodec<T>()
    {
        var t = typeof(T);
        if (t == typeof(bool))
            return ((w, v) => w.Write((bool)(object)v!), r => (T)(object)r.ReadBoolean());
        if (t == typeof(int))
            return ((w, v) => w.Write((int)(object)v!), r => (T)(object)r.ReadInt32());
        if (t == typeof(long))
            return ((w, v) => w.Write((long)(object)v!), r => (T)(object)r.ReadInt64());
        if (t == typeof(float))
            return ((w, v) => w.Write((float)(object)v!), r => (T)(object)r.ReadSingle());
        if (t == typeof(double))
            return ((w, v) => w.Write((double)(object)v!), r => (T)(object)r.ReadDouble());
        if (t == typeof(string))
            return ((w, v) => w.Write((string?)(object?)v ?? string.Empty), r => (T)(object)r.ReadString());
        if (t == typeof(byte))
            return ((w, v) => w.Write((byte)(object)v!), r => (T)(object)r.ReadByte());
        if (t == typeof(ushort))
            return ((w, v) => w.Write((ushort)(object)v!), r => (T)(object)r.ReadUInt16());
        if (t.IsEnum)
        {
            if (Enum.GetUnderlyingType(t) == typeof(ulong))
                return ((w, v) => w.Write(Convert.ToUInt64(v)), r => (T)Enum.ToObject(t, r.ReadUInt64()));
            return (
                (w, v) => w.Write(Convert.ToInt64(v)),
                r => (T)Enum.ToObject(t, r.ReadInt64()));
        }

        throw new NotSupportedException($"Type {t.FullName} requires an explicit BinaryWriter/BinaryReader codec overload.");
    }

    internal static void ResetForTests()
    {
        lock (Sync)
        {
            Channels.Clear();
            snapshot = Array.Empty<AutoSyncChannel>();
            hasDirtyChannels = false;
        }
    }
}
