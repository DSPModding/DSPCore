using System;
using System.Collections.Generic;
using System.IO;

namespace DSPCore;

/// <summary>描述模组加入房间时的版本检查与设置交换。Describes version checks and settings exchanged when joining a game.</summary>
public sealed record ModSyncDescriptor(string ModGuid, string Version, Action<BinaryWriter>? ExportJoinState = null,
    Action<BinaryReader>? ImportJoinState = null, Func<string, string, bool>? CheckVersion = null)
{
    /// <summary>
    /// 可选的延迟入房状态导入回调；设置后会在客户端星系就绪且完成旧状态清理后再执行，避免在握手阶段提前反序列化或手写 Update 轮询。
    /// Optional deferred join-state import callback invoked after the client galaxy is ready and stale state has been reset, avoiding early handshake deserialization or Update polling.
    /// </summary>
    public Action<BinaryReader>? ImportWhenWorldReady { get; init; }

    /// <summary>
    /// 使用立即导入（ImportJoinState）时，是否在客户端随后的新游戏初始化阶段自动跳过一次 IntoOtherSave，防止清空刚导入的联机状态；默认为 true。
    /// When using immediate ImportJoinState, skips the subsequent client IntoOtherSave once so freshly imported join state is not wiped; defaults to true.
    /// </summary>
    public bool SkipIntoOtherSaveOnClient { get; init; } = true;
}

public static partial class Multiplayer
{
    /// <summary>登记加入设置，版本检查依次接收主机和本机版本。Registers join settings with a host-version, local-version check.</summary>
    public static void RegisterModSync(string modGuid, string version, Action<BinaryWriter>? exportJoinState = null,
        Action<BinaryReader>? importJoinState = null, Func<string, string, bool>? checkVersion = null) =>
        RegisterModSync(new ModSyncDescriptor(modGuid, version, exportJoinState, importJoinState, checkVersion));

    /// <summary>
    /// 登记加入设置，并将客户端状态导入延迟到星系创建就绪后执行，避免在握手阶段过早读取星系或手写 Update 轮询。
    /// Registers join settings whose client import is deferred until the galaxy is ready, avoiding early handshake reads or manual Update polling.
    /// </summary>
    public static void RegisterModSyncWhenWorldReady(
        string modGuid,
        string version,
        Action<BinaryWriter>? exportJoinState = null,
        Action<BinaryReader>? importWhenWorldReady = null,
        Func<string, string, bool>? checkVersion = null) =>
        RegisterModSync(new ModSyncDescriptor(modGuid, version, exportJoinState, null, checkVersion)
        {
            ImportWhenWorldReady = importWhenWorldReady
        });

    /// <summary>按 GUID 登记或替换联机声明。Registers or replaces a sync declaration by GUID.</summary>
    public static void RegisterModSync(ModSyncDescriptor descriptor) => DspCore.Multiplayer.RegisterModSync(descriptor);

    /// <summary>
    /// 注册双向状态变更同步：客户端只接收主机广播，主机验证远端客户端请求并通过后自动转发给其他客户端。
    /// Registers bidirectional state-change sync: clients apply host broadcasts, while the host validates remote client requests and automatically relays accepted changes to other clients.
    /// </summary>
    /// <param name="packetId">状态变更 packet 稳定 ID。Stable state-change packet ID.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="apply">应用变更的回调；在主机端返回 true 时自动转发给其余客户端。Callback that applies the change; returning true on the host relays it to other clients.</param>
    public static void RegisterStateChange(string packetId, string ownerModGuid, Func<BinaryReader, bool> apply)
    {
        if (apply == null) throw new ArgumentNullException(nameof(apply));
        RegisterPacket(packetId, ownerModGuid, (payload, context) =>
        {
            if (context == null || context.IsLocalEcho || !context.SenderIsHost) return;
            if (IsClient)
            {
                ApplyRemoteChange(payload, apply);
                return;
            }

            if (IsMultiplayerActive) return;
            BufferHostStateChange(ownerModGuid, payload, apply);
        });
        RegisterHostRelay(packetId, ownerModGuid, (payload, context) =>
        {
            if (!IsConnectedRemoteClient(context))
            {
                return;
            }

            var session = Session;
            if (ApplyRemoteChange(payload, apply) && ReferenceEquals(session, Session))
            {
                SendPacketToOthers(context.SenderPlayerId, packetId, payload);
            }
        });
    }

