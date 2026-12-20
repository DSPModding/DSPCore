using System;
using System.IO;

namespace DSPCore;

/// <summary>
/// 可选联机桥能力的短入口。
/// Short entry point for optional multiplayer bridge capabilities.
/// </summary>
public static partial class Multiplayer
{
    /// <summary>
    /// 当前运行环境是否检测到 Nebula。
    /// Indicates whether Nebula is detected in the current runtime.
    /// </summary>
    public static bool IsNebulaAvailable => MultiplayerRuntime.IsNebulaAvailable;

    /// <summary>
    /// 当前是否已有联机 transport 适配器接入。
    /// Indicates whether a multiplayer transport adapter is currently attached.
    /// </summary>
    public static bool HasTransport => MultiplayerRuntime.HasTransport;

    /// <summary>
    /// 注册一个软 packet 处理器。
    /// Registers a soft packet handler.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="handler">处理回调。Handler callback.</param>
    public static void RegisterPacket(string packetId, string ownerModGuid, Action<byte[]> handler)
    {
        RegisterPacket(new MultiplayerPacketDescriptor(packetId, ownerModGuid, handler));
    }

    /// <summary>登记需要发送方信息的收包回调。Registers a packet callback that receives sender context.</summary>
    public static void RegisterPacket(string packetId, string ownerModGuid, Action<byte[], MultiplayerPacketContext> handler)
    {
        if (handler == null) throw new ArgumentNullException(nameof(handler));
        RegisterPacket(new MultiplayerPacketDescriptor(packetId, ownerModGuid, data => handler(data, MultiplayerPacketContext.Local), handler));
    }

    /// <summary>
    /// 注册一个软 packet 描述。
    /// Registers a soft packet descriptor.
    /// </summary>
    /// <param name="descriptor">packet 描述。Packet descriptor.</param>
    public static void RegisterPacket(MultiplayerPacketDescriptor descriptor)
    {
        DspCore.Multiplayer.RegisterPacket(descriptor);
    }

    /// <summary>
    /// 发送一个普通软 packet。
    /// Sends a regular soft packet.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="payload">packet 负载。Packet payload.</param>
    /// <param name="target">发送目标。Send target.</param>
    /// <param name="targetId">目标 ID。Target id.</param>
    /// <returns>存在适配器且已接收发送请求时返回 true。Returns true when a transport accepted the send request.</returns>
    public static bool SendPacket(
        string packetId,
        byte[] payload,
        MultiplayerSendTarget target = MultiplayerSendTarget.All,
        int targetId = 0)
    {
        return MultiplayerRuntime.SendPacket(packetId, payload, target, targetId);
    }

    /// <summary>
    /// 注册一个主机转发 packet 边界。
    /// Registers a host relay packet boundary.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="handleOnHost">主机处理回调。Host handler callback.</param>
    public static void RegisterHostRelay(string packetId, string ownerModGuid, Action<byte[]> handleOnHost)
    {
        RegisterHostRelay(new MultiplayerRelayDescriptor(packetId, ownerModGuid, handleOnHost));
    }

    /// <summary>
    /// 注册一个主机转发 packet 描述。
    /// Registers a host relay packet descriptor.
    /// </summary>
    /// <param name="descriptor">转发描述。Relay descriptor.</param>
    public static void RegisterHostRelay(MultiplayerRelayDescriptor descriptor)
    {
        DspCore.Multiplayer.RegisterRelay(descriptor);
    }

    /// <summary>
    /// 发送一个需要主机处理的软 packet。
    /// Sends a soft packet that should be handled by the host.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="payload">packet 负载。Packet payload.</param>
    /// <returns>存在适配器且已接收发送请求时返回 true。Returns true when a transport accepted the send request.</returns>
    public static bool SendHostRelay(string packetId, byte[] payload)
    {
        return MultiplayerRuntime.SendHostRelay(packetId, payload);
    }

