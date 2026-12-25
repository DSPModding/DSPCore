using System;
using System.Collections.Generic;
using System.IO;

namespace DSPCore;

internal sealed class MegaStructureSync : IOptionalSaveHandler
{
    private const string Id = "DSPCore.MegaStructures";
    private const string Relay = Id + ".request";
    private const string State = Id + ".state";
    private const int MaxDeferredStates = 1024;
    private static Dictionary<int, string>? pending;
    private static readonly Queue<byte[]> deferredStates = new();
    private static bool deferredOverflowed;
    private static GameData? drainingWorld;
    private static bool clientSnapshotReady = true;
    private static ushort? clientSessionOwner;
    private static IMultiplayerTransport? clientTransport;
    private static bool applyingSnapshot;
    private static int resetGeneration;
    internal static string? LastRejectionReason { get; private set; }
    private static int rejectionVersion, rejectedTarget, rejectedGenerator;
    private static byte rejectedKind;

    internal static bool ReadRejection(ref int seen, byte kind, int target, int generator, out string? reason)
    {
        reason = null;
        if (seen == rejectionVersion) return false;
        seen = rejectionVersion;
        if (kind != rejectedKind || target != rejectedTarget || (kind == 1 && rejectedGenerator != 0 && generator != rejectedGenerator)) return false;
        reason = LastRejectionReason;
        return reason != null;
    }

    internal static void Initialize()
    {
        var network = DspCore.Multiplayer;
        if (network.TryGetPacket(State, out _)) return;
        DspCore.Saves.Register(Id, new MegaStructureSync());
        network.RegisterModSync(new ModSyncDescriptor(Id, "1", WriteTable, Join));
        network.RegisterRelay(new MultiplayerRelayDescriptor(Relay, Id,
            bytes => OnRequest(bytes, MultiplayerPacketContext.Local), OnRequest));
        network.RegisterPacket(new MultiplayerPacketDescriptor(State, Id,
            bytes => OnState(bytes, MultiplayerPacketContext.Local), OnState));
        network.RegisterPlanetData(new MultiplayerPlanetDataDescriptor(Id + ".receivers", Id, ExportReceivers, ImportReceivers)
            { AutoSyncOnPlanetLoad = true });

        static void OnRequest(byte[] bytes, MultiplayerPacketContext context)
        {
            if (Multiplayer.IsHost && !context.IsLocalEcho) HandleHostRequest(bytes, context.SenderPlayerId);
        }

        static void OnState(byte[] bytes, MultiplayerPacketContext context)
        {
            if (Multiplayer.IsClient && context != null && context.SenderIsHost && !context.IsLocalEcho) Receive(bytes, true);
        }

        Multiplayer.OnSessionChanged(session =>
        {
            if (!session.IsActive || session.IsHost)
            {
                ResetSnapshotState(true);
                clientSessionOwner = null;
                clientTransport = null;
            }
            else if (session.IsClient)
            {
                var transport = MultiplayerRuntime.Transport;
                bool transportChanged = clientTransport != null && !ReferenceEquals(clientTransport, transport);
                if (clientSessionOwner == session.LocalPlayerId && !transportChanged) return;
                bool assigningIdentity = !transportChanged && clientSessionOwner == 0 && session.LocalPlayerId != 0;
                clientSessionOwner = session.LocalPlayerId;
                clientTransport = transport;
                if (assigningIdentity) return;
                // A transport may attach to an already initialized world without a join snapshot.
                bool ready = !DSPGame.IsMenuDemo && GameMain.data != null && MegaStructureRuntime.IsCurrent;
                ResetSnapshotState(ready);
            }
        });
        DspCore.Blueprints.Register(new BuildingParameterDescriptor(Id, Id, Copy,
            (f, e, b) => Paste(f, e, b.Data),
            (f, e, b) => b.Data.Length == 3 && MegaStructureRuntime.ValidDestination(f, e, b.Data[0]),
            (f, e, b) => Paste(f, e, b.Data))
        {
            RemapIds = (data, map) => { if (data.Length == 3 && data[0] > 0) data[0] = map(ProtoKind.Item, data[0]); }
        });
    }

    internal static MegaStructureValidationResult Assign(int star, string key, bool force, bool request)
    {
        if (string.IsNullOrWhiteSpace(key)) return new(false, "无效的巨构键 / Invalid structure key");
        if (Multiplayer.IsClient)
            return new(request && Multiplayer.SendHostRelay(Relay, w => WriteAssignment(w, star, key)));
        int before = MegaStructureRuntime.StateVersion;
        var result = MegaStructureRuntime.Set(star, key, force);
        if (result.Allowed && before != MegaStructureRuntime.StateVersion && Multiplayer.IsHost && MegaStructureRuntime.Key(star) == key)
            Multiplayer.SendPacket(State, w => WriteAssignment(w, star, key));
        return result;
    }