    internal const int MaxPendingStateChanges = 1024;
    internal const int MaxPendingStateChangeBytes = 4 * 1024 * 1024;
    private static readonly object PendingStateChangesLock = new();
    private static readonly List<(byte[] Payload, Func<BinaryReader, bool> Apply, string OwnerModGuid, IMultiplayerTransport? Transport)> PendingStateChanges = new();
    private static bool stateChangeSessionHookInstalled;
    private static int pendingStateChangeBytes;
    private static bool pendingStateChangeOverflowLogged;

    [ThreadStatic] private static int applyingRemoteChange;

    private static void BufferHostStateChange(string ownerModGuid, byte[] payload, Func<BinaryReader, bool> apply)
    {
        lock (PendingStateChangesLock)
        {
            if (!stateChangeSessionHookInstalled)
            {
                stateChangeSessionHookInstalled = true;
                OnSessionChanged(OnStateChangeSessionChanged);
            }
            var bytes = payload ?? Array.Empty<byte>();
            if (PendingStateChanges.Count >= MaxPendingStateChanges ||
                bytes.Length > MaxPendingStateChangeBytes - pendingStateChangeBytes)
            {
                if (!pendingStateChangeOverflowLogged)
                {
                    pendingStateChangeOverflowLogged = true;
                    DspCore.Logger?.LogWarning($"DSPCore pending state-change buffer reached its limit ({MaxPendingStateChanges} entries / {MaxPendingStateChangeBytes} bytes); dropping a host state change from {ownerModGuid}.");
                }
                return;
            }
            pendingStateChangeBytes += bytes.Length;
            PendingStateChanges.Add((bytes, apply, ownerModGuid, MultiplayerRuntime.Transport));
        }
    }