    /// <summary>
    /// 注册一个星球数据请求边界。
    /// Registers a planet data request boundary.
    /// </summary>
    /// <param name="requestId">请求 ID。Request ID.</param>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="exportPlanetData">主机导出星球数据。Host-side planet data export.</param>
    /// <param name="importPlanetData">客户端导入星球数据。Client-side planet data import.</param>
    public static void RegisterPlanetData(
        string requestId,
        string ownerModGuid,
        Func<int, byte[]> exportPlanetData,
        Action<int, byte[]> importPlanetData)
    {
        RegisterPlanetData(new MultiplayerPlanetDataDescriptor(requestId, ownerModGuid, exportPlanetData, importPlanetData));
    }

    /// <summary>
    /// 注册一个星球数据请求描述。
    /// Registers a planet data request descriptor.
    /// </summary>
    /// <param name="descriptor">星球数据描述。Planet data descriptor.</param>
    public static void RegisterPlanetData(MultiplayerPlanetDataDescriptor descriptor)
    {
        DspCore.Multiplayer.RegisterPlanetData(descriptor);
    }

    /// <summary>
    /// 请求主机导出指定星球的数据。
    /// Requests host-side planet data export.
    /// </summary>
    /// <param name="requestId">请求 ID。Request ID.</param>
    /// <param name="planetId">星球 ID。Planet ID.</param>
    /// <returns>存在适配器且已接收请求时返回 true。Returns true when a transport accepted the request.</returns>
    public static bool RequestPlanetData(string requestId, int planetId)
    {
        return MultiplayerRuntime.RequestPlanetData(requestId, planetId);
    }

    /// <summary>
    /// 注册客户端缺失联机存档数据时的初始化回调。
    /// Registers a client initialization callback used when multiplayer save data is absent.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="intoOtherSave">初始化回调。Initialization callback.</param>
    public static void RegisterClientIntoOtherSave(string ownerModGuid, Action intoOtherSave)
    {
        RegisterClientIntoOtherSave(new MultiplayerClientSaveDescriptor(ownerModGuid, intoOtherSave));
    }

    /// <summary>
    /// 注册客户端缺失联机存档数据时的初始化描述。
    /// Registers a client missing-save initialization descriptor.
    /// </summary>
    /// <param name="descriptor">客户端存档描述。Client save descriptor.</param>
    public static void RegisterClientIntoOtherSave(MultiplayerClientSaveDescriptor descriptor)
    {
        DspCore.Multiplayer.RegisterClientIntoOtherSave(descriptor);
    }

    /// <summary>
    /// 获取可供联机适配器读取的声明快照。
    /// Gets a declaration snapshot for multiplayer adapters.
    /// </summary>
    /// <returns>联机桥快照。Multiplayer bridge snapshot.</returns>
    public static MultiplayerBridgeSnapshot GetAdapterSnapshot()
    {
        return new MultiplayerBridgeSnapshot(
            IsNebulaAvailable,
            DspCore.Multiplayer.GetAll(),
            DspCore.Multiplayer.GetRelays(),
            DspCore.Multiplayer.GetPlanetDataRequests(),
            DspCore.Multiplayer.GetClientSaveInitializers()) { ModSyncs = DspCore.Multiplayer.GetModSyncs() };
    }

    /// <summary>
    /// 当前联机会话状态；无会话时为单机状态。
    /// Current multiplayer session state; single-player state when no session exists.
    /// </summary>
    public static MultiplayerSessionState Session => MultiplayerSessionRegistry.Session;

    /// <summary>
    /// 当前是否处于联机会话中。
    /// Indicates whether a multiplayer session is active.
    /// </summary>
    public static bool IsMultiplayerActive => Session.IsActive;

    /// <summary>
    /// 本端是否为主机。
    /// Indicates whether the local side is the host.
    /// </summary>
    public static bool IsHost => Session is { IsActive: true, IsHost: true };