    internal static bool Receiver(int planet, int generator, int item)
    {
        if (Multiplayer.IsClient) return Multiplayer.SendHostRelay(Relay, w => WriteReceiver(w, planet, generator, item));
        return ChangeReceiver(planet, generator, item, generator > 0 && !Multiplayer.IsHandlingRemoteRequest ? GameMain.mainPlayer : null);
    }

    private static bool ChangeReceiver(int planet, int generator, int item, Player? recipient)
    {
        var factory = GameMain.data?.galaxy?.PlanetById(planet)?.factory;
        if (factory == null || !MegaStructureRuntime.Apply(factory, generator, item, recipient)) return false;
        if (!Multiplayer.IsHost) return true;
        if (generator == 0)
        {
            // A partial bulk change must not erase a skipped receiver's stock on peers.
            var system = factory.powerSystem;
            int end = Math.Min(system.genCursor, system.genPool.Length);
            for (int i = 1; i < end; i++)
            {
                ref var gen = ref system.genPool[i];
                if (gen.id != i || !gen.gamma || gen.productId == item) continue;
                for (int j = 1; j < end; j++)
                {
                    ref var applied = ref system.genPool[j];
                    if (applied.id != j || !applied.gamma || applied.productId != item) continue;
                    int id = j;
                    Multiplayer.SendPacket(State, w => WriteReceiver(w, planet, id, item));
                }
                return true;
            }
        }
        Multiplayer.SendPacket(State, w => WriteReceiver(w, planet, generator, item));
        return true;
    }

    internal static byte[] ExportReceivers(int planet)
    {
        var factory = GameMain.data?.galaxy?.PlanetById(planet)?.factory;
        if (factory?.powerSystem == null || ReferenceEquals(MegaStructureRuntime.At(factory.planet!.star.index), MegaStructures.Vanilla))
            return Array.Empty<byte>();
        return Multiplayer.Write(w =>
        {
            var system = factory.powerSystem;
            for (int i = 1; i < system.genCursor; i++)
            {
                ref var gen = ref system.genPool[i];
                if (gen.id != i || !gen.gamma) continue;
                w.Write(i);
                w.Write(gen.productId);
            }
        });
    }

    internal static void ImportReceivers(int planet, byte[] bytes)
    {
        var factory = GameMain.data?.galaxy?.PlanetById(planet)?.factory;
        if (!Multiplayer.IsClient || factory == null || bytes == null || bytes.Length % 8 != 0) return;
        int generation = resetGeneration;
        ApplyPending();
        if (generation != resetGeneration || !ReferenceEquals(GameMain.data?.galaxy?.PlanetById(planet)?.factory, factory)) return;
        Multiplayer.Read(bytes, reader =>
        {
            while (reader.BaseStream.Position < bytes.Length)
            {
                int id = reader.ReadInt32(), item = reader.ReadInt32();
                if (id > 0) MegaStructureRuntime.Apply(factory, id, item, authoritative: true);
            }
        });
    }

    private static void WriteAssignment(BinaryWriter w, int star, string key)
    {
        w.Write((byte)0); w.Write(star); w.Write(key);
    }

    private static void WriteReceiver(BinaryWriter w, int planet, int generator, int item)
    {
        w.Write((byte)1); w.Write(planet); w.Write(generator); w.Write(item);
    }

    internal static void Receive(byte[] bytes, bool authoritative)
    {
        if (bytes == null || bytes.Length > 4096) return;
        if (authoritative)
        {
            if (Multiplayer.IsClient && (!clientSnapshotReady || applyingSnapshot))
            {
                if (deferredStates.Count >= MaxDeferredStates)
                {
                    if (!deferredOverflowed)
                    {
                        deferredOverflowed = true;
                        DspCore.Logger?.LogWarning("MegaStructure join queue full; ignored incoming state.");
                    }
                    return;
                }
                deferredStates.Enqueue((byte[])bytes.Clone());
                return;
            }
            ApplyLiveState(bytes);
            return;
        }
        ApplyRequest(bytes, 0);
    }

    private static void HandleHostRequest(byte[] bytes, ushort requester)
    {
        if (bytes == null || bytes.Length > 4096) return;
        ApplyRequest(bytes, requester);
    }

