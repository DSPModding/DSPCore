using System;
using System.IO;

namespace DSPCore;

/// <summary>描述模组加入房间时的版本检查与设置交换。Describes version checks and settings exchanged when joining a game.</summary>
public sealed record ModSyncDescriptor(string ModGuid, string Version, Action<BinaryWriter>? ExportJoinState = null,
    Action<BinaryReader>? ImportJoinState = null, Func<string, string, bool>? CheckVersion = null);

public static partial class Multiplayer
{
    /// <summary>登记加入设置，版本检查依次接收主机和本机版本。Registers join settings with a host-version, local-version check.</summary>
    public static void RegisterModSync(string modGuid, string version, Action<BinaryWriter>? exportJoinState = null,
        Action<BinaryReader>? importJoinState = null, Func<string, string, bool>? checkVersion = null) =>
        RegisterModSync(new ModSyncDescriptor(modGuid, version, exportJoinState, importJoinState, checkVersion));

    /// <summary>按 GUID 登记或替换联机声明。Registers or replaces a sync declaration by GUID.</summary>
    public static void RegisterModSync(ModSyncDescriptor descriptor) => DspCore.Multiplayer.RegisterModSync(descriptor);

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
