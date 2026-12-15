using System;
using System.IO;
using BepInEx;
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

    private NebulaMultiplayerTransport? transport;

    /// <summary>返回含稳定身份协议和映射摘要的版本号。Returns the version with the identity protocol and mapping digest.</summary>
    public string Version => NebulaProtoIdHandshake.Version(DspCore.Version, ProtoIds.GetSnapshot());

    /// <summary>仅接受框架版本、协议和映射都一致的客户端。Accepts clients with matching framework versions, protocols and mappings.</summary>
    public bool CheckVersion(string hostVersion, string clientVersion)
    {
        if (NebulaProtoIdHandshake.Matches(hostVersion, clientVersion, Version)) return true;
        Logger.LogWarning($"联机握手失败，请核对版本、同步模组和 StableProtoIds.tsv。Join mismatch (host {hostVersion}, client {clientVersion}). Check versions, synced mods and StableProtoIds.tsv.");
        return false;
    }

    /// <summary>发送带长度前缀的完整身份快照。Sends the full length-prefixed identity snapshot.</summary>
    public void Export(BinaryWriter w) => NebulaProtoIdHandshake.Export(w, ProtoIds.GetSnapshot());

    /// <summary>校验主机映射并报告差异。Validates the host mapping and reports differences.</summary>
    public void Import(BinaryReader r)
    {
        try { NebulaProtoIdHandshake.Import(r, ProtoIds.GetSnapshot()); }
        catch (Exception ex)
        {
            Logger.LogError($"DSPCore 加入校验失败。Join validation failed. {ex.Message}");
            throw;
        }
    }

    private void Awake()
    {
        NebulaModAPI.RegisterPackets(typeof(DSPCoreNebulaAdapterPlugin).Assembly);
        transport = new NebulaMultiplayerTransport(Logger);
        Multiplayer.RegisterTransport(transport);
        NebulaModAPI.OnMultiplayerGameStarted += OnMultiplayerGameStarted;
        NebulaModAPI.OnMultiplayerGameEnded += OnMultiplayerGameEnded;
        NebulaModAPI.OnPlanetLoadRequest += Multiplayer.NotifyPlanetLoadRequest;
        NebulaModAPI.OnPlanetLoadFinished += Multiplayer.NotifyPlanetLoadFinished;
        NebulaModAPI.OnPlayerJoinedGame += OnPlayerJoinedGame;
        NebulaModAPI.OnPlayerLeftGame += OnPlayerLeftGame;
        Logger.LogInfo("DSPCore Nebula adapter is initialized.");
    }

    private void OnDestroy()
    {
        NebulaModAPI.OnMultiplayerGameStarted -= OnMultiplayerGameStarted;
        NebulaModAPI.OnMultiplayerGameEnded -= OnMultiplayerGameEnded;
        NebulaModAPI.OnPlanetLoadRequest -= Multiplayer.NotifyPlanetLoadRequest;
        NebulaModAPI.OnPlanetLoadFinished -= Multiplayer.NotifyPlanetLoadFinished;
        NebulaModAPI.OnPlayerJoinedGame -= OnPlayerJoinedGame;
        NebulaModAPI.OnPlayerLeftGame -= OnPlayerLeftGame;
        if (transport != null)
        {
            Multiplayer.UnregisterTransport(transport);
            transport = null;
        }
    }

    private void OnMultiplayerGameStarted()
    {
        Multiplayer.NotifySessionChanged(transport?.Session ?? MultiplayerSessionState.Inactive);
    }

    private void OnMultiplayerGameEnded()
    {
        Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
    }

    private void OnPlayerLeftGame(NebulaAPI.GameState.IPlayerData data)
    {
        if (data == null || data.PlayerId == 0) return;
        Multiplayer.NotifySessionChanged(transport?.Session ?? MultiplayerSessionState.Inactive);
        Multiplayer.NotifyPlayerLeft(data.PlayerId);
    }

    private void OnPlayerJoinedGame(NebulaAPI.GameState.IPlayerData data)
    {
        if (data == null || data.PlayerId == 0)
        {
            return;
        }

        Multiplayer.NotifySessionChanged(transport?.Session ?? MultiplayerSessionState.Inactive);
        Multiplayer.NotifyPlayerJoined(data.PlayerId);
    }
}