    private static void ApplyRequest(byte[] bytes, ushort requester)
    {
        Multiplayer.Read(bytes, r =>
        {
            byte kind = r.ReadByte();
            int index = r.ReadInt32();
            if (kind == 0)
            {
                string key = r.ReadString();
                var result = Assign(index, key, false, false);
                if (!result.Allowed) SendRejection(requester, kind, index, 0, 0, result.Reason ?? "Assignment rejected");
            }
            else if (kind == 1)
            {
                int generator = r.ReadInt32(), item = r.ReadInt32();
                if (index <= 0 || generator < 0 || item < 0)
                {
                    SendRejection(requester, kind, index, generator, item, "Invalid receiver request");
                    return;
                }
                if (!ChangeReceiver(index, generator, item, null))
                    SendRejection(requester, kind, index, generator, item, "Receiver product rejected");
            }
        });
    }

    private static void ApplyLiveState(byte[] bytes)
    {
        Multiplayer.Read(bytes, r =>
        {
            byte kind = r.ReadByte();
            if (kind == 0)
            {
                int index = r.ReadInt32();
                string key = r.ReadString();
                MegaStructureRuntime.Set(index, key, true, true);
            }
            else if (kind == 1)
            {
                int index = r.ReadInt32(), generator = r.ReadInt32(), item = r.ReadInt32();
                if (index <= 0 || generator < 0 || item < 0) return;
                if (GameMain.data?.galaxy?.PlanetById(index)?.factory is { } factory)
                    MegaStructureRuntime.Apply(factory, generator, item, authoritative: Multiplayer.IsClient);
            }
            else if (kind == 2)
            {
                byte requestKind = r.ReadByte();
                int a = r.ReadInt32(), b = r.ReadInt32(), c = r.ReadInt32();
                string reason = r.ReadString();
                rejectedKind = requestKind;
                rejectedTarget = a;
                rejectedGenerator = b;
                rejectionVersion++;
                LastRejectionReason = string.IsNullOrWhiteSpace(reason) ? "Request rejected" : reason;
                DspCore.Logger?.LogWarning($"MegaStructure request rejected ({requestKind}, {a}, {b}, {c}): {LastRejectionReason}");
            }
        });
    }

    private static void SendRejection(ushort requester, byte requestKind, int a, int b, int c, string reason)
    {
        if (requester == 0 || requester == Multiplayer.LocalPlayerId || !Multiplayer.IsHost) return;
        Multiplayer.SendPacketToPlayer(requester, State, w =>
        {
            w.Write((byte)2);
            w.Write(requestKind);
            w.Write(a);
            w.Write(b);
            w.Write(c);
            w.Write(reason ?? string.Empty);
        });
    }

    internal static bool CanPasteTagged(int[]? parameters, PlanetFactory factory, int entity)
    {
        if (entity <= 0 || MegaStructures.Ordered.Length == 1) return false;
        foreach (var block in BuildingParameterRuntime.ReadBlocks(parameters))
            if (block.BlockId == Id && block.Data.Length == 3) return MegaStructureRuntime.ValidDestination(factory, entity, block.Data[0]);
        return false;
    }

    private static BuildingParameterBlock? Copy(PlanetFactory factory, int entity)
    {
        if (entity <= 0 || entity >= factory.entityPool.Length) return null;
        int id = factory.entityPool[entity].powerGenId;
        if (id <= 0 || id >= factory.powerSystem.genCursor) return null;
        ref var gen = ref factory.powerSystem.genPool[id];
        if (!gen.gamma || MegaStructureRuntime.At(factory.planet!.star.index) == MegaStructures.Vanilla) return null;
        return new BuildingParameterBlock(Id, new[] { gen.productId, (int)gen.productHeat, (int)(gen.productHeat >> 32) });
    }

    private static void Paste(PlanetFactory factory, int entity, int[] payload)
    {
        if (entity <= 0 || entity >= factory.entityPool.Length || payload.Length != 3) return;
        int id = factory.entityPool[entity].powerGenId;
        if (id <= 0) return;
        // Registered heat remains authoritative even for edited blueprint payloads.
        if (Multiplayer.IsClient) Receiver(factory.planet!.id, id, payload[0]);
        else if (Multiplayer.IsHost) ChangeReceiver(factory.planet!.id, id, payload[0], null);
        else MegaStructureRuntime.Apply(factory, id, payload[0]);
    }

    public bool HasData
    {
        get
        {
            for (int i = 0; i < MegaStructureRuntime.Count; i++)
                if (MegaStructureRuntime.Key(i) != MegaStructures.VanillaDysonSphereKey) return true;
            return false;
        }
    }

    public void Export(BinaryWriter writer) { if (HasData) WriteTable(writer); }
    public void Import(BinaryReader reader) { if (!Multiplayer.IsClient) Restore(ReadTable(reader)); }
    public void IntoOtherSave() { if (!Multiplayer.IsClient) MegaStructureRuntime.Clear(); }