    private static void OnStateChangeSessionChanged(MultiplayerSessionState state)
    {
        if (!IsClient)
        {
            lock (PendingStateChangesLock) ClearPendingStateChanges();
            return;
        }

        (byte[] Payload, Func<BinaryReader, bool> Apply, string OwnerModGuid, IMultiplayerTransport? Transport)[] pending;
        var session = Multiplayer.Session;
        lock (PendingStateChangesLock)
        {
            if (PendingStateChanges.Count == 0) return;
            pending = PendingStateChanges.ToArray();
            ClearPendingStateChanges();
        }

        foreach (var change in pending)
        {
            if (!IsClient || !ReferenceEquals(Multiplayer.Session, session) ||
                !ReferenceEquals(change.Transport, MultiplayerRuntime.Transport))
            {
                break;
            }
            try { ApplyRemoteChange(change.Payload, change.Apply); }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(change.OwnerModGuid, ex);
                DspCore.Logger?.LogError($"{change.OwnerModGuid} multiplayer buffered state change handler failed: {ex}");
            }
        }
    }

    private static void ClearPendingStateChanges()
    {
        PendingStateChanges.Clear();
        pendingStateChangeBytes = 0;
        pendingStateChangeOverflowLogged = false;
    }

    private static bool ApplyRemoteChange(byte[] payload, Func<BinaryReader, bool> apply)
    {
        using var reader = new BinaryReader(new MemoryStream(payload, false));
        applyingRemoteChange++;
        try { return apply(reader); }
        finally { applyingRemoteChange--; }
    }

    /// <summary>
    /// 注册无条件转发的双向状态变更同步：客户端接收主机广播，主机应用远端客户端变更后自动转发给其他客户端。
    /// Registers bidirectional state-change sync that always relays host-applied remote client changes to other clients.
    /// </summary>
    public static void RegisterStateChange(string packetId, string ownerModGuid, Action<BinaryReader> apply)
    {
        if (apply == null) throw new ArgumentNullException(nameof(apply));
        RegisterStateChange(packetId, ownerModGuid, reader =>
        {
            apply(reader);
            return true;
        });
    }

    /// <summary>
    /// 发送一条状态变更：自动防远端回环，客户端发往主机中继，主机直接广播给客户端。
    /// Sends a state change with automatic remote-request loop protection: clients send via host relay while the host broadcasts directly.
    /// </summary>
    public static bool SendStateChange(string packetId, Action<BinaryWriter> write)
    {
        if (applyingRemoteChange != 0 || !IsMultiplayerActive || IsHandlingRemoteRequest)
        {
            return false;
        }

        return SendStateChange(packetId, Write(write));
    }

    /// <summary>
    /// 发送一条已编码的状态变更字节负载：自动防远端回环，客户端发往主机中继，主机直接广播给客户端。
    /// Sends an encoded state-change payload with automatic loop protection: clients send via host relay while the host broadcasts directly.
    /// </summary>
    public static bool SendStateChange(string packetId, byte[] payload)
    {
        if (applyingRemoteChange != 0 || !IsMultiplayerActive || IsHandlingRemoteRequest)
        {
            return false;
        }

        if (IsClient)
        {
            return SendHostRelay(packetId, payload);
        }

        return IsHost && SendPacket(packetId, payload);
    }

    /// <summary>
    /// 尝试查询指定联机玩家的只读位置与身份状态（需底层联机适配器实现 IMultiplayerPlayerStateProvider）。
    /// Tries to query a multiplayer player's read-only location and identity state when supported by the active transport.
    /// </summary>
    public static bool TryGetPlayerState(ushort playerId, out MultiplayerPlayerState state)
    {
        if (playerId != 0 && MultiplayerRuntime.Transport is IMultiplayerPlayerStateProvider provider)
        {
            return provider.TryGetPlayerState(playerId, out state);
        }

        state = default;
        return false;
    }

    /// <summary>
    /// 尝试查询指定联机玩家当前所在星球 ID 与宇宙坐标。
    /// Tries to query a multiplayer player's current planet ID and universe position.
    /// </summary>
    public static bool TryGetPlayerLocation(ushort playerId, out int planetId, out VectorLF3 uPosition)
    {
        if (TryGetPlayerState(playerId, out var state))
        {
            planetId = state.PlanetId;
            uPosition = new VectorLF3(state.UPositionX, state.UPositionY, state.UPositionZ);
            return true;
        }

        planetId = 0;
        uPosition = default;
        return false;
    }

    internal static bool IsConnectedRemoteClient(MultiplayerPacketContext context)
    {
        var session = Session;
        if (!session.IsActive || !session.IsHost || context == null || context.IsLocalEcho || context.SenderIsHost ||
            context.SenderPlayerId == 0 || context.SenderPlayerId == session.LocalPlayerId)
        {
            return false;
        }

        var players = session.Players;
        if (players == null) return false;
        if (players.Count == 0) return true;

        for (var i = 0; i < players.Count; i++)
        {
            if (players[i] == context.SenderPlayerId)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>将回调写入的二进制数据打包。Packs the bytes written by the callback.</summary>
    public static byte[] Write(Action<BinaryWriter> write)
    {
        if (write == null) throw new ArgumentNullException(nameof(write));
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream)) write(writer);
        return stream.ToArray();
    }

    /// <summary>在独立的只读流中解析负载。Reads a payload from an isolated read-only stream.</summary>
    public static void Read(byte[] payload, Action<BinaryReader> read)
    {
        if (read == null) throw new ArgumentNullException(nameof(read));
        using var reader = new BinaryReader(new MemoryStream(payload, false));
        read(reader);
    }

    /// <summary>注册能读取发送方信息的主机处理器。Registers a sender-aware host relay handler.</summary>
    public static void RegisterHostRelay(string packetId, string ownerModGuid, Action<byte[], MultiplayerPacketContext> handleOnHost)
    {
        if (handleOnHost == null) throw new ArgumentNullException(nameof(handleOnHost));
        RegisterHostRelay(new MultiplayerRelayDescriptor(packetId, ownerModGuid,
            data => handleOnHost(data, MultiplayerPacketContext.Local), handleOnHost));
    }

    /// <summary>写入并发送普通数据包。Writes and sends a packet.</summary>
    public static bool SendPacket(string packetId, Action<BinaryWriter> write, MultiplayerSendTarget target = MultiplayerSendTarget.All,
        int targetId = 0) => SendPacket(packetId, Write(write), target, targetId);

    /// <summary>写入并向主机发送请求。Writes and sends a host request.</summary>
    public static bool SendHostRelay(string packetId, Action<BinaryWriter> write) => SendHostRelay(packetId, Write(write));

    /// <summary>写入并向指定玩家发送数据。Writes and sends to a specific player.</summary>
    public static bool SendPacketToPlayer(ushort playerId, string packetId, Action<BinaryWriter> write) =>
        SendPacketToPlayer(playerId, packetId, Write(write));

    /// <summary>写入并向除指定玩家外的玩家广播。Writes and broadcasts to everyone except one player.</summary>
    public static bool SendPacketToOthers(ushort excludedPlayerId, string packetId, Action<BinaryWriter> write) =>
        SendPacketToOthers(excludedPlayerId, packetId, Write(write));

    /// <summary>登记星球数据，可在客户端加载星球时自动请求。Registers planet data with optional automatic requests on client load.</summary>
    public static void RegisterPlanetData(string requestId, string ownerModGuid, Func<int, byte[]> exportPlanetData,
        Action<int, byte[]> importPlanetData, bool autoSyncOnPlanetLoad = false) =>
        RegisterPlanetData(new MultiplayerPlanetDataDescriptor(requestId, ownerModGuid, exportPlanetData, importPlanetData)
            { AutoSyncOnPlanetLoad = autoSyncOnPlanetLoad });

    /// <summary>订阅星球加载请求。Subscribes to planet load requests.</summary>
    public static void OnPlanetLoadRequest(Action<int> handler)
    {
        var list = MultiplayerSessionRegistry.PlanetRequested;
        lock (list) list.Add(handler ?? throw new ArgumentNullException(nameof(handler)));
    }

    /// <summary>移除一次请求订阅。Removes one load request subscription.</summary>
    public static bool OffPlanetLoadRequest(Action<int> handler)
    {
        var list = MultiplayerSessionRegistry.PlanetRequested;
        lock (list) return list.Remove(handler);
    }

    /// <summary>订阅星球数据就绪事件。Subscribes to planet load completion.</summary>
    public static void OnPlanetLoadFinished(Action<int> handler)
    {
        var list = MultiplayerSessionRegistry.PlanetFinished;
        lock (list) list.Add(handler ?? throw new ArgumentNullException(nameof(handler)));
    }

    /// <summary>移除一次完成订阅。Removes one load completion subscription.</summary>
    public static bool OffPlanetLoadFinished(Action<int> handler)
    {
        var list = MultiplayerSessionRegistry.PlanetFinished;
        lock (list) return list.Remove(handler);
    }

    /// <summary>由适配器报告星球开始加载。Reports a planet load request from an adapter.</summary>
    public static void NotifyPlanetLoadRequest(int planetId)
    {
        MultiplayerRuntime.BeginPlanetLoad(planetId);
        MultiplayerSessionRegistry.Invoke(MultiplayerSessionRegistry.PlanetRequested, planetId, "planet load request");
    }

    /// <summary>由适配器报告星球加载完成，先应用暂存数据。Applies buffered data before reporting load completion.</summary>
    public static void NotifyPlanetLoadFinished(int planetId)
    {
        MultiplayerRuntime.FinishPlanetLoad(planetId);
        MultiplayerSessionRegistry.Invoke(MultiplayerSessionRegistry.PlanetFinished, planetId, "planet load finished");
    }
}
