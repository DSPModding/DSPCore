using System;
using System.Collections.Generic;
using System.IO;

namespace DSPCore;

public static partial class ModExtensions
{
    /// <summary>创建按玩家和会话去重的主机请求流，上限包含 16 字节请求头。Creates a per-player, session-aware request stream with the 16-byte header included in its limit.</summary>
    internal static HostRequestStream CreateHostRequestStream(this ModContext mod, int maxLength)
    {
        _ = Owner(mod);
        return new HostRequestStream(maxLength);
    }

    /// <summary>注册本模组的联机协议版本，可配置入房校验和设置交换。Registers this mod's protocol version with optional join validation and settings exchange.</summary>
    public static void RegisterModSync(this ModContext mod, string version, Action<ModSyncOptions>? configure = null)
    {
        var owner = Owner(mod);
        var options = new ModSyncOptions();
        configure?.Invoke(options);
        if (options.ImportWhenWorldReady != null && (options.ImportJoinState != null || options.OnJoinAborted != null))
            throw new ArgumentException("Deferred import cannot be combined with immediate import or its rollback.", nameof(configure));
        Multiplayer.RegisterModSync(new ModSyncDescriptor(owner, version, options.ExportJoinState, options.ImportJoinState, options.CheckVersion)
        {
            ImportWhenWorldReady = options.ImportWhenWorldReady,
            OnJoinAborted = options.OnJoinAborted
        });
    }

    /// <summary>登记本模组的客户端缺档初始化回调。Registers this mod's client initializer for missing save data.</summary>
    public static void RegisterClientIntoOtherSave(this ModContext mod, Action intoOtherSave) =>
        Multiplayer.RegisterClientIntoOtherSave(Owner(mod), intoOtherSave);

    /// <summary>绑定只发送的数据包编号，不注册接收回调。Binds a send-only packet ID without registering a receiver.</summary>
    internal static PacketSender CreatePacketSender(this ModContext mod, string packetId)
    {
        _ = Owner(mod);
        return new PacketSender(mod.LocalKey(packetId));
    }

    /// <summary>注册数据包处理器并返回对应的发送器。Registers a packet handler and returns its sender.</summary>
    public static PacketSender RegisterPacket(this ModContext mod, string packetId, Action<byte[]> handler)
    {
        var owner = Owner(mod);
        var key = mod.LocalKey(packetId);
        Multiplayer.RegisterPacket(new MultiplayerPacketDescriptor(key, owner, handler) { AllowsClientPackets = true });
        return new PacketSender(key);
    }

    /// <summary>注册带发送方信息的数据包处理器并返回对应的发送器。Registers a sender-aware packet handler and returns its sender.</summary>
    public static PacketSender RegisterPacket(this ModContext mod, string packetId, Action<byte[], MultiplayerPacketContext> handler)
    {
        var owner = Owner(mod);
        var key = mod.LocalKey(packetId);
        if (handler == null) throw new ArgumentNullException(nameof(handler));
        Multiplayer.RegisterPacket(new MultiplayerPacketDescriptor(key, owner, bytes => handler(bytes, MultiplayerPacketContext.Local), handler)
            { AllowsClientPackets = true });
        return new PacketSender(key);
    }

    /// <summary>绑定只发送的主机转发编号，不注册主机处理器。Binds a send-only host relay ID without registering a host handler.</summary>
    internal static MultiplayerMessageSender CreateHostRelaySender(this ModContext mod, string packetId)
    {
        _ = Owner(mod);
        return new MultiplayerMessageSender(mod.LocalKey(packetId), Multiplayer.SendHostRelay, Multiplayer.SendHostRelay);
    }

    /// <summary>注册主机转发处理器并返回对应的发送器。Registers a host relay handler and returns its sender.</summary>
    public static MultiplayerMessageSender RegisterHostRelay(this ModContext mod, string packetId, Action<byte[]> handleOnHost)
    {
        var owner = Owner(mod);
        var key = mod.LocalKey(packetId);
        Multiplayer.RegisterHostRelay(key, owner, handleOnHost);
        return new MultiplayerMessageSender(key, Multiplayer.SendHostRelay, Multiplayer.SendHostRelay);
    }

    /// <summary>注册带发送方信息的主机转发处理器并返回对应的发送器。Registers a sender-aware host relay handler and returns its sender.</summary>
    public static MultiplayerMessageSender RegisterHostRelay(this ModContext mod, string packetId, Action<byte[], MultiplayerPacketContext> handleOnHost)
    {
        var owner = Owner(mod);
        var key = mod.LocalKey(packetId);
        Multiplayer.RegisterHostRelay(key, owner, handleOnHost);
        return new MultiplayerMessageSender(key, Multiplayer.SendHostRelay, Multiplayer.SendHostRelay);
    }

