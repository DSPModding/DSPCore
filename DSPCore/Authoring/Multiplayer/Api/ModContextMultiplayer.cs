using System;
using System.IO;

namespace DSPCore;

/// <summary>
/// 提供绑定模组的可选联机注册入口。
/// Provides optional multiplayer registration entries for the bound mod.
/// </summary>
public static class ModContextMultiplayer
{
    private static string Owner(ModContext mod) =>
        mod?.Guid ?? throw new ArgumentNullException(nameof(mod));

    /// <summary>创建按玩家和会话去重的主机请求流，上限包含 16 字节请求头。Creates a per-player, session-aware request stream with the 16-byte header included in its limit.</summary>
    public static HostRequestStream CreateHostRequestStream(this ModContext mod, int maxLength)
    {
        _ = Owner(mod);
        return new HostRequestStream(maxLength);
    }

    /// <summary>注册本模组的联机版本与加入设置。Registers this mod's multiplayer version and join settings.</summary>
    public static void RegisterModSync(this ModContext mod, string version, Action<BinaryWriter>? exportJoinState = null,
        Action<BinaryReader>? importJoinState = null, Func<string, string, bool>? checkVersion = null, Action? onJoinAborted = null) =>
        Multiplayer.RegisterModSync(new ModSyncDescriptor(Owner(mod), version, exportJoinState, importJoinState, checkVersion)
            { OnJoinAborted = onJoinAborted });

    /// <summary>注册本模组的联机版本与延迟至星系就绪后执行的加入设置导入。Registers this mod's multiplayer version and deferred world-ready join-state import.</summary>
    public static void RegisterModSyncWhenWorldReady(this ModContext mod, string version, Action<BinaryWriter>? exportJoinState = null,
        Action<BinaryReader>? importWhenWorldReady = null, Func<string, string, bool>? checkVersion = null) =>
        Multiplayer.RegisterModSyncWhenWorldReady(Owner(mod), version, exportJoinState, importWhenWorldReady, checkVersion);

    /// <summary>登记本模组的客户端缺档初始化回调。Registers this mod's client initializer for missing save data.</summary>
    public static void RegisterClientIntoOtherSave(this ModContext mod, Action intoOtherSave) =>
        Multiplayer.RegisterClientIntoOtherSave(Owner(mod), intoOtherSave);

    /// <summary>
    /// 注册联机数据包。
    /// Registers a multiplayer packet handler.
    /// </summary>
    public static void RegisterPacket(this ModContext mod, string packetId, Action<byte[]> handler) =>
        Multiplayer.RegisterPacket(packetId, Owner(mod), handler);

    /// <summary>
    /// 注册带发送方上下文的联机数据包处理器。
    /// Registers a sender-aware multiplayer packet handler.
    /// </summary>
    public static void RegisterPacket(this ModContext mod, string packetId, Action<byte[], MultiplayerPacketContext> handler) =>
        Multiplayer.RegisterPacket(packetId, Owner(mod), handler);

    /// <summary>
    /// 注册联机主机转发包。
    /// Registers a multiplayer host relay handler.
    /// </summary>
    public static void RegisterHostRelay(this ModContext mod, string packetId, Action<byte[]> handleOnHost) =>
        Multiplayer.RegisterHostRelay(packetId, Owner(mod), handleOnHost);

    /// <summary>
    /// 注册带发送方上下文的联机主机转发包处理器。
    /// Registers a sender-aware multiplayer host relay handler.
    /// </summary>
    public static void RegisterHostRelay(this ModContext mod, string packetId, Action<byte[], MultiplayerPacketContext> handleOnHost) =>
        Multiplayer.RegisterHostRelay(packetId, Owner(mod), handleOnHost);

    /// <summary>
    /// 注册双向联机状态变更同步（主机通过后自动转发给其余客户端）。
    /// Registers bidirectional multiplayer state-change sync (automatically relayed by the host to other clients when accepted).
    /// </summary>
    public static void RegisterStateChange(this ModContext mod, string packetId, Func<BinaryReader, bool> apply) =>
        Multiplayer.RegisterStateChange(packetId, Owner(mod), apply);

    /// <summary>
    /// 注册无条件转发的双向联机状态变更同步。
    /// Registers bidirectional multiplayer state-change sync that always relays host-applied changes to other clients.
    /// </summary>
    public static void RegisterStateChange(this ModContext mod, string packetId, Action<BinaryReader> apply) =>
        Multiplayer.RegisterStateChange(packetId, Owner(mod), apply);

