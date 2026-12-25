using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
namespace DSPCore;

internal interface IClientIdentityProvider
{
    ushort LocalPlayerId { get; }
}

internal static class MultiplayerRuntime
{
    internal interface IJoinTransport
    {
        bool SupportsJoinSync { get; }
        void FlushReadyPackets();
    }

    // 普通发送和定向发送共用同一引用，替换适配器时避免分别保存两份状态。
    private static volatile IMultiplayerTransport? transport;

    internal static IMultiplayerTransport? Transport => transport;

    internal static IMultiplayerSessionTransport? SessionTransport => transport as IMultiplayerSessionTransport;

    internal static bool IsNebulaAvailable { get; private set; }

    internal static bool HasTransport => transport != null;

    internal static void Initialize()
    {
        RefreshNebulaAvailability();
        MultiplayerInventoryRuntime.Initialize();
        MultiplayerPragmaticRuntime.Initialize();
    }

    internal static void RefreshNebulaAvailability()
    {
        IsNebulaAvailable = transport != null
            || Chainloader.PluginInfos.Keys.Any(key => key.Contains("nebula") || key.Contains("Nebula"));
    }

    internal static void Update()
    {
        // Nebula announces the session before the handshake assigns the client's player ID.
        var state = Multiplayer.Session;
        if (state is { IsActive: true, IsClient: true, LocalPlayerId: 0 } && transport is IClientIdentityProvider provider)
        {
            ushort id = provider.LocalPlayerId;
            if (id != 0 && ReferenceEquals(state, Multiplayer.Session) && ReferenceEquals(provider, transport))
                Multiplayer.NotifySessionChanged(state with { LocalPlayerId = id });
        }
        if (transport is IJoinTransport bridge) bridge.FlushReadyPackets();
        MultiplayerInventoryRuntime.Update();
        MultiplayerPragmaticRuntime.Update();
    }

    internal static void RegisterTransport(IMultiplayerTransport newTransport)
    {
        if (newTransport == null) throw new ArgumentNullException(nameof(newTransport));
        transport = newTransport;
        RefreshNebulaAvailability();
        DspCore.Logger?.LogInfo($"DSPCore multiplayer transport registered: {newTransport.GetType().FullName}");
    }

    internal static bool UnregisterTransport(IMultiplayerTransport oldTransport)
    {
        if (oldTransport == null) return false;
        if (ReferenceEquals(System.Threading.Interlocked.CompareExchange(ref transport, null, oldTransport), oldTransport))
        {
            RefreshNebulaAvailability();
            DspCore.Logger?.LogInfo($"DSPCore multiplayer transport unregistered: {oldTransport.GetType().FullName}");
            return true;
        }
        return false;
    }

    internal static bool SendPacket(string packetId, byte[] payload, MultiplayerSendTarget target, int targetId)
    {
        return transport?.SendPacket(packetId, payload ?? System.Array.Empty<byte>(), target, targetId) == true;
    }

    internal static bool SendHostRelay(string packetId, byte[] payload)
    {
        return transport?.SendHostRelay(packetId, payload ?? System.Array.Empty<byte>()) == true;
    }

    internal static bool RequestPlanetData(string requestId, int planetId)
    {
        return transport?.RequestPlanetData(requestId, planetId) == true;
    }

    internal static void ApplyClientIntoOtherSave()
    {
        foreach (var descriptor in DspCore.Multiplayer.GetClientSaveInitializers())
        {
            try
            {
                descriptor.IntoOtherSave();
            }
            catch (System.Exception ex)
            {
                DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            }
        }
    }

    internal static bool DispatchPacket(string packetId, byte[] payload) =>
        DspCore.Multiplayer.DispatchPacket(packetId, payload, MultiplayerPacketContext.Local);

    internal static bool DispatchHostRelay(string packetId, byte[] payload) =>
        DspCore.Multiplayer.DispatchHostRelay(packetId, payload, MultiplayerPacketContext.Local);

    internal static bool TryExportPlanetData(string requestId, int planetId, out byte[] payload)
    {
        payload = System.Array.Empty<byte>();
        if (!DspCore.Multiplayer.TryGetPlanetDataRequest(requestId, out var descriptor))
        {
            return false;
        }

        try
        {
            payload = descriptor.ExportPlanetData(planetId) ?? System.Array.Empty<byte>();
            return true;
        }
        catch (System.Exception ex)
        {
            DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            DspCore.Logger?.LogError($"{descriptor.OwnerModGuid} multiplayer planet data {requestId} export failed: {ex}");
            return false;
        }
    }

    private static readonly Dictionary<int, Dictionary<string, byte[]>> Loading = new();
    private static readonly Dictionary<string, byte[]> PendingJoinStates = new(System.StringComparer.Ordinal);
    private static readonly HashSet<string> SupersededJoinStates = new(System.StringComparer.Ordinal);
    private static readonly HashSet<string> ClientSkipIntoOtherSaveMods = new(System.StringComparer.Ordinal);

    internal static void ClearPlanetLoads()
    {
        lock (Loading) Loading.Clear();
    }

    private static volatile int joinEpoch;
    internal static int JoinEpoch => joinEpoch;

