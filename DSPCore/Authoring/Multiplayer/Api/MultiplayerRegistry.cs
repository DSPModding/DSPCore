using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 管理可选联机桥声明。
/// Manages optional multiplayer bridge declarations.
/// </summary>
public sealed class MultiplayerRegistry
{
    private readonly SortedDictionary<string, ModSyncDescriptor> syncs = new(StringComparer.Ordinal);

    internal void RegisterModSync(ModSyncDescriptor descriptor)
    {
        if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
        if (string.IsNullOrWhiteSpace(descriptor.ModGuid) || string.IsNullOrWhiteSpace(descriptor.Version))
            throw new ArgumentException("A mod GUID and version are required.", nameof(descriptor));
        syncs[descriptor.ModGuid] = descriptor;
    }

    internal void RemoveAutoSync(string packetId) => syncs.Remove(packetId);

    internal ModSyncDescriptor[] GetModSyncs() => syncs.Values.ToArray();

    private readonly Dictionary<string, MultiplayerPacketDescriptor> packets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MultiplayerRelayDescriptor> relays = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MultiplayerPlanetDataDescriptor> planetData = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MultiplayerClientSaveDescriptor> clientSaves = new(StringComparer.Ordinal);

    /// <summary>
    /// 注册一个 packet 处理器。
    /// Registers a packet handler.
    /// </summary>
    /// <param name="descriptor">packet 描述。Packet descriptor.</param>
    public void RegisterPacket(MultiplayerPacketDescriptor descriptor)
    {
        packets[descriptor.PacketId] = descriptor;
    }

    /// <summary>
    /// 注册一个主机转发边界。
    /// Registers a host relay boundary.
    /// </summary>
    /// <param name="descriptor">转发描述。Relay descriptor.</param>
    public void RegisterRelay(MultiplayerRelayDescriptor descriptor)
    {
        relays[descriptor.PacketId] = descriptor;
    }

    /// <summary>
    /// 注册一个星球数据请求边界。
    /// Registers a planet data request boundary.
    /// </summary>
    /// <param name="descriptor">星球数据描述。Planet data descriptor.</param>
    public void RegisterPlanetData(MultiplayerPlanetDataDescriptor descriptor)
    {
        planetData[descriptor.RequestId] = descriptor;
    }

    /// <summary>
    /// 注册客户端缺失联机存档数据时的初始化回调。
    /// Registers a client initialization callback used when multiplayer save data is absent.
    /// </summary>
    /// <param name="descriptor">客户端存档描述。Client save descriptor.</param>
    public void RegisterClientIntoOtherSave(MultiplayerClientSaveDescriptor descriptor)
    {
        clientSaves[descriptor.OwnerModGuid] = descriptor;
    }

    /// <summary>
    /// 把带发送方信息的 packet 派发给作者处理器。
    /// Dispatches a packet with sender information to the author handler.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="payload">packet 负载。Packet payload.</param>
    /// <param name="context">发送方上下文。Sender context.</param>
    /// <returns>找到声明时返回 true。Returns true when a declaration was found.</returns>
    public bool DispatchPacket(string packetId, byte[] payload, MultiplayerPacketContext context)
    {
        if (!packets.TryGetValue(packetId, out var descriptor))
        {
            return false;
        }

        context ??= MultiplayerPacketContext.Local;
        try
        {
            if (descriptor.ContextHandler != null)
            {
                descriptor.ContextHandler(payload, context);
            }
            else
            {
                descriptor.Handler(payload);
            }

            return true;
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            DspCore.Logger?.LogError($"{descriptor.OwnerModGuid} multiplayer packet {packetId} handler failed: {ex}");
            return true;
        }
    }

    /// <summary>
    /// 获取所有 packet 描述快照。
    /// Gets a snapshot of all packet descriptors.
    /// </summary>
    /// <returns>packet 描述集合。Packet descriptor collection.</returns>
    public IReadOnlyCollection<MultiplayerPacketDescriptor> GetAll()
    {
        return packets.Values.ToArray();
    }