    internal static void WriteTable(BinaryWriter writer)
    {
        var assignments = new List<(int Index, string Key)>();
        lock (MegaStructureRuntime.SnapshotGate)
        {
            int count = MegaStructureRuntime.Count;
            for (int i = 0; i < count; i++)
            {
                var key = MegaStructureRuntime.Key(i);
                if (key != MegaStructures.VanillaDysonSphereKey) assignments.Add((i, key));
            }
        }
        writer.Write(assignments.Count);
        foreach (var pair in assignments)
        {
            writer.Write(pair.Index);
            writer.Write(pair.Key);
        }
    }

    private static Dictionary<int, string> ReadTable(BinaryReader reader)
    {
        var table = new Dictionary<int, string>();
        int count = reader.ReadInt32();
        if (count < 0 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / 5) throw new InvalidDataException();
        for (int i = 0; i < count; i++)
        {
            int index = reader.ReadInt32();
            string key = reader.ReadString();
            if (index < 0 || string.IsNullOrWhiteSpace(key) || table.ContainsKey(index)) throw new InvalidDataException();
            table.Add(index, key);
        }
        return table;
    }

    private static void Restore(Dictionary<int, string> table)
    {
        var world = GameMain.data;
        int generation = resetGeneration;
        MegaStructureRuntime.Clear();
        foreach (var pair in table)
        {
            if (generation != resetGeneration || !ReferenceEquals(world, GameMain.data)) return;
            MegaStructureRuntime.Set(pair.Key, pair.Value, true, true);
        }
    }

    private static void ResetSnapshotState(bool ready)
    {
        pending = null;
        ClearDeferredStates();
        clientSnapshotReady = ready;
        drainingWorld = null;
        LastRejectionReason = null;
        resetGeneration++;
    }

    private static void ClearDeferredStates()
    {
        deferredStates.Clear();
        deferredOverflowed = false;
    }

    private static bool IsWorldReady =>
        !DSPGame.IsMenuDemo && GameMain.data?.dysonSpheres != null && MegaStructureRuntime.Count != 0;

    private static bool CanContinueReplayWorld(int generation, GameData world) =>
        generation == resetGeneration && !DSPGame.IsMenuDemo && ReferenceEquals(GameMain.data, world);

    private static bool RestoreSnapshot(Dictionary<int, string> table, int generation, GameData world)
    {
        MegaStructureRuntime.Clear();
        if (!CanContinueReplayWorld(generation, world) || pending != null) return false;
        foreach (var pair in table)
        {
            if (!CanContinueReplayWorld(generation, world) || pending != null) return false;
            MegaStructureRuntime.Set(pair.Key, pair.Value, true, true);
        }
        return true;
    }

    internal static void Join(BinaryReader reader)
    {
        var table = ReadTable(reader);
        if (deferredOverflowed) ClearDeferredStates();
        pending = table;
        clientSessionOwner ??= Multiplayer.LocalPlayerId;
        clientTransport ??= MultiplayerRuntime.Transport;
        clientSnapshotReady = false;
        ApplyPending();
    }

    internal static void ApplyPending()
    {
        if (applyingSnapshot || (pending == null && drainingWorld == null) || !IsWorldReady) return;
        var world = GameMain.data!;
        if (drainingWorld != null && !ReferenceEquals(world, drainingWorld))
        {
            ClearDeferredStates();
            drainingWorld = null;
            if (pending == null) return;
        }
        int generation = resetGeneration;
        applyingSnapshot = true;
        try
        {
            // Bound reentrant snapshot replacements and packet processing per update.
            int remaining = MaxDeferredStates;
            for (int pass = 0; pass < 2 && CanContinueReplayWorld(generation, world); pass++)
            {
                if (pending is { } snapshot)
                {
                    pending = null;
                    drainingWorld = world;
                    if (!RestoreSnapshot(snapshot, generation, world)) continue;
                }
                while (CanContinueReplayWorld(generation, world) && pending == null &&
                       deferredStates.Count > 0 && remaining-- > 0)
                {
                    try { ApplyLiveState(deferredStates.Dequeue()); }
                    catch (Exception ex) { DspCore.Errors.ReportException(Id, ex); }
                }
                if (pending == null) break;
            }
            if (!CanContinueReplayWorld(generation, world) || pending != null || deferredStates.Count != 0) return;
            drainingWorld = null;
            deferredOverflowed = false;
            clientSnapshotReady = true;
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(Id, ex);
        }
        finally
        {
            applyingSnapshot = false;
        }
    }

    internal static void Teardown() => Teardown(DSPGame.IsMenuDemo);

    internal static void Teardown(bool preserveJoin)
    {
        if (!preserveJoin || applyingSnapshot)
        {
            ResetSnapshotState(true);
            clientSessionOwner = null;
            clientTransport = null;
        }
        MegaStructureRuntime.Clear();
    }
}
