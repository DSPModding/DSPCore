using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - RegisterPacket / RegisterHostRelay / RegisterPlanetData 声明联机软边界。
// - RegisterClientIntoOtherSave 声明客户端缺失联机存档数据时的初始化回调。
// - 独立联机适配器通过 snapshot 或 TryGet... 读取声明，再用 Dispatch... 消费数据。
//
// Usage:
// - Register soft multiplayer declarations once during startup.
// - Keep packet and request ids stable across versions.
// - Pass the bound ModContext to Register. The adapter looks up the target mod by GUID.
internal static class SoftPacketExample
{
    private static int mode;
    private static readonly SnapshotPublisher Changes = new(
        w => w.Write(mode), body => Multiplayer.SendPacket("com.example.sync-mode", body));

    public static void PublishMode()
    {
        if (Multiplayer.IsHost) Changes.Publish();
    }
    private static readonly System.Collections.Generic.Dictionary<int, int> Levels = new();

    public static void Register(ModContext mod)
    {
        mod.RegisterModSync("1.0.0",
            writer => writer.Write(mode), reader => mode = reader.ReadInt32());
        mod.RegisterPacket(
            packetId: "com.example.sync-mode",
            handler: static (payload, context) =>
            {
                if (Multiplayer.IsClient && context.SenderIsHost && payload.Length == sizeof(int))
                    mode = System.BitConverter.ToInt32(payload, 0);
            });

        mod.RegisterHostRelay(
            packetId: "com.example.sync-mode",
            handleOnHost: static (payload, context) =>
            {
                if (context.SenderIsHost) Multiplayer.Read(payload, reader => mode = reader.ReadInt32());
            });

        mod.RegisterPlanetData(
            requestId: "com.example.planet-state",
            exportPlanetData: static id => Multiplayer.Write(w => w.Write(Levels.TryGetValue(id, out var value) ? value : 0)),
            importPlanetData: static (id, payload) => Multiplayer.Read(payload, r => Levels[id] = r.ReadInt32()),
            autoSyncOnPlanetLoad: true);

        mod.RegisterClientIntoOtherSave(
            intoOtherSave: static () =>
            {
            });
    }

    public static void AdapterRead(string targetModGuid)
    {
        MultiplayerBridgeSnapshot snapshot = Multiplayer.GetAdapterSnapshot();
        foreach (MultiplayerPacketDescriptor packet in snapshot.Packets)
        {
            string packetId = packet.PacketId;
        }

        if (Multiplayer.TryGetPlanetDataRequest("com.example.planet-state", out var request))
        {
            string requestId = request.RequestId;
        }

        if (Multiplayer.TryGetClientSaveInitializer(targetModGuid, out var initializer))
        {
            string ownerModGuid = initializer.OwnerModGuid;
        }
    }

    public static void AdapterConsume(byte[] payload)
    {
        Multiplayer.DispatchPacket("com.example.sync-mode", payload);
        Multiplayer.DispatchHostRelay("com.example.sync-mode", payload);

        if (Multiplayer.TryExportPlanetData("com.example.planet-state", planetId: 1, out var planetPayload))
        {
            Multiplayer.ImportPlanetData("com.example.planet-state", planetId: 1, planetPayload);
        }

        Multiplayer.ApplyClientIntoOtherSaveInitializers();
    }
}