    /// <summary>
    /// 本端是否为客户端。
    /// Indicates whether the local side is a client.
    /// </summary>
    public static bool IsClient => Session is { IsActive: true, IsClient: true };

    /// <summary>
    /// 本端玩家 ID；单机时为 0。
    /// Local player id; zero in single player.
    /// </summary>
    public static ushort LocalPlayerId => Session.LocalPlayerId;

    /// <summary>
    /// 当前是否正在处理其他玩家发出的请求。
    /// Indicates whether a request issued by another player is currently being handled.
    /// </summary>
    public static bool IsHandlingRemoteRequest => MultiplayerSessionRegistry.IsHandlingRemoteRequest;

    /// <summary>
    /// 正在处理的远端请求作者玩家 ID；没有远端请求时为 0。
    /// Author player id of the remote request being handled; zero when none.
    /// </summary>
    public static ushort RemoteRequestAuthor => MultiplayerSessionRegistry.RemoteRequestAuthor;

    /// <summary>
    /// 发送给指定玩家，Nebula 仅限主机调用。
    /// Sends to a specific player. Only the host can use this with Nebula.
    /// </summary>
    /// <param name="playerId">目标玩家 ID。Target player id.</param>
    /// <param name="packetId">packet 稳定 ID。Stable packet id.</param>
    /// <param name="payload">负载。Payload.</param>
    /// <returns>存在会话 transport 且已发送时返回 true。Returns true when a session transport accepted the send.</returns>
    public static bool SendPacketToPlayer(ushort playerId, string packetId, byte[] payload)
    {
        return MultiplayerSessionRegistry.SessionTransport
            ?.SendPacketToPlayer(packetId, payload ?? System.Array.Empty<byte>(), playerId) == true;
    }

    /// <summary>
    /// 广播给除指定玩家外的所有玩家，Nebula 仅限主机调用。
    /// Broadcasts to all players except the excluded one. Only the host can use this with Nebula.
    /// </summary>
    /// <param name="excludedPlayerId">被排除的玩家 ID。Excluded player id.</param>
    /// <param name="packetId">packet 稳定 ID。Stable packet id.</param>
    /// <param name="payload">负载。Payload.</param>
    /// <returns>存在会话 transport 且已发送时返回 true。Returns true when a session transport accepted the send.</returns>
    public static bool SendPacketToOthers(ushort excludedPlayerId, string packetId, byte[] payload)
    {
        return MultiplayerSessionRegistry.SessionTransport
            ?.SendPacketToOthers(packetId, payload ?? System.Array.Empty<byte>(), excludedPlayerId) == true;
    }

    /// <summary>
    /// 订阅联机会话状态变化。
    /// Subscribes to multiplayer session state changes.
    /// </summary>
    /// <param name="handler">状态变化回调。State change callback.</param>
    public static void OnSessionChanged(Action<MultiplayerSessionState> handler)
    {
        MultiplayerSessionRegistry.OnSessionChanged(handler);
    }

    /// <summary>移除一次会话变化订阅，找到回调时返回 true。Removes one SessionChanged subscription and returns true if found.</summary>
    public static bool OffSessionChanged(Action<MultiplayerSessionState> handler) => MultiplayerSessionRegistry.OffSessionChanged(handler);

    /// <summary>
    /// 订阅玩家加入事件。
    /// Subscribes to player join events.
    /// </summary>
    /// <param name="handler">加入回调，参数为玩家 ID。Join callback with the player id.</param>
    public static void OnPlayerJoined(Action<ushort> handler)
    {
        MultiplayerSessionRegistry.OnPlayerJoined(handler);
    }

    /// <summary>移除一次玩家加入订阅，找到回调时返回 true。Removes one PlayerJoined subscription and returns true if found.</summary>
    public static bool OffPlayerJoined(Action<ushort> handler) => MultiplayerSessionRegistry.OffPlayerJoined(handler);