    internal static void CommitJoinStates(int epoch, List<(ModSyncDescriptor Mod, int Start, int Length)> imports, byte[] frame)
    {
        lock (PendingJoinStates)
        {
            if (epoch != joinEpoch) throw new System.IO.InvalidDataException("Session ended during join import.");
            foreach (var entry in imports)
            {
                if (entry.Mod.ImportWhenWorldReady != null)
                {
                    var deferred = new byte[entry.Length];
                    Buffer.BlockCopy(frame, entry.Start, deferred, 0, entry.Length);
                    QueueJoinState(entry.Mod.ModGuid, deferred);
                }
                else if (entry.Mod.ImportJoinState != null)
                    MarkClientJoinStateImported(entry.Mod.ModGuid, entry.Mod.SkipIntoOtherSaveOnClient);
            }
        }
    }

    internal static void ClearJoinStates()
    {
        lock (PendingJoinStates)
        {
            joinEpoch++;
            PendingJoinStates.Clear();
            SupersededJoinStates.Clear();
            ClientSkipIntoOtherSaveMods.Clear();
        }
    }

    internal static void MarkClientJoinStateImported(string modGuid, bool skipIntoOtherSave)
    {
        if (!skipIntoOtherSave || string.IsNullOrWhiteSpace(modGuid)) return;
        lock (PendingJoinStates)
        {
            ClientSkipIntoOtherSaveMods.Add(modGuid);
        }
    }

    internal static bool ShouldSkipIntoOtherSaveOnClient(string modGuid)
    {
        if (string.IsNullOrWhiteSpace(modGuid)) return false;
        lock (PendingJoinStates)
        {
            return ClientSkipIntoOtherSaveMods.Remove(modGuid);
        }
    }

    internal static void QueueJoinState(string modGuid, byte[] payload)
    {
        if (string.IsNullOrWhiteSpace(modGuid)) return;
        lock (PendingJoinStates)
        {
            if (SupersededJoinStates.Contains(modGuid)) return;
            PendingJoinStates[modGuid] = payload ?? System.Array.Empty<byte>();
            ClientSkipIntoOtherSaveMods.Remove(modGuid);
        }
    }

    internal static void MarkJoinStateSuperseded(string modGuid)
    {
        if (string.IsNullOrWhiteSpace(modGuid)) return;
        lock (PendingJoinStates)
        {
            PendingJoinStates.Remove(modGuid);
            SupersededJoinStates.Add(modGuid);
        }
    }

    internal static void FlushPendingJoinStates()
    {
        KeyValuePair<string, byte[]>[] snapshot;
        lock (PendingJoinStates)
        {
            SupersededJoinStates.Clear();
            if (PendingJoinStates.Count == 0) return;
            snapshot = PendingJoinStates.ToArray();
            PendingJoinStates.Clear();
        }

        var syncs = DspCore.Multiplayer.GetModSyncs().ToDictionary(mod => mod.ModGuid, System.StringComparer.Ordinal);
        foreach (var pair in snapshot)
        {
            if (!Multiplayer.IsClient) break;
            lock (PendingJoinStates)
            {
                if (SupersededJoinStates.Contains(pair.Key)) continue;
            }
            if (!syncs.TryGetValue(pair.Key, out var descriptor) || descriptor.ImportWhenWorldReady == null)
            {
                continue;
            }

            try
            {
                Multiplayer.Read(pair.Value, descriptor.ImportWhenWorldReady);
            }
            catch (System.Exception ex)
            {
                DspCore.Errors.ReportException(descriptor.ModGuid, ex);
                DspCore.Logger?.LogError($"{descriptor.ModGuid} deferred multiplayer join import failed: {ex}");
            }
        }

        lock (PendingJoinStates)
        {
            SupersededJoinStates.Clear();
        }
    }

    internal static void BeginPlanetLoad(int planetId)
    {
        if (!Multiplayer.IsClient) return;
        lock (Loading)
        {
            if (!Loading.ContainsKey(planetId)) Loading[planetId] = new Dictionary<string, byte[]>(System.StringComparer.Ordinal);
        }
        foreach (var descriptor in DspCore.Multiplayer.GetPlanetDataRequests())
        {
            if (!descriptor.AutoSyncOnPlanetLoad) continue;
            try { RequestPlanetData(descriptor.RequestId, planetId); }
            catch (System.Exception ex) { DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex); }
        }
    }

    internal static void FinishPlanetLoad(int planetId)
    {
        Dictionary<string, byte[]> pending;
        lock (Loading)
        {
            if (!Loading.TryGetValue(planetId, out pending!)) return;
            Loading.Remove(planetId);
        }
        foreach (var pair in pending)
            if (DspCore.Multiplayer.TryGetPlanetDataRequest(pair.Key, out var descriptor))
                ApplyPlanetData(descriptor, planetId, pair.Value);
    }

    internal static bool ImportPlanetData(string requestId, int planetId, byte[] payload)
    {
        if (!DspCore.Multiplayer.TryGetPlanetDataRequest(requestId, out var descriptor))
        {
            return false;
        }

        if (descriptor.AutoSyncOnPlanetLoad && Multiplayer.IsClient)
        {
            lock (Loading)
            {
                if (Loading.TryGetValue(planetId, out var pending))
                {
                    // Nebula allocates the factory before deserializing its pools.
                    pending[descriptor.RequestId] = payload;
                    return true;
                }
            }
        }
        return ApplyPlanetData(descriptor, planetId, payload);
    }

    private static bool ApplyPlanetData(MultiplayerPlanetDataDescriptor descriptor, int planetId, byte[] payload)
    {
        try
        {
            descriptor.ImportPlanetData(planetId, payload);
            return true;
        }
        catch (System.Exception ex)
        {
            DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            DspCore.Logger?.LogError($"{descriptor.OwnerModGuid} multiplayer planet data {descriptor.RequestId} import failed: {ex}");
            return true;
        }
    }
}
