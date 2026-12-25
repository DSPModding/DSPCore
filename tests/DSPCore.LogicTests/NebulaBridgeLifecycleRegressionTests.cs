using System;
using System.Reflection;
using System.Collections.Generic;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using DSPCore.NebulaAdapter;
using NebulaAPI;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private const BindingFlags NebulaBridgeLoaderFields = BindingFlags.Static | BindingFlags.NonPublic;
    private const BindingFlags NebulaBridgePluginFields = BindingFlags.Static | BindingFlags.NonPublic;

    private static void NebulaBridgePluginLifecycleRegression()
    {
        var logger = new ManualLogSource();
        ResetNebulaBridgePluginState();
        ResetNebulaModApiStub();
        var previousSession = NebulaModAPI.MultiplayerSession;
        var mod = DspCore.Bind("bridge.consumer", ModKind.Standard);
        var events = new List<string>();
        using var start = mod.OnPlanetLoadRequest(id => events.Add("loading " + id));
        using var finish = mod.OnPlanetLoadFinished(id => events.Add("ready " + id));
        using var join = mod.OnPlayerJoined(id => events.Add($"join {id} on {Multiplayer.LocalPlayerId}"));
        using var leave = mod.OnPlayerLeft(id => events.Add($"leave {id} on {Multiplayer.LocalPlayerId}"));
        void PlayRoom(ushort hostId)
        {
            events.Clear();
            NebulaModAPI.MultiplayerSession = new Session { IsServer = true, LocalPlayer = new NebulaAPI.Player { Id = hostId, IsHost = true } };
            NebulaModAPI.OnMultiplayerGameStarted?.Invoke();
            True(Multiplayer.IsHost && Multiplayer.LocalPlayerId == hostId, "room start publishes current host");
            NebulaModAPI.OnPlayerJoinedGame?.Invoke(new PlayerData { PlayerId = 0 });
            var guest = new PlayerData { PlayerId = 7 };
            NebulaPlayerRoster.Players = new NebulaPlayerRoster.Roster();
            NebulaPlayerRoster.Players.Connected[7] = new NebulaAPI.Player { Data = guest };
            NebulaModAPI.OnPlayerJoinedGame?.Invoke(guest);
            NebulaModAPI.OnPlanetLoadRequest?.Invoke(101);
            NebulaModAPI.OnPlanetLoadFinished?.Invoke(101);
            NebulaPlayerRoster.Players.Connected.Remove(7);
            NebulaModAPI.OnPlayerLeftGame?.Invoke(guest);
            NebulaPlayerRoster.Players = null;
            NebulaModAPI.OnMultiplayerGameEnded?.Invoke();
            NebulaModAPI.MultiplayerSession = null!;
            False(Multiplayer.IsMultiplayerActive, "game end releases session before bridge deactivation");
            SequenceEqual(new[] { $"join 7 on {hostId}", "loading 101", "ready 101", $"leave 7 on {hostId}" }, events,
                "each room transition reaches subscribers once despite activation retries");
        }
        var previous = MultiplayerRuntime.Transport;
        if (previous != null) Multiplayer.UnregisterTransport(previous);
        try
        {
            NebulaModAPI.RegisterPacketsHandler = _ => throw new InvalidOperationException("packets failed");
            Reject<InvalidOperationException>(() => DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger));
            False(NebulaModAPI.RegisteredMods.ContainsKey(DSPCoreNebulaAdapterPlugin.PluginGuid), "failed packet registration releases the handshake");
            False(MultiplayerRuntime.HasTransport, "failed packet registration leaves no transport");
            True(NebulaBridgePluginEventsDetached(), "failed packet registration leaves no callbacks");
            NebulaModAPI.RegisterPacketsHandler = null;
            True(DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger), "bridge activates");
            True(MultiplayerRuntime.Transport is NebulaMultiplayerTransport, "bridge transport is registered");
            True(NebulaModAPI.RegisteredMods.ContainsKey(DSPCoreNebulaAdapterPlugin.PluginGuid), "handshake is registered");
            True(NebulaBridgePluginEventsAttached(), "bridge events are attached");

            False(DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger), "duplicate activation is rejected");
            Equal(2, NebulaModAPI.RegisterModCalls, "duplicate activation does not re-register the handshake");
            Equal(2, NebulaModAPI.RegisterPacketsCalls, "duplicate activation does not re-register packets");

            PlayRoom(1);
            True(DSPCoreNebulaAdapterPlugin.TryDeactivateBridge(), "bridge deactivates");
            False(MultiplayerRuntime.HasTransport, "deactivation unregisters the transport");
            False(NebulaModAPI.RegisteredMods.ContainsKey(DSPCoreNebulaAdapterPlugin.PluginGuid), "deactivation unregisters the handshake");
            True(NebulaBridgePluginEventsDetached(), "deactivation detaches bridge events");
            False(DSPCoreNebulaAdapterPlugin.TryDeactivateBridge(), "repeated deactivation is a no-op");

            // Nebula retains the packet assembly across deactivation. Fail the next installation step.
            DeliverySnapshotBridge.InstallHandler = () => throw new InvalidOperationException("snapshot installation failed");
            Reject<InvalidOperationException>(() => DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger));
            False(NebulaModAPI.RegisteredMods.ContainsKey(DSPCoreNebulaAdapterPlugin.PluginGuid), "failed activation rolls back the handshake");
            False(MultiplayerRuntime.HasTransport, "failed activation leaves no transport");
            True(NebulaBridgePluginEventsDetached(), "failed activation leaves no event handlers");
            DeliverySnapshotBridge.InstallHandler = null;
            True(DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger), "bridge retries after activation failure");
            True(MultiplayerRuntime.HasTransport && NebulaModAPI.RegisteredMods.ContainsKey(DSPCoreNebulaAdapterPlugin.PluginGuid),
                "retry registers transport and handshake");

            PlayRoom(2);
            // A failing handshake unregister must not keep the transport attached or lock reactivation.
            NebulaModAPI.ThrowOnUnregister = true;
            True(DSPCoreNebulaAdapterPlugin.TryDeactivateBridge(), "deactivation completes when handshake unregister throws");
            False(MultiplayerRuntime.HasTransport, "transport detaches despite handshake unregister failure");
            True(NebulaBridgePluginEventsDetached(), "events detach despite handshake unregister failure");
            NebulaModAPI.ThrowOnUnregister = false;
            True(DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger), "bridge reactivates after failed handshake unregister");
            True(MultiplayerRuntime.HasTransport, "reactivation registers transport after failed handshake unregister");
            PlayRoom(3);
            True(DSPCoreNebulaAdapterPlugin.TryDeactivateBridge(), "reactivated bridge deactivates");
            Equal(0, NebulaModAPI.RegisteredMods.Count, "eventual cleanup removes the previously stuck handshake");

            // Rollback cleanup also tolerates a failing handshake unregister and preserves the original exception.
            NebulaModAPI.ThrowOnUnregister = true;
            var failure = new InvalidOperationException("snapshot installation failed again");
            bool originalFailure = false;
            DeliverySnapshotBridge.InstallHandler = () => throw failure;
            try { DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger); }
            catch (InvalidOperationException ex) when (ReferenceEquals(ex, failure)) { originalFailure = true; }
            True(originalFailure, "unregister failure preserves the original activation exception");
            False(MultiplayerRuntime.HasTransport, "rollback after unregister failure leaves no transport");
            True(NebulaBridgePluginEventsDetached(), "rollback after unregister failure leaves no events");
            NebulaModAPI.ThrowOnUnregister = false;
            DeliverySnapshotBridge.InstallHandler = null;
            True(DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger), "retry succeeds once the unregister failure clears");
            True(DSPCoreNebulaAdapterPlugin.TryDeactivateBridge(), "cleanup after retry");
            Equal(0, NebulaModAPI.RegisteredMods.Count, "failed rollback does not leak a handshake after retry");

            var replacement = new NebulaBridgeProbeTransport();
            DeliverySnapshotBridge.InstallHandler = () =>
            {
                False(DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger), "nested activation is ignored");
                Multiplayer.RegisterTransport(replacement);
            };
            False(DSPCoreNebulaAdapterPlugin.TryActivateBridge(logger), "another transport took ownership");
            True(ReferenceEquals(MultiplayerRuntime.Transport, replacement), "bridge preserves the replacement");
            Equal(0, NebulaModAPI.RegisteredMods.Count, "declined bridge releases its own handshake");
            True(NebulaBridgePluginEventsDetached(), "declined bridge leaves no callbacks");
            Equal(2, NebulaModAPI.RegisterPacketsCalls, "one failed attempt and exactly one successful process-wide packet registration");
        }
        finally
        {
            NebulaModAPI.ThrowOnUnregister = false;
            NebulaModAPI.RegisterPacketsHandler = null;
            DeliverySnapshotBridge.InstallHandler = null;
            try { DSPCoreNebulaAdapterPlugin.TryDeactivateBridge(); } catch { }
            var current = MultiplayerRuntime.Transport;
            if (current != null) Multiplayer.UnregisterTransport(current);
            ResetNebulaBridgePluginState();
            ResetNebulaModApiStub();
            NebulaModAPI.MultiplayerSession = previousSession;
        }
    }

    private static void NebulaBridgeLoaderRetryRegression()
    {
        var logger = new ManualLogSource();
        var previous = MultiplayerRuntime.Transport;
        if (previous != null) Multiplayer.UnregisterTransport(previous);
        bool hadNebula = Chainloader.PluginInfos.ContainsKey(NebulaBridgeLoader.NebulaApiGuid);
        if (!hadNebula) Chainloader.PluginInfos[NebulaBridgeLoader.NebulaApiGuid] = new BepInEx.PluginInfo();
        NebulaBridgeLoaderProbe.Reset();
        SetNebulaBridgeLoaderState(typeof(NebulaBridgeLoaderProbe), activated: true);
        try
        {
            // Deactivation keeps the loaded entry type so reactivation reuses it instead of loading another assembly.
            NebulaBridgeLoader.TryDeactivate();
            Equal(1, NebulaBridgeLoaderProbe.Deactivations, "deactivation invokes the loaded bridge");
            True(NebulaBridgeLoaderLoadedEntryType == typeof(NebulaBridgeLoaderProbe), "deactivation retains the loaded bridge type");
            False(NebulaBridgeLoaderActivated, "deactivation clears the active flag");

            var existingCustom = new NebulaBridgeProbeTransport();
            Multiplayer.RegisterTransport(existingCustom);
            False(NebulaBridgeLoader.TryActivate(logger), "existing custom transport blocks activation");
            False(NebulaBridgeLoaderActivated, "existing custom transport does not mark the bridge active");
            Equal(0, NebulaBridgeLoaderProbe.Activations, "existing custom transport skips bridge activation");
            Multiplayer.UnregisterTransport(existingCustom);

            True(NebulaBridgeLoader.TryActivate(logger), "reactivation reuses the loaded bridge type");
            Equal(1, NebulaBridgeLoaderProbe.Activations, "reactivation invokes the cached bridge type");
            True(NebulaBridgeLoaderActivated, "successful activation marks the bridge active");
            False(NebulaBridgeLoader.TryActivate(logger), "active bridge is not activated twice");
            Equal(1, NebulaBridgeLoaderProbe.Activations, "active bridge activation is idempotent");

            NebulaBridgeLoader.TryDeactivate();
            Equal(2, NebulaBridgeLoaderProbe.Deactivations, "second deactivation invokes the bridge");

            // A failed activation must remain retryable on the cached type.
            NebulaBridgeLoaderProbe.Activate = () => throw new InvalidOperationException("bridge activation failed");
            False(NebulaBridgeLoader.TryActivate(logger), "failed activation returns false");
            False(NebulaBridgeLoaderActivated, "failed activation does not mark the bridge active");
            Equal(2, NebulaBridgeLoaderProbe.Activations, "failed activation reached the cached bridge type");
            NebulaBridgeLoaderProbe.Activate = () => true;
            True(NebulaBridgeLoader.TryActivate(logger), "retry after failure reuses the cached bridge type");
            Equal(3, NebulaBridgeLoaderProbe.Activations, "retry invokes the cached bridge type");
            NebulaBridgeLoader.TryDeactivate();
            Equal(3, NebulaBridgeLoaderProbe.Deactivations, "deactivation after retry invokes the bridge");

            // A custom transport registered during activation must not make the loader claim bridge ownership.
            var custom = new NebulaBridgeProbeTransport();
            NebulaBridgeLoaderProbe.Activate = () =>
            {
                Multiplayer.RegisterTransport(custom);
                return false;
            };
            False(NebulaBridgeLoader.TryActivate(logger), "declined activation with a custom transport returns false");
            False(NebulaBridgeLoaderActivated, "custom transport registration does not mark the bridge active");
            NebulaBridgeLoader.TryDeactivate();
            Equal(3, NebulaBridgeLoaderProbe.Deactivations, "declined activation gives the loader no cleanup rights");
            True(ReferenceEquals(custom, MultiplayerRuntime.Transport), "custom transport stays registered through loader shutdown");
            Multiplayer.UnregisterTransport(custom);
            NebulaBridgeLoaderProbe.Activate = () => true;
            True(NebulaBridgeLoader.TryActivate(logger), "loader activates once the custom transport is gone");
            Equal(5, NebulaBridgeLoaderProbe.Activations, "activation after the custom transport invokes the bridge again");
            NebulaBridgeLoader.TryDeactivate();
            Equal(4, NebulaBridgeLoaderProbe.Deactivations, "final deactivation invokes the bridge");
        }
        finally
        {
            NebulaBridgeLoaderProbe.Reset();
            var current = MultiplayerRuntime.Transport;
            if (current != null) Multiplayer.UnregisterTransport(current);
            try { NebulaBridgeLoader.TryDeactivate(); } catch { }
            SetNebulaBridgeLoaderState(null, activated: false);
            if (!hadNebula) Chainloader.PluginInfos.Remove(NebulaBridgeLoader.NebulaApiGuid);
            MultiplayerRuntime.RefreshNebulaAvailability();
        }
    }

    private static bool NebulaBridgePluginEventsAttached() =>
        NebulaModAPI.OnMultiplayerGameStarted != null
        && NebulaModAPI.OnMultiplayerGameEnded != null
        && NebulaModAPI.OnPlanetLoadRequest != null
        && NebulaModAPI.OnPlanetLoadFinished != null
        && NebulaModAPI.OnPlayerJoinedGame != null
        && NebulaModAPI.OnPlayerLeftGame != null;

    private static bool NebulaBridgePluginEventsDetached() =>
        NebulaModAPI.OnMultiplayerGameStarted == null
        && NebulaModAPI.OnMultiplayerGameEnded == null
        && NebulaModAPI.OnPlanetLoadRequest == null
        && NebulaModAPI.OnPlanetLoadFinished == null
        && NebulaModAPI.OnPlayerJoinedGame == null
        && NebulaModAPI.OnPlayerLeftGame == null;

    private static void ResetNebulaBridgePluginState()
    {
        var type = typeof(DSPCoreNebulaAdapterPlugin);
        type.GetField("activeTransport", NebulaBridgePluginFields)!.SetValue(null, null);
        type.GetField("registeredHandshake", NebulaBridgePluginFields)!.SetValue(null, null);
    }

    private static void ResetNebulaModApiStub()
    {
        DeliverySnapshotBridge.InstallHandler = null;
        NebulaModAPI.RegisteredMods.Clear();
        NebulaModAPI.RegisterPacketsHandler = null;
        NebulaModAPI.ThrowOnUnregister = false;
        NebulaModAPI.RegisterModCalls = 0;
        NebulaModAPI.UnregisterModCalls = 0;
        typeof(DSPCoreNebulaAdapterPlugin).GetField("packetsRegistered", NebulaBridgePluginFields)!.SetValue(null, false);
        NebulaModAPI.RegisterPacketsCalls = 0;
        NebulaModAPI.OnMultiplayerGameStarted = null;
        NebulaModAPI.OnMultiplayerGameEnded = null;
        NebulaModAPI.OnPlanetLoadRequest = null;
        NebulaModAPI.OnPlanetLoadFinished = null;
        NebulaModAPI.OnPlayerJoinedGame = null;
        NebulaModAPI.OnPlayerLeftGame = null;
    }

    private static void SetNebulaBridgeLoaderState(Type? entryType, bool activated)
    {
        var type = typeof(NebulaBridgeLoader);
        type.GetField("loadedAssembly", NebulaBridgeLoaderFields)!.SetValue(null, null);
        type.GetField("loadedEntryType", NebulaBridgeLoaderFields)!.SetValue(null, entryType);
        type.GetField("activated", NebulaBridgeLoaderFields)!.SetValue(null, activated);
        type.GetField("missingLogged", NebulaBridgeLoaderFields)!.SetValue(null, false);
    }

    private static bool NebulaBridgeLoaderActivated =>
        (bool)typeof(NebulaBridgeLoader).GetField("activated", NebulaBridgeLoaderFields)!.GetValue(null)!;

    private static Type? NebulaBridgeLoaderLoadedEntryType =>
        (Type?)typeof(NebulaBridgeLoader).GetField("loadedEntryType", NebulaBridgeLoaderFields)!.GetValue(null);
}

internal sealed class NebulaBridgeLoaderProbe
{
    internal static int Activations;
    internal static int Deactivations;
    internal static Func<bool> Activate = () => true;

    public static bool TryActivateBridge(ManualLogSource logger)
    {
        Activations++;
        return Activate();
    }

    public static void TryDeactivateBridge() => Deactivations++;

    internal static void Reset()
    {
        Activations = 0;
        Deactivations = 0;
        Activate = () => true;
    }
}

internal sealed class NebulaBridgeProbeTransport : IMultiplayerSessionTransport
{
    public MultiplayerSessionState Session { get; set; } = MultiplayerSessionState.Inactive;
    public bool IsHandlingRemoteRequest => false;
    public ushort RemoteRequestAuthor => 0;
    public bool SendPacket(string packetId, byte[] payload, MultiplayerSendTarget target, int targetId) => true;
    public bool SendHostRelay(string packetId, byte[] payload) => true;
    public bool RequestPlanetData(string requestId, int planetId) => true;
    public bool SendPacketToPlayer(string packetId, byte[] payload, ushort playerId) => true;
    public bool SendPacketToOthers(string packetId, byte[] payload, ushort excludedPlayerId) => true;
}