    /// <summary>
    /// 订阅玩家离开事件。
    /// Subscribes to player leave events.
    /// </summary>
    /// <param name="handler">离开回调，参数为玩家 ID。Leave callback with the player id.</param>
    public static void OnPlayerLeft(Action<ushort> handler)
    {
        MultiplayerSessionRegistry.OnPlayerLeft(handler);
    }

    /// <summary>移除一次玩家离开订阅，找到回调时返回 true。Removes one PlayerLeft subscription and returns true if found.</summary>
    public static bool OffPlayerLeft(Action<ushort> handler) => MultiplayerSessionRegistry.OffPlayerLeft(handler);

    /// <summary>
    /// 由联机适配器上报新的会话状态。
    /// Reports a new session state from a multiplayer adapter.
    /// </summary>
    /// <param name="state">会话状态。Session state.</param>
    public static void NotifySessionChanged(MultiplayerSessionState state)
    {
        MultiplayerSessionRegistry.NotifySessionChanged(state);
    }

    /// <summary>
    /// 由联机适配器上报玩家加入。
    /// Reports a player join from a multiplayer adapter.
    /// </summary>
    /// <param name="playerId">玩家 ID。Player id.</param>
    public static void NotifyPlayerJoined(ushort playerId)
    {
        MultiplayerSessionRegistry.NotifyPlayerJoined(playerId);
    }

    /// <summary>
    /// 由联机适配器上报玩家离开。
    /// Reports a player leave from a multiplayer adapter.
    /// </summary>
    /// <param name="playerId">玩家 ID。Player id.</param>
    public static void NotifyPlayerLeft(ushort playerId)
    {
        MultiplayerSessionRegistry.NotifyPlayerLeft(playerId);
    }

    /// <summary>
    /// 由联机适配器派发带发送方信息的 packet。
    /// Dispatches a received packet with sender information from a multiplayer adapter.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="payload">packet 负载。Packet payload.</param>
    /// <param name="context">发送方上下文。Sender context.</param>
    /// <returns>找到声明时返回 true。Returns true when a declaration was found.</returns>
    public static bool DispatchPacket(string packetId, byte[] payload, MultiplayerPacketContext context)
    {
        return DspCore.Multiplayer.DispatchPacket(packetId, payload, context);
    }

    /// <summary>
    /// 由可选联机适配器注册真实 transport。
    /// Registers the real transport from an optional multiplayer adapter.
    /// </summary>
    /// <param name="transport">联机 transport。Multiplayer transport.</param>
    public static void RegisterTransport(IMultiplayerTransport transport)
    {
        MultiplayerRuntime.RegisterTransport(transport);
        var sessionTransport = transport as IMultiplayerSessionTransport;
        MultiplayerSessionRegistry.NotifySessionChanged(sessionTransport?.Session ?? MultiplayerSessionState.Inactive);
    }

    /// <summary>
    /// 由可选联机适配器注销真实 transport。
    /// Unregisters the real transport from an optional multiplayer adapter.
    /// </summary>
    /// <param name="transport">联机 transport。Multiplayer transport.</param>
    public static void UnregisterTransport(IMultiplayerTransport transport)
    {
        if (MultiplayerRuntime.UnregisterTransport(transport))
        {
            MultiplayerSessionRegistry.NotifySessionChanged(MultiplayerSessionState.Inactive);
        }
    }

    /// <summary>
    /// 尝试获取指定 packet 描述。
    /// Tries to get a packet descriptor by id.
    /// </summary>
    public static bool TryGetPacket(string packetId, out MultiplayerPacketDescriptor descriptor)
    {
        return DspCore.Multiplayer.TryGetPacket(packetId, out descriptor);
    }

    /// <summary>
    /// 尝试获取指定主机转发描述。
    /// Tries to get a host relay descriptor by packet id.
    /// </summary>
    public static bool TryGetHostRelay(string packetId, out MultiplayerRelayDescriptor descriptor)
    {
        return DspCore.Multiplayer.TryGetRelay(packetId, out descriptor);
    }

