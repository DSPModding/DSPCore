using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

// 仅替代外部依赖。定向发送、角色判断和主机本地派发使用真实适配器代码。
namespace BepInEx.Logging
{
    public sealed class ManualLogSource
    {
        internal int Warnings;
        internal int Infos;
        internal int Errors;
        public void LogWarning(string message) => Warnings++;
        public void LogInfo(string message) => Infos++;
        public void LogError(string message) => Errors++;
    }
}

namespace DSPCore.NebulaAdapter
{
    internal static class DeliverySnapshotBridge
    {
        internal static bool Ready => true;
        internal static void Send() { }
        internal static Action? InstallHandler;
        internal static void Install() => InstallHandler?.Invoke();
        internal static void Uninstall() { }
    }
}

namespace NebulaAPI.DataStructures
{
    internal readonly record struct Double3(double x, double y, double z);
    internal readonly record struct Float3(float x, float y, float z);

    internal interface IMechaData
    {
        StorageComponent? Inventory { get; set; }
        DeliveryPackage? DeliveryPackage { get; set; }
        long SandCount { get; set; }
    }

    internal sealed class MechaDataStub : IMechaData
    {
        public StorageComponent? Inventory { get; set; }
        public DeliveryPackage? DeliveryPackage { get; set; }
        public long SandCount { get; set; }
    }
}

namespace NebulaAPI
{
    internal static class NebulaModAPI
    {
        public static bool IsMultiplayerActive => MultiplayerSession != null;
        public static Session MultiplayerSession = null!;
        public static readonly Dictionary<string, Interfaces.IMultiplayerMod> RegisteredMods = new();
        public static int RegisterModCalls;
        public static int UnregisterModCalls;
        public static int RegisterPacketsCalls;
        public static Action<Assembly>? RegisterPacketsHandler;
        public static bool ThrowOnUnregister;
        public static Action? OnMultiplayerGameStarted;
        public static Action? OnMultiplayerGameEnded;
        public static Action<int>? OnPlanetLoadRequest;
        public static Action<int>? OnPlanetLoadFinished;
        public static Action<GameState.IPlayerData>? OnPlayerJoinedGame;
        public static Action<GameState.IPlayerData>? OnPlayerLeftGame;

        public static void RegisterPackets(Assembly assembly)
        {
            RegisterPacketsCalls++;
            RegisterPacketsHandler?.Invoke(assembly);
        }

        public static bool RegisterMultiplayerMod(string guid, Interfaces.IMultiplayerMod mod)
        {
            RegisterModCalls++;
            if (RegisteredMods.ContainsKey(guid)) return false;
            RegisteredMods[guid] = mod;
            return true;
        }

        public static bool UnregisterMultiplayerMod(string guid, Interfaces.IMultiplayerMod mod)
        {
            UnregisterModCalls++;
            if (ThrowOnUnregister) throw new InvalidOperationException("stub handshake unregister failure");
            return RegisteredMods.TryGetValue(guid, out var existing) && ReferenceEquals(existing, mod) && RegisteredMods.Remove(guid);
        }
    }

    internal sealed class Session
    {
        public bool IsServer;
        public Player LocalPlayer = new();
        public GameState.INetworkProvider Network = new();
        public FactoryState Factories = new();
    }

    internal sealed class PlayerData : GameState.IPlayerData
    {
        public string Username { get; set; } = string.Empty;
        public ushort PlayerId { get; set; }
        public int LocalPlanetId { get; set; }
        public int LocalStarId { get; set; }
        public DataStructures.Double3 UPosition { get; set; }
        public DataStructures.Float3 LocalPlanetPosition { get; set; }
        public DataStructures.IMechaData? Mecha { get; set; }
    }

    internal sealed class Player
    {
        public PlayerData? Data { get; set; }
        public ushort Id
        {
            get => Data!.PlayerId;
            set => Data = new PlayerData { PlayerId = value };
        }
        public bool IsHost;
        public bool IsClient => !IsHost;
    }

    internal sealed class FactoryState
    {
        public RequestFlag IsIncomingRequest { get; } = new();
        public sealed class RequestFlag { public bool Value { get; set; } }
        public int PacketAuthor { get; set; }
    }
}

namespace NebulaAPI.GameState
{
    internal interface IPlayerData
    {
        string Username { get; set; }
        ushort PlayerId { get; set; }
        int LocalPlanetId { get; set; }
        int LocalStarId { get; set; }
        DataStructures.Double3 UPosition { get; set; }
        DataStructures.Float3 LocalPlanetPosition { get; set; }
        DataStructures.IMechaData? Mecha { get; set; }
    }

    internal sealed class INetworkProvider
    {
        public int MatchingCalls;
        public int Broadcasts;
        public ushort Recipient;
        public object? LastPacket;
        public object? LastMatchingPacket;
        public void SendToMatching(object packet, Predicate<Player> condition)
        {
            MatchingCalls++;
            LastMatchingPacket = packet;
            if (!NebulaModAPI.MultiplayerSession.IsServer) throw new NotImplementedException();
            Recipient = Array.FindAll(System.Linq.Enumerable.ToArray(DSPCore.NebulaAdapter.NebulaPlayerRoster.Players!.Connected.Values), condition) is [var player]
                ? player.Id : throw new InvalidOperationException("Expected a single recipient");
        }
        public void SendPacket(object packet) { Broadcasts++; LastPacket = packet; }
        public void SendPacketToLocalPlanet(object packet) => throw new NotSupportedException();
        public void SendPacketToLocalStar(object packet) => throw new NotSupportedException();
        public void SendPacketToPlanet(object packet, int id) => throw new NotSupportedException();
        public void SendPacketToStar(object packet, int id) => throw new NotSupportedException();
    }
}

namespace DSPCore.NebulaAdapter
{
    internal static class NebulaPlayerRoster
    {
        internal static bool ClientWorldReady = true;
        internal static void Install() { }
        internal static void Uninstall() { }
        internal static bool TryGetSender(NebulaAPI.Networking.INebulaConnection connection, bool host, out ushort id)
        {
            id = host ? connection.PlayerId : (ushort)0;
            return host ? Players?.Connected.ContainsKey(id) == true : connection.PlayerId == 1;
        }
        public static Roster? Players { get; set; }
        internal sealed record ConnectionKey(int Id, bool IsAlive = true)
        {
            public static implicit operator ConnectionKey(int id) => new(id, true);
        }

        internal sealed class Roster
        {
            public Dictionary<ConnectionKey, NebulaAPI.Player> Connected { get; } = new();
        }
    }

    public sealed record DSPCoreEnvelopePacket(DSPCoreEnvelopeKind Kind, string Id, byte[] Payload, int PlanetId = 0);
}

namespace NebulaAPI.Interfaces
{
    internal interface IMultiplayerMod
    {
        string Version { get; }
        bool CheckVersion(string hostVersion, string clientVersion);
        void Export(BinaryWriter writer);
        void Import(BinaryReader reader);
    }

    internal interface IMultiplayerModWithSettings : IMultiplayerMod
    {
    }
}
