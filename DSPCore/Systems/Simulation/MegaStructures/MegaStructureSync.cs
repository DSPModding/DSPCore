using System;
using System.Collections.Generic;
using System.IO;

namespace DSPCore;

internal sealed class MegaStructureSync : IOptionalSaveHandler
{
    private const string Id = "DSPCore.MegaStructures";
    private const string Relay = Id + ".request";
    private const string State = Id + ".state";
    private static Dictionary<int, string>? pending;

    internal static void Initialize()
    {
        if (Multiplayer.TryGetPacket(State, out _)) return;
        Saves.Register(Id, new MegaStructureSync());
        Multiplayer.RegisterModSync(Id, "1", WriteTable, Join);
        Multiplayer.RegisterHostRelay(Relay, Id, (bytes, context) =>
        {
            if (Multiplayer.IsHost && !context.IsLocalEcho) Receive(bytes, false);
        });
        Multiplayer.RegisterPacket(State, Id, (bytes, context) =>
        {
            if (Multiplayer.IsClient && context.SenderIsHost) Receive(bytes, true);
        });
        Multiplayer.RegisterPlanetData(Id + ".receivers", Id, ExportReceivers, ImportReceivers, autoSyncOnPlanetLoad: true);
        Multiplayer.OnSessionChanged(session => { if (!session.IsActive) pending = null; });
        Blueprints.Register(new BuildingParameterDescriptor(Id, Id, Copy,
            (f, e, b) => Paste(f, e, b.Data),
            (f, e, b) => e < 0 || b.Data.Length == 3 && MegaStructureRuntime.ValidDestination(f, e, b.Data[0]),
            (f, e, b) => Paste(f, e, b.Data))
        {
            RemapIds = (data, map) => { if (data.Length == 3 && data[0] > 0) data[0] = map(ProtoKind.Item, data[0]); }
        });
    }

    internal static MegaStructureValidationResult Assign(int star, string key, bool force, bool request)
    {
        if (Multiplayer.IsClient)
            return new(request && Multiplayer.SendHostRelay(Relay, w => WriteAssignment(w, star, key)));
        int before = MegaStructureRuntime.Version;
        var result = MegaStructureRuntime.Set(star, key, force);
        if (result.Allowed && before != MegaStructureRuntime.Version && Multiplayer.IsHost) Multiplayer.SendPacket(State, w => WriteAssignment(w, star, key));
        return result;
    }

    internal static bool Receiver(int planet, int generator, int item)
    {
        if (Multiplayer.IsClient) return Multiplayer.SendHostRelay(Relay, w => WriteReceiver(w, planet, generator, item));
        var factory = GameMain.data?.galaxy?.PlanetById(planet)?.factory;
        if (factory == null || !MegaStructureRuntime.Apply(factory, generator, item)) return false;
        if (Multiplayer.IsHost) Multiplayer.SendPacket(State, w => WriteReceiver(w, planet, generator, item));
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
        if (!Multiplayer.IsClient || factory == null || bytes.Length % 8 != 0) return;
        ApplyPending();
        Multiplayer.Read(bytes, reader =>
        {
            while (reader.BaseStream.Position < bytes.Length)
            {
                int id = reader.ReadInt32(), item = reader.ReadInt32();
                if (id > 0) MegaStructureRuntime.Apply(factory, id, item);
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
        if (bytes.Length > 4096) return;
        Multiplayer.Read(bytes, r =>
        {
            byte kind = r.ReadByte();
            int index = r.ReadInt32();
            if (kind == 0)
            {
                string key = r.ReadString();
                if (authoritative) MegaStructureRuntime.Set(index, key, true, true);
                else Assign(index, key, false, false);
            }
            else if (kind == 1)
            {
                int generator = r.ReadInt32(), item = r.ReadInt32();
                if (index <= 0 || generator < 0 || item < 0) return;
                if (!authoritative) Receiver(index, generator, item);
                else if (GameMain.data?.galaxy?.PlanetById(index)?.factory is { } factory)
                    MegaStructureRuntime.Apply(factory, generator, item);
            }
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
        if (Multiplayer.IsMultiplayerActive) Receiver(factory.planet!.id, id, payload[0]);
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
        int count = 0;
        for (int i = 0; i < MegaStructureRuntime.Count; i++)
            if (MegaStructureRuntime.Key(i) != MegaStructures.VanillaDysonSphereKey) count++;
        writer.Write(count);
        for (int i = 0; i < MegaStructureRuntime.Count; i++)
        {
            var key = MegaStructureRuntime.Key(i);
            if (key == MegaStructures.VanillaDysonSphereKey) continue;
            writer.Write(i);
            writer.Write(key);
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
        MegaStructureRuntime.Clear();
        foreach (var pair in table) MegaStructureRuntime.Set(pair.Key, pair.Value, true, true);
    }

    internal static void Join(BinaryReader reader)
    {
        pending = ReadTable(reader);
        ApplyPending();
    }

    internal static void ApplyPending()
    {
        if (pending == null || DSPGame.IsMenuDemo || GameMain.data?.dysonSpheres == null || MegaStructureRuntime.Count == 0) return;
        Restore(pending);
        pending = null;
    }

    internal static void Teardown()
    {
        if (!DSPGame.IsMenuDemo) pending = null;
        MegaStructureRuntime.Clear();
    }
}