    /// <summary>
    /// 尝试获取指定星球数据请求描述。
    /// Tries to get a planet data request descriptor by id.
    /// </summary>
    public static bool TryGetPlanetDataRequest(string requestId, out MultiplayerPlanetDataDescriptor descriptor)
    {
        return DspCore.Multiplayer.TryGetPlanetDataRequest(requestId, out descriptor);
    }

    /// <summary>
    /// 尝试获取指定客户端存档初始化描述。
    /// Tries to get a client save initializer descriptor by owner mod GUID.
    /// </summary>
    public static bool TryGetClientSaveInitializer(string ownerModGuid, out MultiplayerClientSaveDescriptor descriptor)
    {
        return DspCore.Multiplayer.TryGetClientSaveInitializer(ownerModGuid, out descriptor);
    }

    /// <summary>
    /// 由联机适配器把收到的 packet 派发给作者注册的处理器。
    /// Dispatches a received packet from a multiplayer adapter to the registered author handler.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="payload">packet 负载。Packet payload.</param>
    /// <returns>找到声明时返回 true。Returns true when a declaration was found.</returns>
    public static bool DispatchPacket(string packetId, byte[] payload)
    {
        return MultiplayerRuntime.DispatchPacket(packetId, payload);
    }

    /// <summary>
    /// 由联机适配器把需要主机处理的 packet 派发给主机处理器。
    /// Dispatches a host-handled packet from a multiplayer adapter to the host handler.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="payload">packet 负载。Packet payload.</param>
    /// <returns>找到声明时返回 true。Returns true when a declaration was found.</returns>
    public static bool DispatchHostRelay(string packetId, byte[] payload)
    {
        return MultiplayerRuntime.DispatchHostRelay(packetId, payload);
    }

    /// <summary>
    /// 由联机适配器把带发送方信息的主机转发 packet 派发给主机处理器。
    /// Dispatches a host-handled packet with sender information to the host handler.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="payload">packet 负载。Packet payload.</param>
    /// <param name="context">发送方上下文。Sender context.</param>
    /// <returns>找到声明时返回 true。Returns true when a declaration was found.</returns>
    public static bool DispatchHostRelay(string packetId, byte[] payload, MultiplayerPacketContext context)
    {
        return DspCore.Multiplayer.DispatchHostRelay(packetId, payload, context);
    }

    /// <summary>
    /// 由联机适配器导出某个星球的声明数据。
    /// Exports declared planet data for a multiplayer adapter.
    /// </summary>
    /// <param name="requestId">请求 ID。Request ID.</param>
    /// <param name="planetId">星球 ID。Planet ID.</param>
    /// <param name="payload">导出的负载。Exported payload.</param>
    /// <returns>找到声明并成功导出时返回 true。Returns true when the declaration exists and export succeeds.</returns>
    public static bool TryExportPlanetData(string requestId, int planetId, out byte[] payload)
    {
        return MultiplayerRuntime.TryExportPlanetData(requestId, planetId, out payload);
    }

    /// <summary>
    /// 由联机适配器导入某个星球的声明数据。
    /// Imports declared planet data from a multiplayer adapter.
    /// </summary>
    /// <param name="requestId">请求 ID。Request ID.</param>
    /// <param name="planetId">星球 ID。Planet ID.</param>
    /// <param name="payload">导入的负载。Imported payload.</param>
    /// <returns>找到声明时返回 true。Returns true when a declaration was found.</returns>
    public static bool ImportPlanetData(string requestId, int planetId, byte[] payload)
    {
        return MultiplayerRuntime.ImportPlanetData(requestId, planetId, payload);
    }

    /// <summary>
    /// 执行所有客户端缺失联机存档数据时的初始化回调。
    /// Runs all client missing-save initialization callbacks.
    /// </summary>
    public static void ApplyClientIntoOtherSaveInitializers()
    {
        MultiplayerRuntime.ApplyClientIntoOtherSave();
    }

