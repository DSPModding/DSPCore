using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;

namespace DSPCore;

internal static class MultiplayerRuntime
{
    // 普通发送和定向发送共用同一引用，替换适配器时避免分别保存两份状态。
    private static volatile IMultiplayerTransport? transport;

    internal static IMultiplayerSessionTransport? SessionTransport => transport as IMultiplayerSessionTransport;

    public static bool IsNebulaAvailable { get; private set; }

    public static bool HasTransport => transport != null;

    public static void Initialize()
    {
        IsNebulaAvailable = Chainloader.PluginInfos.Keys.Any(key => key.Contains("nebula") || key.Contains("Nebula"));
    }

    public static void RegisterTransport(IMultiplayerTransport newTransport)
    {
        transport = newTransport;
        DspCore.Logger?.LogInfo($"DSPCore multiplayer transport registered: {newTransport.GetType().FullName}");
    }

    public static bool UnregisterTransport(IMultiplayerTransport oldTransport)
    {
        if (ReferenceEquals(System.Threading.Interlocked.CompareExchange(ref transport, null, oldTransport), oldTransport))
        {
            DspCore.Logger?.LogInfo($"DSPCore multiplayer transport unregistered: {oldTransport.GetType().FullName}");
            return true;
        }
        return false;
    }

    public static bool SendPacket(string packetId, byte[] payload, MultiplayerSendTarget target, int targetId)
    {
        return transport?.SendPacket(packetId, payload ?? System.Array.Empty<byte>(), target, targetId) == true;
    }

    public static bool SendHostRelay(string packetId, byte[] payload)
    {
        return transport?.SendHostRelay(packetId, payload ?? System.Array.Empty<byte>()) == true;
    }

    public static bool RequestPlanetData(string requestId, int planetId)
    {
        return transport?.RequestPlanetData(requestId, planetId) == true;
    }

    public static void ApplyClientIntoOtherSave()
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

    public static bool DispatchPacket(string packetId, byte[] payload) =>
        DspCore.Multiplayer.DispatchPacket(packetId, payload, MultiplayerPacketContext.Local);

    public static bool DispatchHostRelay(string packetId, byte[] payload) =>
        DspCore.Multiplayer.DispatchHostRelay(packetId, payload, MultiplayerPacketContext.Local);

    public static bool TryExportPlanetData(string requestId, int planetId, out byte[] payload)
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

    internal static void ClearPlanetLoads()
    {
        lock (Loading) Loading.Clear();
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

    public static bool ImportPlanetData(string requestId, int planetId, byte[] payload)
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
                    if (GameMain.data?.galaxy?.PlanetById(planetId)?.factory == null)
                    {
                        pending[requestId] = payload;
                        return true;
                    }
                    pending.Remove(requestId);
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