    /// <summary>
    /// 注册联机星球数据同步请求。
    /// Registers a multiplayer planet data sync request.
    /// </summary>
    public static void RegisterPlanetData(this ModContext mod, string requestId, Func<int, byte[]> exportPlanetData, Action<int, byte[]> importPlanetData) =>
        Multiplayer.RegisterPlanetData(requestId, Owner(mod), exportPlanetData, importPlanetData);

    /// <summary>
    /// 注册联机星球数据同步请求，并可选在客户端加载星球时自动请求。
    /// Registers a multiplayer planet data sync request with optional automatic requests on client planet load.
    /// </summary>
    public static void RegisterPlanetData(this ModContext mod, string requestId, Func<int, byte[]> exportPlanetData, Action<int, byte[]> importPlanetData, bool autoSyncOnPlanetLoad) =>
        Multiplayer.RegisterPlanetData(requestId, Owner(mod), exportPlanetData, importPlanetData, autoSyncOnPlanetLoad);

    /// <summary>
    /// 注册低代码主机权威自动快照同步通道。
    /// Registers a low-code host-authoritative snapshot sync channel owned by this mod.
    /// </summary>
    public static AutoSyncChannel RegisterAutoSync(
        this ModContext mod,
        string id,
        Action<BinaryWriter> writeSnapshot,
        Action<BinaryReader> readSnapshot,
        float minIntervalSeconds = 1.0f,
        bool registerJoinSync = true) =>
        Multiplayer.RegisterAutoSync(id, Owner(mod), writeSnapshot, readSnapshot, minIntervalSeconds, registerJoinSync);

    /// <summary>
    /// 直接复用本模组存档处理器注册低代码自动联机同步通道。
    /// Registers a low-code auto-sync channel directly from an existing save handler.
    /// </summary>
    public static AutoSyncChannel RegisterAutoSync(
        this ModContext mod,
        ICoreSaveHandler saveHandler,
        float minIntervalSeconds = 1.0f,
        string id = "save",
        bool registerJoinSync = true) =>
        Multiplayer.RegisterAutoSync(Owner(mod), saveHandler, minIntervalSeconds, id, registerJoinSync);

    /// <summary>
    /// 创建并注册一个属于本模组的主机权威托管同步值。
    /// Creates and registers a host-authoritative synced value owned by this mod.
    /// </summary>
    public static SyncedValue<T> SyncValue<T>(this ModContext mod, string id, T defaultValue, float minIntervalSeconds = 0.25f) =>
        Multiplayer.SyncValue(id, Owner(mod), defaultValue, minIntervalSeconds);

    /// <summary>
    /// 使用自定义序列化器创建属于本模组的主机权威托管同步值。
    /// Creates and registers a host-authoritative synced value owned by this mod with custom binary codecs.
    /// </summary>
    public static SyncedValue<T> SyncValue<T>(
        this ModContext mod,
        string id,
        T defaultValue,
        Action<BinaryWriter, T> write,
        Func<BinaryReader, T> read,
        float minIntervalSeconds = 0.25f) =>
        Multiplayer.SyncValue(id, Owner(mod), defaultValue, write, read, minIntervalSeconds);

    /// <summary>
    /// 注册属于本模组的无参数主机权威操作命令。
    /// Registers a parameterless host-authoritative command owned by this mod.
    /// </summary>
    public static HostCommand RegisterHostCommand(this ModContext mod, string id, Action<ushort> executeOnHost, AutoSyncChannel? dirtyChannel = null) =>
        Multiplayer.RegisterHostCommand(id, Owner(mod), executeOnHost, dirtyChannel);

    /// <summary>
    /// 注册属于本模组的带参数主机权威操作命令。
    /// Registers a typed host-authoritative command owned by this mod.
    /// </summary>
    public static HostCommand<TArg> RegisterHostCommand<TArg>(this ModContext mod, string id, Action<TArg, ushort> executeOnHost, AutoSyncChannel? dirtyChannel = null) =>
        Multiplayer.RegisterHostCommand(id, Owner(mod), executeOnHost, dirtyChannel);

    /// <summary>
    /// 使用自定义序列化器注册属于本模组的带参数主机权威操作命令。
    /// Registers a typed host-authoritative command owned by this mod with custom binary codecs.
    /// </summary>
    public static HostCommand<TArg> RegisterHostCommand<TArg>(
        this ModContext mod,
        string id,
        Action<BinaryWriter, TArg> write,
        Func<BinaryReader, TArg> read,
        Action<TArg, ushort> executeOnHost,
        AutoSyncChannel? dirtyChannel = null) =>
        Multiplayer.RegisterHostCommand(id, Owner(mod), write, read, executeOnHost, dirtyChannel);
}
