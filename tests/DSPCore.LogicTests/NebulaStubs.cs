using System;
using System.Collections.Generic;

// 仅替代外部依赖。定向发送、角色判断和主机本地派发使用真实适配器代码。
namespace BepInEx.Logging
{
    internal sealed class ManualLogSource
    {
        internal int Warnings;
        public void LogWarning(string message) => Warnings++;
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
            Recipient = Array.FindAll(new Player[] { new() { Id = 3 }, new() { Id = 7 } }, condition) is [var player]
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
        public static ushort GetPlayerId(NebulaAPI.Networking.INebulaConnection connection) => connection?.PlayerId ?? 0;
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
