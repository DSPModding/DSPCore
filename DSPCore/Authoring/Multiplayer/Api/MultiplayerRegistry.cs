using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 管理可选联机桥声明。
/// Manages optional multiplayer bridge declarations.
/// </summary>
internal sealed class MultiplayerRegistry
{
    private const string BuiltInPacketPrefix = "dspcore.mp.";
    private readonly object syncRoot = new();
    private readonly SortedDictionary<string, ModSyncDescriptor> syncs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MultiplayerPacketDescriptor> packets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MultiplayerRelayDescriptor> relays = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MultiplayerPlanetDataDescriptor> planetData = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string?> legacyPackets = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string?> legacyRelays = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string?> legacyPlanetData = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MultiplayerClientSaveDescriptor> clientSaves = new(StringComparer.Ordinal);

    internal void RegisterModSync(ModSyncDescriptor descriptor)
    {
        if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
        if (string.IsNullOrWhiteSpace(descriptor.ModGuid) || string.IsNullOrWhiteSpace(descriptor.Version))
            throw new ArgumentException("A mod GUID and version are required.", nameof(descriptor));
        lock (syncRoot)
        {
            syncs[descriptor.ModGuid] = descriptor;
        }
    }

    internal void RemoveAutoSync(string packetId)
    {
        if (string.IsNullOrWhiteSpace(packetId)) return;
        lock (syncRoot)
        {
            syncs.Remove(packetId);
        }
    }

    internal ModSyncDescriptor[] GetModSyncs()
    {
        lock (syncRoot)
        {
            return syncs.Values.ToArray();
        }
    }