    /// <summary>绑定只发送的状态变更编号，不注册应用回调。Binds a send-only state-change ID without registering an apply callback.</summary>
    internal static MultiplayerMessageSender CreateStateChangeSender(this ModContext mod, string packetId)
    {
        _ = Owner(mod);
        return new MultiplayerMessageSender(mod.LocalKey(packetId), Multiplayer.SendStateChange, Multiplayer.SendStateChange);
    }

    /// <summary>注册双向状态变更，主机接受后自动转发。Registers a state change relayed to other clients when accepted by the host.</summary>
    public static MultiplayerMessageSender RegisterStateChange(this ModContext mod, string packetId, Func<BinaryReader, bool> apply)
    {
        var owner = Owner(mod);
        var key = mod.LocalKey(packetId);
        Multiplayer.RegisterStateChange(key, owner, apply);
        return new MultiplayerMessageSender(key, Multiplayer.SendStateChange, Multiplayer.SendStateChange);
    }

    /// <summary>注册由主机应用后无条件转发的双向状态变更。Registers a state change always relayed after the host applies it.</summary>
    public static MultiplayerMessageSender RegisterStateChange(this ModContext mod, string packetId, Action<BinaryReader> apply)
    {
        var owner = Owner(mod);
        var key = mod.LocalKey(packetId);
        Multiplayer.RegisterStateChange(key, owner, apply);
        return new MultiplayerMessageSender(key, Multiplayer.SendStateChange, Multiplayer.SendStateChange);
    }

    /// <summary>绑定星球请求编号，不注册本地导入或导出回调。Binds a planet request ID without registering local import or export callbacks.</summary>
    internal static PlanetDataRequest CreatePlanetDataRequest(this ModContext mod, string requestId)
    {
        _ = Owner(mod);
        return new PlanetDataRequest(mod.LocalKey(requestId));
    }

    /// <summary>注册星球数据交换，默认仅手动请求。Registers planet data exchange with manual requests by default.</summary>
    public static PlanetDataRequest RegisterPlanetData(this ModContext mod, string requestId, Func<int, byte[]> exportPlanetData,
        Action<int, byte[]> importPlanetData, bool autoSyncOnPlanetLoad = false)
    {
        var owner = Owner(mod);
        var key = mod.LocalKey(requestId);
        Multiplayer.RegisterPlanetData(key, owner, exportPlanetData, importPlanetData, autoSyncOnPlanetLoad);
        return new PlanetDataRequest(key);
    }

    /// <summary>注册主机权威快照通道，默认每秒最多广播一次并同步入房快照。Registers host snapshots with a one-second minimum interval and join sync by default.</summary>
    public static AutoSyncChannel RegisterAutoSync(this ModContext mod, string id, Action<BinaryWriter> writeSnapshot,
        Action<BinaryReader> readSnapshot, Action<AutoSyncOptions>? configure = null)
    {
        var owner = Owner(mod);
        var options = new AutoSyncOptions();
        configure?.Invoke(options);
        return Multiplayer.RegisterAutoSync(id, owner, writeSnapshot, readSnapshot, options.MinIntervalSeconds, options.RegisterJoinSync);
    }

    /// <summary>复用存档处理器注册自动同步，默认通道编号为 save。Registers automatic sync from a save handler using the default channel ID save.</summary>
    internal static AutoSyncChannel RegisterAutoSync(this ModContext mod, ICoreSaveHandler saveHandler, string id = "save",
        Action<AutoSyncOptions>? configure = null)
    {
        if (saveHandler == null) throw new ArgumentNullException(nameof(saveHandler));
        return mod.RegisterAutoSync(id, saveHandler.Export, saveHandler.Import, configure);
    }

    /// <summary>注册主机权威同步值，默认最小广播间隔为四分之一秒。Registers a host-authoritative value with a quarter-second minimum broadcast interval by default.</summary>
    public static SyncedValue<T> RegisterSyncedValue<T>(this ModContext mod, string id, T defaultValue, float minIntervalSeconds = 0.25f) =>
        Multiplayer.SyncValue(id, Owner(mod), defaultValue, minIntervalSeconds);

    /// <summary>使用自定义编解码器注册主机权威同步值。Registers a host-authoritative value with a custom codec.</summary>
    public static SyncedValue<T> RegisterSyncedValue<T>(this ModContext mod, string id, T defaultValue, MultiplayerCodec<T> codec,
        float minIntervalSeconds = 0.25f)
    {
        if (codec == null) throw new ArgumentNullException(nameof(codec));
        return Multiplayer.SyncValue(id, Owner(mod), defaultValue, codec.Write, codec.Read, minIntervalSeconds);
    }

