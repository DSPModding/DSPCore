using System;
using System.IO;
using System.Reflection;
using BepInEx.Logging;
using NebulaAPI;
using NebulaAPI.Interfaces;

namespace DSPCore.NebulaAdapter;

/// <summary>
/// DSPCore 内置的条件懒加载 Nebula 适配器入口。
/// Conditional lazy-loaded Nebula adapter entry point bundled inside DSPCore.
/// </summary>
public sealed class DSPCoreNebulaAdapterPlugin
{
    /// <summary>
    /// DSPCore Nebula 适配器的握手与注册 GUID。
    /// Handshake and registration GUID for the DSPCore Nebula adapter.
    /// </summary>
    public const string PluginGuid = "org.dspmodding.dspcore.nebula-adapter";

    /// <summary>
    /// DSPCore Nebula 适配器名称。
    /// Name of the DSPCore Nebula adapter.
    /// </summary>
    public const string PluginName = "DSPCore.NebulaAdapter";

    /// <summary>
    /// DSPCore Nebula 适配器版本。
    /// Version of the DSPCore Nebula adapter.
    /// </summary>
    public const string PluginVersion = DspCore.Version;

    private static bool transitioning;
    // Nebula keeps TargetAssemblies for the lifetime of the process and has no packet unregister API.
    private static bool packetsRegistered;
    private static readonly System.Collections.Generic.Dictionary<ushort, NebulaAPI.GameState.IPlayerData> Joined = new();
    private static NebulaMultiplayerTransport? activeTransport;
    private static IMultiplayerModWithSettings? registeredHandshake;
    // MultiplayerSession captures the mod registry once. A registration made mid-room only affects future rooms.
    private static WeakReference? handshakeSession;

    /// <summary>
    /// 由 DSPCore 在检测到 NebulaAPI 后按需懒加载并激活传输层与握手校验。
    /// Lazily activates transport and handshake validation when DSPCore detects NebulaAPI.
    /// </summary>
    public static bool TryActivateBridge(ManualLogSource logger)
    {
        if (logger == null) throw new ArgumentNullException(nameof(logger));
        if (transitioning || activeTransport != null || MultiplayerRuntime.HasTransport) return false;
        transitioning = true;
        try
        {
            if (!ReleaseHandshake()) return false;
            TryRegisterHandshake(logger);
            if (!packetsRegistered)
            {
                NebulaModAPI.RegisterPackets(typeof(DSPCoreNebulaAdapterPlugin).Assembly);
                packetsRegistered = true;
            }
            if (MultiplayerRuntime.HasTransport)
            {
                ReleaseHandshake();
                return false;
            }
            NebulaPlayerRoster.Install();
            DeliverySnapshotBridge.Install();
            if (MultiplayerRuntime.HasTransport)
            {
                ReleaseBridge();
                return false;
            }
            ActivateTransport(logger);
            if (!ReferenceEquals(activeTransport, MultiplayerRuntime.Transport))
            {
                ReleaseBridge();
                return false;
            }
            logger.LogInfo("DSPCore Nebula bridge is initialized.");
            return true;
        }
        catch
        {
            ReleaseBridge();
            throw;
        }
        finally { transitioning = false; }
    }

    /// <summary>
    /// 卸载 DSPCore 懒加载的 Nebula 传输层与握手注册。
    /// Detaches the lazy-loaded Nebula transport and handshake registration.
    /// </summary>
    public static bool TryDeactivateBridge()
    {
        if (transitioning || (activeTransport == null && registeredHandshake == null)) return false;
        transitioning = true;
        try { ReleaseBridge(); }
        finally { transitioning = false; }
        return true;
    }

    private static bool ReleaseHandshake()
    {
        if (registeredHandshake == null) return true;
        try
        {
            TryUnregisterHandshake(registeredHandshake);
            registeredHandshake = null;
            return true;
        }
        catch (Exception ex)
        {
            // Keep the original registration for cleanup before a later activation.
            DspCore.Logger?.LogWarning($"Nebula handshake cleanup failed: {ex.GetBaseException().Message}");
            return false;
        }
    }

