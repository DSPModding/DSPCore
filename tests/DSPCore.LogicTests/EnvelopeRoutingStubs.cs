using System;

namespace BepInEx.Logging
{
    internal static class Logger
    {
        public static ManualLogSource CreateLogSource(string sourceName) => new();
    }
}

namespace NebulaAPI.Networking
{
    public interface INebulaConnection
    {
        ushort PlayerId { get; }

        void SendPacket(object packet);
    }
}

namespace NebulaAPI.Packets
{
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public sealed class RegisterPacketProcessorAttribute : Attribute
    {
    }

    public abstract class BasePacketProcessor<T>
    {
        // Nebula's processor role comes from the Nebula session, not DSPCore's published session state.
        protected bool IsHost => NebulaModAPI.MultiplayerSession?.LocalPlayer?.IsHost == true;

        public abstract void ProcessPacket(T packet, NebulaAPI.Networking.INebulaConnection conn);
    }
}
