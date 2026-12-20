using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NebulaAPI;
using NebulaAPI.DataStructures;
using NebulaAPI.GameState;

namespace DSPCore.NebulaAdapter;

// Keep the receipt inside Nebula's length-prefixed mecha blob. Its outer packet and server file stay unchanged.
internal static class DeliverySnapshotBridge
{
    private static readonly Harmony Patches = new(DSPCoreNebulaAdapterPlugin.PluginGuid + ".inventory");
    private static Action<INetworkProvider, Player>? send;

    internal static bool Ready => send != null &&
        NebulaModAPI.MultiplayerSession is { IsGameLoaded: true, LocalPlayer.IsInitialDataReceived: true };

    internal static void Install()
    {
        if (send != null) return;
        var mecha = Type.GetType("NebulaModel.DataStructures.MechaData, NebulaModel", false);
        if (mecha == null) return; // NebulaAPI can be present without the multiplayer plugin.
        var packet = mecha.Assembly.GetType("NebulaModel.Packets.Players.PlayerMechaData", true);
        var factory = AccessTools.Method(typeof(DeliverySnapshotBridge), nameof(CreateSender)).MakeGenericMethod(packet);
        var sender = (Action<INetworkProvider, Player>)factory.Invoke(null, null);
        try
        {
            foreach (string name in new[] { "Serialize", "Deserialize" })
            {
                var method = AccessTools.DeclaredMethod(mecha, name) ?? throw new MissingMethodException(mecha.FullName, name);
                Patches.Patch(method, transpiler: new HarmonyMethod(typeof(DeliverySnapshotBridge), nameof(AppendReceipts)));
            }
            send = sender;
        }
        catch
        {
            Patches.UnpatchSelf();
            throw;
        }
    }

    internal static void Uninstall()
    {
        if (send == null) return;
        send = null;
        Patches.UnpatchSelf();
    }

    private static Action<INetworkProvider, Player> CreateSender<T>() where T : class, new()
    {
        var ctor = typeof(T).GetConstructor(new[] { typeof(Player) }) ?? throw new MissingMethodException(typeof(T).FullName, ".ctor(Player)");
        return (network, player) => network.SendPacket((T)ctor.Invoke(new object[] { player }));
    }

    internal static void Send()
    {
        if (Ready) send!(NebulaModAPI.MultiplayerSession.Network, GameMain.mainPlayer);
    }

    private static IEnumerable<CodeInstruction> AppendReceipts(IEnumerable<CodeInstruction> instructions, MethodBase original)
    {
        bool writing = original.Name == "Serialize";
        var code = instructions.ToList();
        var stream = writing ? typeof(BinaryWriter) : typeof(BinaryReader);
        var end = AccessTools.Method(typeof(ConstructionModuleComponent),
            writing ? nameof(ConstructionModuleComponent.Export) : nameof(ConstructionModuleComponent.Import), new[] { stream });
        int i = code.FindIndex(c => c.Calls(end));
        if (i < 1 || !code[i - 1].IsLdloc() || code.FindIndex(i + 1, c => c.Calls(end)) >= 0)
            throw new InvalidOperationException("Unknown Nebula mecha layout in " + original.Name);
        code.InsertRange(i + 1, new[]
        {
            new CodeInstruction(code[i - 1].opcode, code[i - 1].operand),
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Callvirt, AccessTools.PropertyGetter(typeof(IMechaData), nameof(IMechaData.Inventory))),
            new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(DeliveryReceipts), writing ? nameof(DeliveryReceipts.Write) : nameof(DeliveryReceipts.Read)))
        });
        return code;
    }
}
