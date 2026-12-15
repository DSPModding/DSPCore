using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using NebulaAPI.Interfaces;
using NebulaAPI;

namespace DSPCore.NebulaAdapter;

/// <summary>
/// DSPCore 的 Nebula 适配器入口。
/// Nebula adapter entry point for DSPCore.
/// </summary>
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency(DSPCorePlugin.PluginGuid, BepInDependency.DependencyFlags.HardDependency)]
[BepInDependency(NebulaModAPI.API_GUID, BepInDependency.DependencyFlags.HardDependency)]
[BepInDependency(NebulaModAPI.NEBULA_MODID, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class DSPCoreNebulaAdapterPlugin : BaseUnityPlugin, IMultiplayerModWithSettings
{
    /// <summary>
    /// DSPCore Nebula 适配器的 BepInEx GUID。
    /// BepInEx GUID for the DSPCore Nebula adapter.
    /// </summary>
    public const string PluginGuid = "org.dspmodding.dspcore.nebula-adapter";

    /// <summary>
    /// DSPCore Nebula 适配器的 BepInEx 名称。
    /// BepInEx name for the DSPCore Nebula adapter.
    /// </summary>
    public const string PluginName = "DSPCore.NebulaAdapter";

    /// <summary>
    /// DSPCore Nebula 适配器版本。
    /// DSPCore Nebula adapter version.
    /// </summary>
    public const string PluginVersion = DspCore.Version;

    private static NebulaMultiplayerTransport? activeTransport;
    private static bool embeddedRegistered;
    private NebulaMultiplayerTransport? ownedTransport;

    /// <summary>返回含稳定身份协议和映射摘要的版本号。Returns the version with the identity protocol and mapping digest.</summary>
    public string Version => NebulaProtoIdHandshake.Version(DspCore.Version, ProtoIds.GetSnapshot());

    /// <summary>仅接受框架版本、协议和映射都一致的客户端。Accepts clients with matching framework versions, protocols and mappings.</summary>
    public bool CheckVersion(string hostVersion, string clientVersion) =>
        CheckVersionCore(Logger, Version, hostVersion, clientVersion);

    /// <summary>发送带长度前缀的完整身份快照。Sends the full length-prefixed identity snapshot.</summary>
    public void Export(BinaryWriter w) => NebulaProtoIdHandshake.Export(w, ProtoIds.GetSnapshot());

    /// <summary>校验主机映射并报告差异。Validates the host mapping and reports differences.</summary>
    public void Import(BinaryReader r) => ImportCore(Logger, r);

    /// <summary>供整合版 Nebula 在检测到 DSPCore 时按需激活内嵌桥接，避免重复注册。Activates the embedded bridge on demand when Nebula detects DSPCore without double registration.</summary>
    public static bool TryActivateEmbeddedBridge(ManualLogSource logger)
    {
        if (logger == null) throw new ArgumentNullException(nameof(logger));
        if (activeTransport != null) return false;

        var registerMethod = typeof(NebulaModAPI).GetMethod(
            "RegisterMultiplayerMod",
            BindingFlags.Public | BindingFlags.Static,
            null,
            new[] { typeof(string), typeof(IMultiplayerMod) },
            null);
        if (registerMethod == null)
        {
            logger.LogWarning("NebulaAPI does not expose RegisterMultiplayerMod; skipping embedded DSPCore bridge.");
            return false;
        }

        var bridge = new EmbeddedHandshakeMod(logger);
        var registered = registerMethod.Invoke(null, new object[] { PluginGuid, bridge }) is bool ok && ok;
        if (!registered)
        {
            logger.LogWarning("DSPCore Nebula handshake GUID is already registered; skipping embedded bridge.");
            return false;
        }

        embeddedRegistered = true;
        ActivateTransport(logger);
        logger.LogInfo("DSPCore embedded Nebula bridge is initialized.");
        return true;
    }

    private void Awake()
    {
        if (activeTransport != null)
        {
            Logger.LogInfo("DSPCore Nebula bridge is already active; standalone plugin skipped duplicate activation.");
            return;
        }

        ownedTransport = ActivateTransport(Logger);
        Logger.LogInfo("DSPCore Nebula adapter is initialized.");
    }

    private void OnDestroy()
    {
        if (ownedTransport == null || embeddedRegistered) return;
        DetachTransport(ownedTransport);
        ownedTransport = null;
    }

    private static NebulaMultiplayerTransport ActivateTransport(ManualLogSource logger)
    {
        NebulaModAPI.RegisterPackets(typeof(DSPCoreNebulaAdapterPlugin).Assembly);
        var transport = new NebulaMultiplayerTransport(logger);
        activeTransport = transport;
        Multiplayer.RegisterTransport(transport);
        NebulaModAPI.OnMultiplayerGameStarted += OnMultiplayerGameStarted;
        NebulaModAPI.OnMultiplayerGameEnded += OnMultiplayerGameEnded;
        NebulaModAPI.OnPlanetLoadRequest += Multiplayer.NotifyPlanetLoadRequest;
        NebulaModAPI.OnPlanetLoadFinished += Multiplayer.NotifyPlanetLoadFinished;
        NebulaModAPI.OnPlayerJoinedGame += OnPlayerJoinedGame;
        NebulaModAPI.OnPlayerLeftGame += OnPlayerLeftGame;
        return transport;
    }

    private static void DetachTransport(NebulaMultiplayerTransport transport)
    {
        NebulaModAPI.OnMultiplayerGameStarted -= OnMultiplayerGameStarted;
        NebulaModAPI.OnMultiplayerGameEnded -= OnMultiplayerGameEnded;
        NebulaModAPI.OnPlanetLoadRequest -= Multiplayer.NotifyPlanetLoadRequest;
        NebulaModAPI.OnPlanetLoadFinished -= Multiplayer.NotifyPlanetLoadFinished;
        NebulaModAPI.OnPlayerJoinedGame -= OnPlayerJoinedGame;
        NebulaModAPI.OnPlayerLeftGame -= OnPlayerLeftGame;
        Multiplayer.UnregisterTransport(transport);
        if (ReferenceEquals(activeTransport, transport)) activeTransport = null;
    }

    private static bool CheckVersionCore(ManualLogSource logger, string localVersion, string hostVersion, string clientVersion)
    {
        if (NebulaProtoIdHandshake.Matches(hostVersion, clientVersion, localVersion)) return true;
        logger.LogWarning($"联机握手失败，请核对版本、同步模组和 StableProtoIds.tsv。Join mismatch (host {hostVersion}, client {clientVersion}). Check versions, synced mods and StableProtoIds.tsv.");
        return false;
    }

    private static void ImportCore(ManualLogSource logger, BinaryReader r)
    {
        try { NebulaProtoIdHandshake.Import(r, ProtoIds.GetSnapshot()); }
        catch (Exception ex)
        {
            logger.LogError($"DSPCore 加入校验失败。Join validation failed. {ex.Message}");
            throw;
        }
    }

    private static void OnMultiplayerGameStarted()
    {
        Multiplayer.NotifySessionChanged(activeTransport?.Session ?? MultiplayerSessionState.Inactive);
    }

    private static void OnMultiplayerGameEnded()
    {
        Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
    }

    private static void OnPlayerLeftGame(NebulaAPI.GameState.IPlayerData data)
    {
        if (data == null || data.PlayerId == 0) return;
        Multiplayer.NotifySessionChanged(activeTransport?.Session ?? MultiplayerSessionState.Inactive);
        Multiplayer.NotifyPlayerLeft(data.PlayerId);
    }

    private static void OnPlayerJoinedGame(NebulaAPI.GameState.IPlayerData data)
    {
        if (data == null || data.PlayerId == 0)
        {
            return;
        }

        Multiplayer.NotifySessionChanged(activeTransport?.Session ?? MultiplayerSessionState.Inactive);
        Multiplayer.NotifyPlayerJoined(data.PlayerId);
    }

    private sealed class EmbeddedHandshakeMod(ManualLogSource logger) : IMultiplayerModWithSettings
    {
        public string Version => NebulaProtoIdHandshake.Version(DspCore.Version, ProtoIds.GetSnapshot());
        public bool CheckVersion(string hostVersion, string clientVersion) =>
            CheckVersionCore(logger, Version, hostVersion, clientVersion);
        public void Export(BinaryWriter w) => NebulaProtoIdHandshake.Export(w, ProtoIds.GetSnapshot());
        public void Import(BinaryReader r) => ImportCore(logger, r);
    }
}
