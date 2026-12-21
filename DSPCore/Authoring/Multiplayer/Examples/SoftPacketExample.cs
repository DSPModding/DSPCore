using System;
using DSPCore;

namespace ExampleMod;

// 主机广播模式，并向刚加入的玩家发送当前值。
// The host broadcasts mode changes and sends the current mode to each joining player.
internal sealed class SoftPacketExample : IDisposable
{
    private readonly PacketSender modePacket;
    private readonly IDisposable joined;
    private int mode;

    public SoftPacketExample(ModContext mod)
    {
        modePacket = mod.RegisterPacket("factory-mode.v1", (payload, sender) =>
        {
            if (!Multiplayer.IsClient || !sender.SenderIsHost || sender.IsLocalEcho || payload.Length != sizeof(int)) return;
            Multiplayer.Read(payload, reader => mode = reader.ReadInt32());
        });
        joined = mod.OnPlayerJoined(playerId =>
        {
            if (Multiplayer.IsHost) modePacket.SendToPlayer(playerId, writer => writer.Write(mode));
        });
    }

    public void SetMode(int value)
    {
        if (Multiplayer.IsClient) return;
        mode = value;
        if (Multiplayer.IsHost) modePacket.Send(writer => writer.Write(mode));
    }

    public void Dispose() => joined.Dispose();
}