    private static void ReleaseBridge()
    {
        ReleaseHandshake();
        Joined.Clear();
        try { DeliverySnapshotBridge.Uninstall(); }
        catch (Exception ex) { DspCore.Logger?.LogWarning($"Nebula inventory cleanup failed: {ex.Message}"); }
        try { NebulaPlayerRoster.Uninstall(); }
        catch (Exception ex) { DspCore.Logger?.LogWarning($"Nebula routing cleanup failed: {ex.Message}"); }
        var transport = activeTransport;
        activeTransport = null;
        if (transport == null) return;
        try { DetachEvents(); }
        catch (Exception ex) { DspCore.Logger?.LogWarning($"Nebula event cleanup failed: {ex.Message}"); }
        finally { Multiplayer.UnregisterTransport(transport); }
    }

    /// <summary>
    /// 兼容旧调用名的桥接激活入口，转发至 <see cref="TryActivateBridge"/>。
    /// Compatibility alias forwarding to <see cref="TryActivateBridge"/>.
    /// </summary>
    public static bool TryActivateEmbeddedBridge(ManualLogSource logger) => TryActivateBridge(logger);

    private static void TryRegisterHandshake(ManualLogSource logger)
    {
        var registerMethod = typeof(NebulaModAPI).GetMethod(
            "RegisterMultiplayerMod",
            BindingFlags.Public | BindingFlags.Static,
            null,
            new[] { typeof(string), typeof(IMultiplayerMod) },
            null);
        if (registerMethod == null)
        {
            logger.LogInfo("NebulaAPI does not expose RegisterMultiplayerMod; DSPCore transport is active without runtime handshake registration.");
            return;
        }

        var bridge = new BridgeHandshakeMod(logger);
        var registered = registerMethod.Invoke(null, new object[] { PluginGuid, bridge }) is bool ok && ok;
        if (registered)
        {
            registeredHandshake = bridge;
        }
        else
        {
            logger.LogWarning("DSPCore Nebula handshake GUID is already registered; skipping duplicate handshake registration.");
        }
    }

    private static void TryUnregisterHandshake(IMultiplayerModWithSettings handshake)
    {
        var unregisterMethod = typeof(NebulaModAPI).GetMethod(
            "UnregisterMultiplayerMod",
            BindingFlags.Public | BindingFlags.Static,
            null,
            new[] { typeof(string), typeof(IMultiplayerMod) },
            null);
        unregisterMethod?.Invoke(null, new object[] { PluginGuid, handshake });
    }

    private static void ActivateTransport(ManualLogSource logger)
    {
        var transport = new NebulaMultiplayerTransport(logger, NebulaModAPI.IsMultiplayerActive
            ? ReferenceEquals(handshakeSession?.Target, NebulaModAPI.MultiplayerSession)
            : registeredHandshake != null);
        activeTransport = transport;
        Multiplayer.RegisterTransport(transport);
        NebulaModAPI.OnMultiplayerGameStarted += OnMultiplayerGameStarted;
        NebulaModAPI.OnMultiplayerGameEnded += OnMultiplayerGameEnded;
        NebulaModAPI.OnPlanetLoadRequest += Multiplayer.NotifyPlanetLoadRequest;
        NebulaModAPI.OnPlanetLoadFinished += Multiplayer.NotifyPlanetLoadFinished;
        NebulaModAPI.OnPlayerJoinedGame += OnPlayerJoinedGame;
        NebulaModAPI.OnPlayerLeftGame += OnPlayerLeftGame;
        // A late activation may have missed the native join notification.
        if (Multiplayer.IsHost && NebulaPlayerRoster.Players is { } roster)
            foreach (var pair in roster.Connected)
                if (pair.Value?.Data is { } data) OnPlayerJoinedGame(data);
    }

