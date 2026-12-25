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
    private bool sending;
    private byte[]? deferredHostPayload;
    private IMultiplayerTransport? deferredHostTransport;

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
        if (float.IsNaN(minIntervalSeconds) || float.IsInfinity(minIntervalSeconds))
            throw new ArgumentOutOfRangeException(nameof(minIntervalSeconds));
        double ticks = Math.Max(0.05d, minIntervalSeconds) * Stopwatch.Frequency;
        if (double.IsNaN(ticks) || double.IsInfinity(ticks) || ticks >= long.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(minIntervalSeconds));
        minIntervalTicks = (long)ticks;
    }

    /// <summary>通道稳定 ID。Stable channel ID.</summary>
    public string Id { get; }

    /// <summary>当前是否有待推送的脏状态。Whether a dirty snapshot is pending broadcast.</summary>
    public bool IsDirty => dirty;

    internal string PacketId => packetId;
    internal string Owner => ownerModGuid;
    internal bool IsSyncedValue { get; init; }
    internal bool UsesJoinState { get; init; }

    internal void RegisterPackets()
    {
        Multiplayer.RegisterPacket(new MultiplayerPacketDescriptor(packetId, ownerModGuid,
            bytes => ReceiveHostSnapshot(bytes, MultiplayerPacketContext.Local), ReceiveHostSnapshot) { IsSnapshot = true });
    }

    private void ReceiveHostSnapshot(byte[] payload, MultiplayerPacketContext context)
    {
        if (retired || context == null || context.IsLocalEcho || !context.SenderIsHost) return;
        if (Multiplayer.IsClient)
        {
            ClearDeferredHostSnapshot();
            ApplyHostSnapshot(payload);
            return;
        }

        // 适配器已确认主机来源，握手期间只保留最新快照。
        if (Multiplayer.IsMultiplayerActive) return;
        deferredHostPayload = payload ?? Array.Empty<byte>();
        deferredHostTransport = MultiplayerRuntime.Transport;
    }

    private void ApplyHostSnapshot(byte[]? payload)
    {
        if (retired) return;
        try
        {
            Multiplayer.Read(payload ?? Array.Empty<byte>(), readSnapshot);
            if (UsesJoinState) MultiplayerRuntime.MarkJoinStateSuperseded(packetId);
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(ownerModGuid, ex, new ErrorDiagnosticContext(Note: $"AutoSync {Id} import failed"));
        }
    }

    internal void ClearDeferredHostSnapshot()
    {
        deferredHostPayload = null;
        deferredHostTransport = null;
    }

    internal void FlushDeferredHostSnapshot()
    {
        var payload = deferredHostPayload;
        if (payload == null) return;
        var transport = deferredHostTransport;
        ClearDeferredHostSnapshot();
        if (retired || !Multiplayer.IsClient) return;
        var currentTransport = MultiplayerRuntime.Transport;
        if (transport != null && !ReferenceEquals(transport, currentTransport)) return;
        ApplyHostSnapshot(payload);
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
    public bool FlushNow() => SendSnapshot(Stopwatch.GetTimestamp());

    internal void Retire()
    {
        retired = true;
        ClearDeferredHostSnapshot();
        ResetPending();
    }

    internal void ResetPending()
    {
        dirty = false;
        lastSentTicks = 0;
    }

    private bool SendSnapshot(long nowTicks, ushort? playerId = null)
    {
        if (sending || retired || !Multiplayer.IsHost) return false;
        var transport = MultiplayerRuntime.Transport;
        int generation = MultiplayerPragmaticRuntime.HostGeneration;
        int visit = playerId.HasValue ? MultiplayerSessionRegistry.PlayerVisit(playerId.Value) : 0;
        sending = true;
        if (!playerId.HasValue)
        {
            // Consume only this broadcast. A callback can schedule another one during export or send.
            dirty = false;
            lastSentTicks = nowTicks;
        }
        try
        {
            var payload = Multiplayer.Write(writeSnapshot);
            if (retired || generation != MultiplayerPragmaticRuntime.HostGeneration || !Multiplayer.IsHost ||
                !ReferenceEquals(transport, MultiplayerRuntime.Transport)) return false;
            if (playerId.HasValue) return visit == MultiplayerSessionRegistry.PlayerVisit(playerId.Value) &&
                Multiplayer.SendPacketToPlayer(playerId.Value, packetId, payload);
            if (Multiplayer.SendPacket(packetId, payload)) return true;
            if (generation == MultiplayerPragmaticRuntime.HostGeneration) MarkDirty();
            return false;
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(ownerModGuid, ex, new ErrorDiagnosticContext(Note: $"AutoSync {Id} export or send failed"));
            return false;
        }
        finally { sending = false; }
    }

    /// <summary>
    /// 主机端向指定玩家定向发送一次当前快照（常用于新玩家入房补全）。
    /// Sends the current snapshot from host to a single target player.
    /// </summary>
    public bool SyncToPlayer(ushort playerId)
    {
        if (playerId == 0 || playerId == Multiplayer.Session.LocalPlayerId) return false;
        return SendSnapshot(0, playerId);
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

        SendSnapshot(nowTicks);
        return dirty;
    }
}