    /// <summary>注册无参数主机命令。Registers a parameterless host command.</summary>
    public static HostCommand RegisterHostCommand(this ModContext mod, string id, Action<ushort> executeOnHost, AutoSyncChannel? dirtyChannel = null) =>
        Multiplayer.RegisterHostCommand(id, Owner(mod), executeOnHost, dirtyChannel);

    /// <summary>注册带参数主机命令。Registers a typed host command.</summary>
    public static HostCommand<TArg> RegisterHostCommand<TArg>(this ModContext mod, string id, Action<TArg, ushort> executeOnHost, AutoSyncChannel? dirtyChannel = null) =>
        Multiplayer.RegisterHostCommand(id, Owner(mod), executeOnHost, dirtyChannel);

    /// <summary>使用自定义编解码器注册带参数主机命令。Registers a typed host command with a custom codec.</summary>
    public static HostCommand<TArg> RegisterHostCommand<TArg>(this ModContext mod, string id, MultiplayerCodec<TArg> codec,
        Action<TArg, ushort> executeOnHost, AutoSyncChannel? dirtyChannel = null)
    {
        if (codec == null) throw new ArgumentNullException(nameof(codec));
        return Multiplayer.RegisterHostCommand(id, Owner(mod), codec.Write, codec.Read, executeOnHost, dirtyChannel);
    }

    /// <summary>订阅会话变化，释放句柄可退订。Subscribes to session changes until disposed.</summary>
    public static IDisposable OnSessionChanged(this ModContext mod, Action<MultiplayerSessionState> handler)
    {
        _ = Owner(mod);
        return Multiplayer.OnSessionChanged(handler);
    }

    /// <summary>订阅玩家加入，释放句柄可退订。Subscribes to player arrivals until disposed.</summary>
    public static IDisposable OnPlayerJoined(this ModContext mod, Action<ushort> handler)
    {
        _ = Owner(mod);
        return Multiplayer.OnPlayerJoined(handler);
    }

    /// <summary>订阅玩家离开，释放句柄可退订。Subscribes to player departures until disposed.</summary>
    public static IDisposable OnPlayerLeft(this ModContext mod, Action<ushort> handler)
    {
        _ = Owner(mod);
        return Multiplayer.OnPlayerLeft(handler);
    }

    /// <summary>订阅星球加载请求，释放句柄可退订。Subscribes to planet load requests until disposed.</summary>
    public static IDisposable OnPlanetLoadRequest(this ModContext mod, Action<int> handler)
    {
        _ = Owner(mod);
        return Multiplayer.OnPlanetLoadRequest(handler);
    }

    /// <summary>订阅暂存数据应用后的星球加载完成通知，释放句柄可退订。Subscribes to planet load completion after buffered imports until disposed.</summary>
    public static IDisposable OnPlanetLoadFinished(this ModContext mod, Action<int> handler)
    {
        _ = Owner(mod);
        return Multiplayer.OnPlanetLoadFinished(handler);
    }

    /// <summary>请求向本地或远程玩家发放物品，可配置回执及重连补发。Requests an item grant with optional acknowledgment and reconnect delivery.</summary>
    public static void RequestGivePlayerItem(this ModContext mod, ushort playerId, int itemId, int count, Action<PlayerItemGrantOptions>? configure = null)
    {
        _ = Owner(mod);
        var options = new PlayerItemGrantOptions();
        configure?.Invoke(options);
        Multiplayer.RequestGivePlayerItem(playerId, itemId, count, options.Inc, options.OnResult, options.ReconnectDeliveryKey, options.TimeoutSeconds);
    }

    /// <summary>从本机主背包扣物并返回实扣数量和增产点数。Takes items from the local inventory and returns the actual count and proliferator points.</summary>
    public static PlayerInventoryResult TakeLocalItem(this ModContext mod, int itemId, int count)
    {
        _ = Owner(mod);
        return MultiplayerInventoryRuntime.TakeLocalItem(Multiplayer.LocalPlayerId, itemId, count);
    }

    /// <summary>从本机主背包依次扣物并同步回调一次，部分扣除由调用方决定是否退款。Takes local items in order and reports once synchronously so the caller can refund partial payments.</summary>
    public static void TakeLocalItems(this ModContext mod, IReadOnlyList<KeyValuePair<int, int>> costs,
        Action<bool, IReadOnlyList<PlayerInventoryResult>> complete)
    {
        _ = Owner(mod);
        Multiplayer.RequestTakePlayerItems(Multiplayer.LocalPlayerId, costs, complete);
    }

    /// <summary>向指定玩家补发主机队列中匹配该键的物品。Delivers pending items matching the key to the specified player.</summary>
    internal static void DeliverPendingPlayerItems(this ModContext mod, ushort playerId, string deliveryKey)
    {
        _ = Owner(mod);
        Multiplayer.DeliverPendingPlayerItems(playerId, deliveryKey);
    }
}
