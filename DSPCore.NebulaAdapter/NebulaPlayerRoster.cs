using System;
using System.Linq.Expressions;
using System.Reflection;
using HarmonyLib;
using NebulaAPI;
using NebulaAPI.DataStructures;
using NebulaAPI.Networking;

namespace DSPCore.NebulaAdapter;

internal static class NebulaPlayerRoster
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, Func<object, ConcurrentPlayerCollection?>> Accessors = new();
    private static readonly Harmony RouterPatches = new(DSPCoreNebulaAdapterPlugin.PluginGuid + ".routing");
    private static FieldInfo? serverConnection;
    private static Func<object, byte[]>? planetBody;
    private static Func<object, byte[]>? starBody;
    private static ulong? envelopeHeader;
    private static bool installed;

    internal static bool ClientWorldReady => NebulaModAPI.MultiplayerSession is
        { IsGameLoaded: true, LocalPlayer.IsInitialDataReceived: true, LocalPlayer.Data.PlayerId: > 0 };

    internal static ConcurrentPlayerCollection? Players
    {
        get
        {
            var network = NebulaModAPI.MultiplayerSession?.Network;
            return network == null ? null : Accessors.GetOrAdd(network.GetType(), CreateAccessor)(network);
        }
    }

    internal static bool TryGetSender(INebulaConnection connection, bool isHost, out ushort playerId)
    {
        playerId = 0;
        var network = NebulaModAPI.MultiplayerSession?.Network;
        if (!installed || network == null || connection?.IsAlive != true) return false;
        if (!isHost)
        {
            // Client has no server-side player collection. Its private upstream is the same object passed to EnqueuePacketForProcessing.
            return serverConnection?.DeclaringType?.IsInstanceOfType(network) == true &&
                ReferenceEquals(serverConnection.GetValue(network), connection);
        }
        if (connection.ConnectionStatus != EConnectionStatus.Connected) return false;
        var player = Players?.Get(connection);
        // Nebula equality compares endpoints, which can be reused on reconnect.
        if (player == null || !ReferenceEquals(player.Connection, connection)) return false;
        playerId = player.Data?.PlayerId ?? 0;
        return playerId != 0 && player.Id == playerId;
    }

    internal static void Install()
    {
        if (installed) return;
        var client = Type.GetType("NebulaNetwork.Client, NebulaNetwork", false);
        if (client == null) return; // The optional API may be installed alone.
        serverConnection = client.GetField("serverConnection", BindingFlags.Instance | BindingFlags.NonPublic);
        if (serverConnection == null || !typeof(INebulaConnection).IsAssignableFrom(serverConnection.FieldType))
            throw new MissingFieldException(client.FullName, "serverConnection");
        try
        {
            planetBody = GuardRouter(client.Assembly, "Planet", nameof(AllowPlanet));
            starBody = GuardRouter(client.Assembly, "Star", nameof(AllowStar));
            installed = true;
        }
        catch
        {
            RouterPatches.UnpatchSelf();
            throw;
        }
    }

    internal static void Uninstall()
    {
        if (!installed) return;
        installed = false;
        RouterPatches.UnpatchSelf();
        envelopeHeader = null;
    }

    // Native area routers re-enqueue their contents under the upstream connection. DSPCore envelopes must use our own relay.
    private static Func<object, byte[]> GuardRouter(Assembly assembly, string area, string prefix)
    {
        var processor = assembly.GetType($"NebulaNetwork.PacketProcessors.Routers.{area}BroadcastProcessor", true);
        var method = AccessTools.DeclaredMethod(processor, "ProcessPacket") ?? throw new MissingMethodException(processor.FullName, "ProcessPacket");
        var packet = method.GetParameters()[0].ParameterType;
        var argument = Expression.Parameter(typeof(object));
        var getter = Expression.Lambda<Func<object, byte[]>>(
            Expression.Property(Expression.Convert(argument, packet), "PacketObject"), argument).Compile();
        RouterPatches.Patch(method, prefix: new HarmonyMethod(typeof(NebulaPlayerRoster), prefix));
        return getter;
    }

    private static bool AllowPlanet(object __0) => AllowNativeBody(planetBody!(__0));
    private static bool AllowStar(object __0) => AllowNativeBody(starBody!(__0));

    private static bool AllowNativeBody(byte[] body)
    {
        if (body == null || body.Length < sizeof(ulong)) return false;
        if (!envelopeHeader.HasValue)
        {
            var processor = NebulaModAPI.MultiplayerSession.Network.PacketProcessor;
            // NetPacketProcessor.ReadPacket dispatches exactly one packet by its first UInt64. Ask Nebula for our header.
            lock (processor) envelopeHeader = BitConverter.ToUInt64(processor.Write(new DSPCoreEnvelopePacket()), 0);
        }
        return BitConverter.ToUInt64(body, 0) != envelopeHeader.Value;
    }

    private static Func<object, ConcurrentPlayerCollection?> CreateAccessor(Type networkType)
    {
        var property = networkType.GetProperty("Players", BindingFlags.Instance | BindingFlags.Public);
        if (property == null || !typeof(ConcurrentPlayerCollection).IsAssignableFrom(property.PropertyType))
            return _ => null;
        var network = Expression.Parameter(typeof(object));
        return Expression.Lambda<Func<object, ConcurrentPlayerCollection?>>(
            Expression.Property(Expression.Convert(network, networkType), property), network).Compile();
    }
}