    private static void DetachEvents()
    {
        NebulaModAPI.OnMultiplayerGameStarted -= OnMultiplayerGameStarted;
        NebulaModAPI.OnMultiplayerGameEnded -= OnMultiplayerGameEnded;
        NebulaModAPI.OnPlanetLoadRequest -= Multiplayer.NotifyPlanetLoadRequest;
        NebulaModAPI.OnPlanetLoadFinished -= Multiplayer.NotifyPlanetLoadFinished;
        NebulaModAPI.OnPlayerJoinedGame -= OnPlayerJoinedGame;
        NebulaModAPI.OnPlayerLeftGame -= OnPlayerLeftGame;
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
        if (activeTransport == null || !ReferenceEquals(activeTransport, MultiplayerRuntime.Transport)) return;
        activeTransport.SupportsJoinSync = registeredHandshake != null;
        handshakeSession = registeredHandshake == null ? null : new WeakReference(NebulaModAPI.MultiplayerSession);
        Multiplayer.NotifySessionChanged(activeTransport.Session);
    }

    private static void OnMultiplayerGameEnded()
    {
        handshakeSession = null;
        Joined.Clear();
        activeTransport?.ClearEarlyPackets();
        if (activeTransport == null || !ReferenceEquals(activeTransport, MultiplayerRuntime.Transport)) return;
        Multiplayer.NotifySessionChanged(MultiplayerSessionState.Inactive);
    }

    private static void OnPlayerLeftGame(NebulaAPI.GameState.IPlayerData data)
    {
        var transport = activeTransport;
        if (transport == null || !ReferenceEquals(transport, MultiplayerRuntime.Transport) || data == null ||
            !Joined.TryGetValue(data.PlayerId, out var previous) || !ReferenceEquals(previous, data)) return;
        Joined.Remove(data.PlayerId);
        Multiplayer.NotifySessionChanged(transport.Session);
        if (ReferenceEquals(transport, MultiplayerRuntime.Transport) && !Joined.ContainsKey(data.PlayerId))
            Multiplayer.NotifyPlayerLeft(data.PlayerId);
    }

    private static void OnPlayerJoinedGame(NebulaAPI.GameState.IPlayerData data)
    {
        var transport = activeTransport;
        if (transport == null || !ReferenceEquals(transport, MultiplayerRuntime.Transport) || data == null ||
            data.PlayerId == 0 || !Multiplayer.IsHost || data.PlayerId == Multiplayer.LocalPlayerId ||
            Joined.TryGetValue(data.PlayerId, out var previous) && ReferenceEquals(previous, data)) return;
        var players = NebulaPlayerRoster.Players;
        if (players == null) return;
        foreach (var pair in players.Connected)
        {
            if (pair.Key?.IsAlive != true || !ReferenceEquals(pair.Value?.Data, data)) continue;
            Joined[data.PlayerId] = data;
            Multiplayer.NotifySessionChanged(transport.Session);
            if (ReferenceEquals(transport, MultiplayerRuntime.Transport) && Multiplayer.IsHost &&
                Joined.TryGetValue(data.PlayerId, out var current) && ReferenceEquals(current, data))
                Multiplayer.NotifyPlayerJoined(data.PlayerId);
            return;
        }
    }

    private sealed class BridgeHandshakeMod(ManualLogSource logger) : IMultiplayerModWithSettings
    {
        public string Version => NebulaProtoIdHandshake.Version(DspCore.Version + "-inv1-r2", ProtoIds.GetSnapshot());
        public bool CheckVersion(string hostVersion, string clientVersion) =>
            CheckVersionCore(logger, Version, hostVersion, clientVersion);
        public void Export(BinaryWriter w) => NebulaProtoIdHandshake.Export(w, ProtoIds.GetSnapshot());
        public void Import(BinaryReader r) => ImportCore(logger, r);
    }
}