    /// <summary>
    /// 尝试获取指定 packet 描述。
    /// Tries to get a packet descriptor by id.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="descriptor">返回的 packet 描述。Returned packet descriptor.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    public bool TryGetPacket(string packetId, out MultiplayerPacketDescriptor descriptor)
    {
        return packets.TryGetValue(packetId, out descriptor!);
    }

    /// <summary>
    /// 把带发送方信息的主机转发 packet 派发给作者处理器。
    /// Dispatches a host relay packet with sender information to the author handler.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="payload">packet 负载。Packet payload.</param>
    /// <param name="context">发送方上下文。Sender context.</param>
    /// <returns>找到声明时返回 true。Returns true when a declaration was found.</returns>
    public bool DispatchHostRelay(string packetId, byte[] payload, MultiplayerPacketContext context)
    {
        if (!relays.TryGetValue(packetId, out var descriptor))
        {
            return false;
        }

        context ??= MultiplayerPacketContext.Local;
        try
        {
            if (descriptor.ContextHandler != null)
            {
                descriptor.ContextHandler(payload, context);
            }
            else
            {
                descriptor.HandleOnHost(payload);
            }

            return true;
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            DspCore.Logger?.LogError($"{descriptor.OwnerModGuid} multiplayer host relay {packetId} handler failed: {ex}");
            return true;
        }
    }

    /// <summary>
    /// 获取所有主机转发描述快照。
    /// Gets a snapshot of all host relay descriptors.
    /// </summary>
    /// <returns>转发描述集合。Relay descriptor collection.</returns>
    public IReadOnlyCollection<MultiplayerRelayDescriptor> GetRelays()
    {
        return relays.Values.ToArray();
    }

    /// <summary>
    /// 尝试获取指定主机转发描述。
    /// Tries to get a host relay descriptor by packet id.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="descriptor">返回的转发描述。Returned relay descriptor.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    public bool TryGetRelay(string packetId, out MultiplayerRelayDescriptor descriptor)
    {
        return relays.TryGetValue(packetId, out descriptor!);
    }

    /// <summary>
    /// 获取所有星球数据描述快照。
    /// Gets a snapshot of all planet data descriptors.
    /// </summary>
    /// <returns>星球数据描述集合。Planet data descriptor collection.</returns>
    public IReadOnlyCollection<MultiplayerPlanetDataDescriptor> GetPlanetDataRequests()
    {
        return planetData.Values.ToArray();
    }

    /// <summary>
    /// 尝试获取指定星球数据请求描述。
    /// Tries to get a planet data request descriptor by id.
    /// </summary>
    /// <param name="requestId">请求 ID。Request ID.</param>
    /// <param name="descriptor">返回的星球数据描述。Returned planet data descriptor.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    public bool TryGetPlanetDataRequest(string requestId, out MultiplayerPlanetDataDescriptor descriptor)
    {
        return planetData.TryGetValue(requestId, out descriptor!);
    }

    /// <summary>
    /// 获取所有客户端存档初始化描述快照。
    /// Gets a snapshot of all client save initialization descriptors.
    /// </summary>
    /// <returns>客户端存档描述集合。Client save descriptor collection.</returns>
    public IReadOnlyCollection<MultiplayerClientSaveDescriptor> GetClientSaveInitializers()
    {
        return clientSaves.Values.ToArray();
    }

    /// <summary>
    /// 尝试获取指定客户端存档初始化描述。
    /// Tries to get a client save initializer descriptor by owner mod GUID.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="descriptor">返回的客户端存档描述。Returned client save descriptor.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    public bool TryGetClientSaveInitializer(string ownerModGuid, out MultiplayerClientSaveDescriptor descriptor)
    {
        return clientSaves.TryGetValue(ownerModGuid, out descriptor!);
    }
}
