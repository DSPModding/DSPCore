using System;
using System.Collections.Generic;
using System.IO;
using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途 / Purpose:
// - 在绑定模组后，用 mod.* 声明 packet、host relay、planet data、入房设置与自动同步。
//   Declares packet, host relay, planet data, join settings, and auto-sync on the bound mod.
// - 运行时用静态 Multiplayer 查询角色、发送数据与订阅事件；退订时释放返回的句柄。
//   Uses static Multiplayer at runtime for role queries, sends, and event subscriptions; dispose handles to unsubscribe.
internal static class SoftPacketExample
{
    private static int mode;
    private static int loadingPlanetId;
    private static ushort lastJoinedPlayerId;
    private static readonly Dictionary<int, int> Levels = new();
    private static IDisposable? planetLoadRequestSubscription;
    private static IDisposable? planetLoadFinishedSubscription;
    private static IDisposable? playerJoinedSubscription;

    private static readonly SnapshotPublisher Changes = new(
        writer => writer.Write(mode),
        body => Multiplayer.SendPacket("com.example.sync-mode", body));

    public static void Register(ModContext mod)
    {
        mod.RegisterModSync("1.0.0",
            writer => writer.Write(mode),
            reader => mode = reader.ReadInt32());

        mod.RegisterPacket("com.example.sync-mode", static (payload, context) =>
        {
            if (Multiplayer.IsClient && context.SenderIsHost && payload.Length == sizeof(int))
                mode = BitConverter.ToInt32(payload, 0);
        });

        mod.RegisterHostRelay("com.example.sync-mode", static (payload, context) =>
        {
            if (context.SenderIsHost)
                Multiplayer.Read(payload, reader => mode = reader.ReadInt32());
        });

        mod.RegisterPlanetData(
            "com.example.planet-state",
            exportPlanetData: static id => Multiplayer.Write(writer =>
                writer.Write(Levels.TryGetValue(id, out var value) ? value : 0)),
            importPlanetData: static (id, payload) => Multiplayer.Read(payload,
                reader => Levels[id] = reader.ReadInt32()),
            autoSyncOnPlanetLoad: true);

        mod.RegisterClientIntoOtherSave(static () => { });

        var modeChannel = mod.RegisterAutoSync(
            "mode",
            writer => writer.Write(mode),
            reader => mode = reader.ReadInt32(),
            minIntervalSeconds: 0.25f);
        var syncedMode = mod.SyncValue("synced-mode", 0, minIntervalSeconds: 0.25f);
        mod.RegisterHostCommand("apply-mode", _ => mode++, modeChannel);

        planetLoadRequestSubscription = Multiplayer.OnPlanetLoadRequest(planetId =>
            loadingPlanetId = planetId);
        planetLoadFinishedSubscription = Multiplayer.OnPlanetLoadFinished(planetId =>
        {
            if (loadingPlanetId == planetId) loadingPlanetId = 0;
            Changes.Invalidate();
        });
        playerJoinedSubscription = Multiplayer.OnPlayerJoined(playerId =>
            lastJoinedPlayerId = playerId);
    }

    public static void PublishMode()
    {
        if (Multiplayer.IsHost) Changes.Publish();
    }

    public static void SendAndQuery(ushort playerId, int planetId)
    {
        if (!Multiplayer.HasTransport) return;

        Multiplayer.SendPacket(
            "com.example.sync-mode",
            Multiplayer.Write(writer => writer.Write(mode)),
            MultiplayerSendTarget.Host);
        Multiplayer.SendHostRelay(
            "com.example.sync-mode",
            Multiplayer.Write(writer => writer.Write(mode)));
        Multiplayer.RequestPlanetData("com.example.planet-state", planetId);

        if (Multiplayer.TryGetPlayerState(playerId, out var state))
            Multiplayer.RequestPlanetData("com.example.planet-state", state.PlanetId);
    }

    public static void Unregister()
    {
        planetLoadRequestSubscription?.Dispose();
        planetLoadRequestSubscription = null;
        planetLoadFinishedSubscription?.Dispose();
        planetLoadFinishedSubscription = null;
        playerJoinedSubscription?.Dispose();
        playerJoinedSubscription = null;
    }
}