/// <summary>
/// 主机权威托管同步值，主机赋值后节流广播并在客户端触发 OnChanged。
/// Host writes trigger throttled broadcasts and notify client OnChanged subscribers.
/// </summary>
/// <typeparam name="T">同步值类型。Synchronized value type.</typeparam>
public sealed class SyncedValue<T>
{
    private readonly AutoSyncChannel channel;
    private T currentValue;
    private int revision;

    internal SyncedValue(
        string id,
        string ownerModGuid,
        T defaultValue,
        Action<BinaryWriter, T> write,
        Func<BinaryReader, T> read,
        float minIntervalSeconds)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Value id cannot be empty.", nameof(id));
        Id = id.Trim();
        DefaultValue = defaultValue;
        currentValue = defaultValue;
        channel = MultiplayerPragmaticRuntime.RegisterChannel(
            "val." + Id,
            ownerModGuid,
            w => write(w, currentValue),
            r =>
            {
                var next = read(r);
                SetFromNetwork(next);
            },
            minIntervalSeconds,
            registerJoinSync: false, isSyncedValue: true);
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
            channel.MarkDirty();
            RaiseChanged(value);
        }
    }

    private readonly MultiplayerEventHandlers<T> changed = new(splitMulticast: true);

    /// <summary>订阅本地或主机更新，释放句柄可退订。Subscribes to local or host updates until the returned handle is disposed.</summary>
    public IDisposable OnChanged(Action<T> handler) => changed.Add(handler);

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
        int currentRevision = ++revision;
        foreach (var handler in changed.Snapshot)
        {
            if (currentRevision != revision) break;
            try { handler(value); }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException("DSPCore.Multiplayer.SyncValue", ex, new ErrorDiagnosticContext(Note: $"SyncedValue {Id} handler failed"));
            }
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
            if (!Multiplayer.IsConnectedRemoteClient(context)) return;
            InvokeOnHost(context.SenderPlayerId);
        });
    }

    private void InvokeOnHost(ushort actor)
    {
        int generation = MultiplayerPragmaticRuntime.HostGeneration;
        executeOnHost(actor);
        if (generation == MultiplayerPragmaticRuntime.HostGeneration) dirtyChannel?.MarkDirty();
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
            InvokeOnHost(Multiplayer.LocalPlayerId);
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
            if (!Multiplayer.IsConnectedRemoteClient(context)) return;
            int generation = MultiplayerPragmaticRuntime.HostGeneration;
            TArg arg = default!;
            Multiplayer.Read(payload, r => arg = read(r));
            if (generation == MultiplayerPragmaticRuntime.HostGeneration && Multiplayer.IsConnectedRemoteClient(context))
                InvokeOnHost(arg, context.SenderPlayerId);
        });
    }

    private void InvokeOnHost(TArg arg, ushort actor)
    {
        int generation = MultiplayerPragmaticRuntime.HostGeneration;
        executeOnHost(arg, actor);
        if (generation == MultiplayerPragmaticRuntime.HostGeneration) dirtyChannel?.MarkDirty();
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
            InvokeOnHost(arg, Multiplayer.LocalPlayerId);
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

    // Session snapshots also change when the roster refreshes or the initial player ID arrives.
    private static IMultiplayerTransport? hostTransport;
    private static ushort hostPlayerId;
    internal static int HostGeneration { get; private set; }

    internal static void Initialize()
    {
        if (initialized) return;
        initialized = true;
        Multiplayer.OnPlayerJoined(OnPlayerJoined);
        Multiplayer.OnSessionChanged(OnSessionChanged);
        OnSessionChanged(Multiplayer.Session);
    }

    private static void OnSessionChanged(MultiplayerSessionState state)
    {
        if (!ReferenceEquals(state, Multiplayer.Session)) return;
        var channels = snapshot;
        if (state.IsActive && state.IsHost)
        {
            foreach (var channel in channels) channel.ClearDeferredHostSnapshot();
            var transport = MultiplayerRuntime.Transport;
            bool replaced = !ReferenceEquals(hostTransport, transport);
            bool changedPlayer = hostPlayerId != 0 && hostPlayerId != state.LocalPlayerId;
            hostTransport = transport;
            hostPlayerId = state.LocalPlayerId;
            if (!replaced && !changedPlayer) return;
        }
        else
        {
            hostTransport = null;
            hostPlayerId = 0;
        }

        HostGeneration++;
        hasDirtyChannels = false;
        foreach (var channel in channels) channel.ResetPending();

        if (state.IsActive && state.IsClient)
        {
            foreach (var channel in channels) channel.FlushDeferredHostSnapshot();
        }
        else
        {
            foreach (var channel in channels) channel.ClearDeferredHostSnapshot();
        }
    }

    internal static AutoSyncChannel RegisterChannel(
        string id,
        string ownerModGuid,
        Action<BinaryWriter> writeSnapshot,
        Action<BinaryReader> readSnapshot,
        float minIntervalSeconds,
        bool registerJoinSync, bool isSyncedValue = false)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Channel id cannot be empty.", nameof(id));
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException("Owner mod GUID cannot be empty.", nameof(ownerModGuid));
        if (writeSnapshot == null) throw new ArgumentNullException(nameof(writeSnapshot));
        if (readSnapshot == null) throw new ArgumentNullException(nameof(readSnapshot));

        var channel = new AutoSyncChannel(id.Trim(), ownerModGuid.Trim(), writeSnapshot, readSnapshot, minIntervalSeconds)
        {
            IsSyncedValue = isSyncedValue,
            UsesJoinState = registerJoinSync
        };
        Initialize();

        lock (Sync)
        {
            int previous = Channels.FindIndex(c => string.Equals(c.PacketId, channel.PacketId, StringComparison.Ordinal));
            if (previous >= 0 && (Channels[previous].Owner != channel.Owner || Channels[previous].IsSyncedValue != isSyncedValue))
                throw new InvalidOperationException($"Sync packet ID is already in use: {channel.PacketId}.");
            channel.RegisterPackets();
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
        if (hasDirtyChannels) FlushDue(Stopwatch.GetTimestamp());
    }

    internal static void FlushDue(long now)
    {
        if (!hasDirtyChannels) return;
        if (!Multiplayer.IsHost)
        {
            hasDirtyChannels = false;
            return;
        }

        hasDirtyChannels = false;
        foreach (var channel in snapshot)
            if (channel.TryFlushIfDue(now)) hasDirtyChannels = true;
    }

    private static void OnPlayerJoined(ushort playerId)
    {
        if (!Multiplayer.IsHost || playerId == 0 || playerId == Multiplayer.Session.LocalPlayerId) return;
        int generation = HostGeneration;
        int visit = MultiplayerSessionRegistry.PlayerVisit(playerId);
        bool needsSnapshot = MultiplayerRuntime.Transport is MultiplayerRuntime.IJoinTransport { SupportsJoinSync: false };
        foreach (var channel in snapshot)
        {
            if (generation != HostGeneration || visit != MultiplayerSessionRegistry.PlayerVisit(playerId)) return;
            if (!channel.UsesJoinState || needsSnapshot) channel.SyncToPlayer(playerId);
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
            return ((w, v) =>
            {
                // Redundant zero length preserves alignment for readers that treat null as empty.
                if (v == null) w.Write((ushort)0x0080);
                else w.Write((string)(object)v);
            }, r =>
            {
                long start = r.BaseStream.Position;
                string value = r.ReadString();
                return value.Length == 0 && r.BaseStream.Position - start == 2 ? default! : (T)(object)value;
            });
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
            foreach (var channel in Channels) channel.ClearDeferredHostSnapshot();
            Channels.Clear();
            snapshot = Array.Empty<AutoSyncChannel>();
            hasDirtyChannels = false;
        }
    }
}