    /// <summary>
    /// 尝试查询单机或联机指定玩家的只读背包、配送栏与连接存活快照。
    /// Tries to query a read-only snapshot of a local or remote player's inventory, delivery package, and connection status.
    /// </summary>
    public static bool TryGetPlayerInventory(ushort playerId, out PlayerInventorySnapshot snapshot)
    {
        return MultiplayerInventoryRuntime.TryGetPlayerInventory(playerId, out snapshot);
    }

    /// <summary>
    /// 请求向本地或远程玩家背包发放物品；若提供 reconnectDeliveryKey 且玩家离线/断线，则自动暂存至主机存档待领队列并在重连时补发。
    /// Requests adding items to a local or remote player's inventory, optionally queueing undelivered items in the host save for reconnect delivery.
    /// </summary>
    public static void RequestGivePlayerItem(
        ushort playerId,
        int itemId,
        int count,
        int inc = 0,
        Action<PlayerInventoryResult>? onResult = null,
        string? reconnectDeliveryKey = null,
        float timeoutSeconds = 10f)
    {
        MultiplayerInventoryRuntime.RequestGivePlayerItem(playerId, itemId, count, inc, onResult, reconnectDeliveryKey, timeoutSeconds);
    }

    /// <summary>
    /// 请求从本地或远程玩家背包扣除物品并异步回调实际扣除数量与增产点数。
    /// Requests removing items from a local or remote player's inventory and reports actual removed count and proliferator points via callback.
    /// </summary>
    public static void RequestTakePlayerItem(
        ushort playerId,
        int itemId,
        int count,
        Action<PlayerInventoryResult>? onResult = null,
        float timeoutSeconds = 10f)
    {
        MultiplayerInventoryRuntime.RequestTakePlayerItem(playerId, itemId, count, onResult, timeoutSeconds);
    }

    /// <summary>
    /// 主动触发向指定玩家派发主机存档中与 deliveryKey 匹配的离线待领物品。
    /// Manually triggers delivery of any host-persisted offline pending items matching deliveryKey to the specified player.
    /// </summary>
    public static void DeliverPendingPlayerItems(ushort playerId, string deliveryKey)
    {
        MultiplayerInventoryRuntime.DeliverPendingForKey(playerId, deliveryKey);
    }

    /// <summary>
    /// 注册低代码主机权威自动快照同步通道：主机标脏后按最小间隔节流推送给客户端，新玩家进房自动同步。
    /// Registers a low-code host-authoritative snapshot sync channel with throttled dirty broadcasts and automatic join sync.
    /// </summary>
    public static AutoSyncChannel RegisterAutoSync(
        string id,
        string ownerModGuid,
        Action<BinaryWriter> writeSnapshot,
        Action<BinaryReader> readSnapshot,
        float minIntervalSeconds = 1.0f,
        bool registerJoinSync = true)
    {
        return MultiplayerPragmaticRuntime.RegisterChannel(id, ownerModGuid, writeSnapshot, readSnapshot, minIntervalSeconds, registerJoinSync);
    }

    /// <summary>
    /// 直接复用已有存档处理器注册自动联机同步通道（5 行代码即可获得允许适度延迟的主机权威联机同步）。
    /// Registers an auto-sync channel directly from an existing ICoreSaveHandler for minimal-boilerplate host-authoritative multiplayer.
    /// </summary>
    public static AutoSyncChannel RegisterAutoSync(
        string ownerModGuid,
        ICoreSaveHandler saveHandler,
        float minIntervalSeconds = 1.0f,
        string id = "save",
        bool registerJoinSync = true)
    {
        if (saveHandler == null) throw new ArgumentNullException(nameof(saveHandler));
        return MultiplayerPragmaticRuntime.RegisterChannel(id, ownerModGuid, saveHandler.Export, saveHandler.Import, minIntervalSeconds, registerJoinSync);
    }