    /// <summary>
    /// 注册一个 packet 处理器。
    /// Registers a packet handler.
    /// </summary>
    /// <param name="descriptor">packet 描述。Packet descriptor.</param>
    internal void RegisterPacket(MultiplayerPacketDescriptor descriptor)
    {
        if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
        if (string.IsNullOrWhiteSpace(descriptor.PacketId))
            throw new ArgumentException("Packet id cannot be empty.", nameof(descriptor));
        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid))
            throw new ArgumentException("Packet owner mod GUID cannot be empty.", nameof(descriptor));
        if (descriptor.Handler == null)
            throw new ArgumentException("Packet handler cannot be null.", nameof(descriptor));
        EnsureBuiltInOwnership(descriptor.PacketId, descriptor.OwnerModGuid);

        lock (syncRoot)
        {
            if (packets.TryGetValue(descriptor.PacketId, out var existing) &&
                !string.Equals(existing.OwnerModGuid, descriptor.OwnerModGuid, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Packet '{descriptor.PacketId}' belongs to '{existing.OwnerModGuid}', not '{descriptor.OwnerModGuid}'.");
            }

            packets[descriptor.PacketId] = descriptor;
            IndexLegacyId(legacyPackets, descriptor.PacketId, descriptor.OwnerModGuid);
        }
    }

    /// <summary>
    /// 注册一个主机转发边界。
    /// Registers a host relay boundary.
    /// </summary>
    /// <param name="descriptor">转发描述。Relay descriptor.</param>
    internal void RegisterRelay(MultiplayerRelayDescriptor descriptor)
    {
        if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
        if (string.IsNullOrWhiteSpace(descriptor.PacketId))
            throw new ArgumentException("Relay id cannot be empty.", nameof(descriptor));
        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid))
            throw new ArgumentException("Relay owner mod GUID cannot be empty.", nameof(descriptor));
        if (descriptor.HandleOnHost == null)
            throw new ArgumentException("Host relay handler cannot be null.", nameof(descriptor));
        EnsureBuiltInOwnership(descriptor.PacketId, descriptor.OwnerModGuid);

        lock (syncRoot)
        {
            if (relays.TryGetValue(descriptor.PacketId, out var existing) &&
                !string.Equals(existing.OwnerModGuid, descriptor.OwnerModGuid, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Host relay '{descriptor.PacketId}' belongs to '{existing.OwnerModGuid}', not '{descriptor.OwnerModGuid}'.");
            }

            relays[descriptor.PacketId] = descriptor;
            IndexLegacyId(legacyRelays, descriptor.PacketId, descriptor.OwnerModGuid);
        }
    }

    /// <summary>
    /// 注册一个星球数据请求边界。
    /// Registers a planet data request boundary.
    /// </summary>
    /// <param name="descriptor">星球数据描述。Planet data descriptor.</param>
    internal void RegisterPlanetData(MultiplayerPlanetDataDescriptor descriptor)
    {
        if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
        if (string.IsNullOrWhiteSpace(descriptor.RequestId))
            throw new ArgumentException("Planet data request id cannot be empty.", nameof(descriptor));
        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid))
            throw new ArgumentException("Planet data owner mod GUID cannot be empty.", nameof(descriptor));
        if (descriptor.ExportPlanetData == null)
            throw new ArgumentException("Planet data export callback cannot be null.", nameof(descriptor));
        if (descriptor.ImportPlanetData == null)
            throw new ArgumentException("Planet data import callback cannot be null.", nameof(descriptor));
        EnsureBuiltInOwnership(descriptor.RequestId, descriptor.OwnerModGuid);

        lock (syncRoot)
        {
            if (planetData.TryGetValue(descriptor.RequestId, out var existing) &&
                !string.Equals(existing.OwnerModGuid, descriptor.OwnerModGuid, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Planet data request '{descriptor.RequestId}' belongs to '{existing.OwnerModGuid}', not '{descriptor.OwnerModGuid}'.");
            }

            planetData[descriptor.RequestId] = descriptor;
            IndexLegacyId(legacyPlanetData, descriptor.RequestId, descriptor.OwnerModGuid);
        }
    }

    /// <summary>
    /// 注册客户端缺失联机存档数据时的初始化回调。
    /// Registers a client initialization callback used when multiplayer save data is absent.
    /// </summary>
    /// <param name="descriptor">客户端存档描述。Client save descriptor.</param>
    internal void RegisterClientIntoOtherSave(MultiplayerClientSaveDescriptor descriptor)
    {
        if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid))
            throw new ArgumentException("Client save owner mod GUID cannot be empty.", nameof(descriptor));
        if (descriptor.IntoOtherSave == null)
            throw new ArgumentException("Client save initialization callback cannot be null.", nameof(descriptor));

        lock (syncRoot)
        {
            clientSaves[descriptor.OwnerModGuid] = descriptor;
        }
    }

    /// <summary>
    /// 把带发送方信息的 packet 派发给作者处理器。
    /// Dispatches a packet with sender information to the author handler.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="payload">packet 负载。Packet payload.</param>
    /// <param name="context">发送方上下文。Sender context.</param>
    /// <returns>找到声明时返回 true。Returns true when a declaration was found.</returns>
    internal bool DispatchPacket(string packetId, byte[] payload, MultiplayerPacketContext context)
    {
        if (!TryGetPacket(packetId, out var descriptor))
        {
            return false;
        }

        payload ??= Array.Empty<byte>();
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
    internal IReadOnlyCollection<MultiplayerPacketDescriptor> GetAll()
    {
        lock (syncRoot)
        {
            return packets.Values.ToArray();
        }
    }

    /// <summary>
    /// 尝试获取指定 packet 描述。
    /// Tries to get a packet descriptor by id.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="descriptor">返回的 packet 描述。Returned packet descriptor.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    internal bool TryGetPacket(string packetId, out MultiplayerPacketDescriptor descriptor)
    {
        descriptor = null!;
        if (string.IsNullOrWhiteSpace(packetId))
        {
            return false;
        }

        lock (syncRoot)
        {
            return packets.TryGetValue(packetId, out descriptor!) ||
                (legacyPackets.TryGetValue(packetId, out var key) && key != null && packets.TryGetValue(key, out descriptor!));
        }
    }

    /// <summary>
    /// 把带发送方信息的主机转发 packet 派发给作者处理器。
    /// Dispatches a host relay packet with sender information to the author handler.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="payload">packet 负载。Packet payload.</param>
    /// <param name="context">发送方上下文。Sender context.</param>
    /// <returns>找到声明时返回 true。Returns true when a declaration was found.</returns>
    internal bool DispatchHostRelay(string packetId, byte[] payload, MultiplayerPacketContext context)
    {
        if (!TryGetRelay(packetId, out var descriptor))
        {
            return false;
        }

        payload ??= Array.Empty<byte>();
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
    internal IReadOnlyCollection<MultiplayerRelayDescriptor> GetRelays()
    {
        lock (syncRoot)
        {
            return relays.Values.ToArray();
        }
    }

    /// <summary>
    /// 尝试获取指定主机转发描述。
    /// Tries to get a host relay descriptor by packet id.
    /// </summary>
    /// <param name="packetId">packet ID。Packet ID.</param>
    /// <param name="descriptor">返回的转发描述。Returned relay descriptor.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    internal bool TryGetRelay(string packetId, out MultiplayerRelayDescriptor descriptor)
    {
        descriptor = null!;
        if (string.IsNullOrWhiteSpace(packetId))
        {
            return false;
        }

        lock (syncRoot)
        {
            return relays.TryGetValue(packetId, out descriptor!) ||
                (legacyRelays.TryGetValue(packetId, out var key) && key != null && relays.TryGetValue(key, out descriptor!));
        }
    }

    /// <summary>
    /// 获取所有星球数据描述快照。
    /// Gets a snapshot of all planet data descriptors.
    /// </summary>
    /// <returns>星球数据描述集合。Planet data descriptor collection.</returns>
    internal IReadOnlyCollection<MultiplayerPlanetDataDescriptor> GetPlanetDataRequests()
    {
        lock (syncRoot)
        {
            return planetData.Values.ToArray();
        }
    }

    /// <summary>
    /// 尝试获取指定星球数据请求描述。
    /// Tries to get a planet data request descriptor by id.
    /// </summary>
    /// <param name="requestId">请求 ID。Request ID.</param>
    /// <param name="descriptor">返回的星球数据描述。Returned planet data descriptor.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    internal bool TryGetPlanetDataRequest(string requestId, out MultiplayerPlanetDataDescriptor descriptor)
    {
        descriptor = null!;
        if (string.IsNullOrWhiteSpace(requestId))
        {
            return false;
        }

        lock (syncRoot)
        {
            return planetData.TryGetValue(requestId, out descriptor!) ||
                (legacyPlanetData.TryGetValue(requestId, out var key) && key != null && planetData.TryGetValue(key, out descriptor!));
        }
    }

    /// <summary>
    /// 获取所有客户端存档初始化描述快照。
    /// Gets a snapshot of all client save initialization descriptors.
    /// </summary>
    /// <returns>客户端存档描述集合。Client save descriptor collection.</returns>
    internal IReadOnlyCollection<MultiplayerClientSaveDescriptor> GetClientSaveInitializers()
    {
        lock (syncRoot)
        {
            return clientSaves.Values.ToArray();
        }
    }

    /// <summary>
    /// 尝试获取指定客户端存档初始化描述。
    /// Tries to get a client save initialization descriptor by owner mod GUID.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="descriptor">返回的客户端存档描述。Returned client save descriptor.</param>
    /// <returns>找到时返回 true。Returns true when found.</returns>
    internal bool TryGetClientSaveInitializer(string ownerModGuid, out MultiplayerClientSaveDescriptor descriptor)
    {
        descriptor = null!;
        if (string.IsNullOrWhiteSpace(ownerModGuid))
        {
            return false;
        }

        lock (syncRoot)
        {
            return clientSaves.TryGetValue(ownerModGuid, out descriptor!);
        }
    }

    // A second owner permanently makes the old unqualified wire ID ambiguous for this registry.
    private static void IndexLegacyId(Dictionary<string, string?> aliases, string id, string owner)
    {
        if (!id.StartsWith(owner + ":", StringComparison.Ordinal)) return;
        string local = id.Substring(owner.Length + 1);
        if (local.IndexOf(':') >= 0 || local.StartsWith(BuiltInPacketPrefix, StringComparison.Ordinal)) return;
        aliases[local] = aliases.TryGetValue(local, out var existing) && existing != id ? null : id;
    }

    private static void EnsureBuiltInOwnership(string id, string ownerModGuid)
    {
        if (id.StartsWith(BuiltInPacketPrefix, StringComparison.Ordinal) &&
            !string.Equals(ownerModGuid, DSPCorePlugin.PluginGuid, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Packet id '{id}' is reserved for DSPCore built-in channels and cannot be registered by '{ownerModGuid}'.");
        }
    }
}