    /// <summary>
    /// 创建并注册一个基础类型或枚举的主机权威托管同步值。
    /// Creates and registers a host-authoritative synced value for primitive, string, or enum types.
    /// </summary>
    public static SyncedValue<T> SyncValue<T>(string id, string ownerModGuid, T defaultValue, float minIntervalSeconds = 0.25f)
    {
        var (write, read) = MultiplayerPragmaticRuntime.ResolveCodec<T>();
        return new SyncedValue<T>(id, ownerModGuid, defaultValue, write, read, minIntervalSeconds);
    }

    /// <summary>
    /// 使用自定义序列化器创建并注册一个主机权威托管同步值。
    /// Creates and registers a host-authoritative synced value using custom binary serialization delegates.
    /// </summary>
    public static SyncedValue<T> SyncValue<T>(
        string id,
        string ownerModGuid,
        T defaultValue,
        Action<BinaryWriter, T> write,
        Func<BinaryReader, T> read,
        float minIntervalSeconds = 0.25f)
    {
        if (write == null) throw new ArgumentNullException(nameof(write));
        if (read == null) throw new ArgumentNullException(nameof(read));
        return new SyncedValue<T>(id, ownerModGuid, defaultValue, write, read, minIntervalSeconds);
    }

    /// <summary>
    /// 注册无参数主机权威操作命令；客户端调用时自动发往主机执行并可选触发指定同步通道标脏。
    /// Registers a parameterless host-authoritative command that relays client invocations to the host and optionally marks an AutoSyncChannel dirty.
    /// </summary>
    public static HostCommand RegisterHostCommand(
        string id,
        string ownerModGuid,
        Action<ushort> executeOnHost,
        AutoSyncChannel? dirtyChannel = null)
    {
        if (executeOnHost == null) throw new ArgumentNullException(nameof(executeOnHost));
        return new HostCommand(id, ownerModGuid, executeOnHost, dirtyChannel);
    }

    /// <summary>
    /// 注册带参数主机权威操作命令（自动支持基础类型与枚举）。
    /// Registers a typed host-authoritative command for primitive, string, or enum arguments.
    /// </summary>
    public static HostCommand<TArg> RegisterHostCommand<TArg>(
        string id,
        string ownerModGuid,
        Action<TArg, ushort> executeOnHost,
        AutoSyncChannel? dirtyChannel = null)
    {
        if (executeOnHost == null) throw new ArgumentNullException(nameof(executeOnHost));
        var (write, read) = MultiplayerPragmaticRuntime.ResolveCodec<TArg>();
        return new HostCommand<TArg>(id, ownerModGuid, write, read, executeOnHost, dirtyChannel);
    }

    /// <summary>
    /// 使用自定义序列化器注册带参数主机权威操作命令。
    /// Registers a typed host-authoritative command with custom binary serialization delegates.
    /// </summary>
    public static HostCommand<TArg> RegisterHostCommand<TArg>(
        string id,
        string ownerModGuid,
        Action<BinaryWriter, TArg> write,
        Func<BinaryReader, TArg> read,
        Action<TArg, ushort> executeOnHost,
        AutoSyncChannel? dirtyChannel = null)
    {
        if (write == null) throw new ArgumentNullException(nameof(write));
        if (read == null) throw new ArgumentNullException(nameof(read));
        if (executeOnHost == null) throw new ArgumentNullException(nameof(executeOnHost));
        return new HostCommand<TArg>(id, ownerModGuid, write, read, executeOnHost, dirtyChannel);
    }
}

/// <summary>提供本模组的联机注册入口。Provides multiplayer registration for the bound mod.</summary>
public static class ModContextMultiplayer
{
    /// <summary>登记本模组的客户端缺档初始化回调。Registers this mod's client initializer for missing save data.</summary>
    public static void RegisterClientIntoOtherSave(this ModContext mod, Action intoOtherSave) =>
        Multiplayer.RegisterClientIntoOtherSave((mod ?? throw new ArgumentNullException(nameof(mod))).Guid, intoOtherSave);
}
