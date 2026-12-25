using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DSPCore;

internal sealed class BirthResourcePointSave : IOptionalSaveHandler, INewGameSystemHandler
{
    private const int Version = 1;
    private const int RecordBytes = sizeof(int) + sizeof(byte) + 3 * sizeof(float);

    internal static void Initialize() => DspCore.Saves.Register("DSPCore.BirthResourcePoints", new BirthResourcePointSave());

    private static IEnumerable<PlanetData> Planets()
    {
        var stars = GameMain.data?.galaxy?.stars;
        if (stars == null) yield break;
        foreach (var star in stars)
        {
            if (star?.planets == null) continue;
            foreach (var planet in star.planets)
                if (planet != null && planet.id > 0) yield return planet;
        }
    }

    private static IEnumerable<(PlanetData Planet, int Slot, Vector3 Point)> Points()
    {
        var fields = BirthResourcePointFields.PlanetSlots;
        int count = BirthResourcePointFields.CountSupported(fields);
        if (count <= PlanetBirthResourcePoints.VanillaSlotCount) yield break;
        foreach (var planet in Planets())
        for (int slot = PlanetBirthResourcePoints.VanillaSlotCount; slot < count; slot++)
        {
            var point = fields[slot]!.Read(planet);
            if (point.x != 0 || point.y != 0 || point.z != 0) yield return (planet, slot, point);
        }
    }

    public bool HasData
    {
        get
        {
            using var points = Points().GetEnumerator();
            return points.MoveNext();
        }
    }

    public void Export(BinaryWriter writer)
    {
        var points = new List<(PlanetData Planet, int Slot, Vector3 Point)>(Points());
        writer.Write(Version);
        writer.Write(points.Count);
        foreach (var (planet, slot, point) in points)
        {
            Validate(point);
            writer.Write(planet.id);
            writer.Write((byte)slot);
            writer.Write(point.x);
            writer.Write(point.y);
            writer.Write(point.z);
        }
    }

    public void Import(BinaryReader reader)
    {
        if (reader.ReadInt32() != Version) throw new InvalidDataException("Unknown birth resource point version.");
        int count = reader.ReadInt32();
        var fields = BirthResourcePointFields.PlanetSlots;
        int slots = BirthResourcePointFields.CountSupported(fields);
        var planets = new Dictionary<int, PlanetData>();
        foreach (var planet in Planets()) planets.Add(planet.id, planet);
        if (count < 0 || slots <= PlanetBirthResourcePoints.VanillaSlotCount || count > (long)planets.Count * (slots - PlanetBirthResourcePoints.VanillaSlotCount) ||
            reader.BaseStream.Length - reader.BaseStream.Position != (long)count * RecordBytes)
            throw new InvalidDataException("Invalid birth resource point count or length.");

        var pending = new Dictionary<(int Planet, int Slot), Vector3>();
        for (int i = 0; i < count; i++)
        {
            int id = reader.ReadInt32();
            int slot = reader.ReadByte();
            if (slot < PlanetBirthResourcePoints.VanillaSlotCount || slot >= slots || !planets.ContainsKey(id) || pending.ContainsKey((id, slot)))
                throw new InvalidDataException($"Invalid or duplicate birth resource point {id}/{slot}.");
            var point = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            Validate(point);
            pending.Add((id, slot), point);
        }

        // Commit only after the whole block has been validated. Zero is the default for omitted slots.
        foreach (var planet in planets.Values)
        for (int slot = PlanetBirthResourcePoints.VanillaSlotCount; slot < slots; slot++)
        {
            pending.TryGetValue((planet.id, slot), out var point);
            fields[slot]!.Write(planet, point);
        }
    }

    private static void Validate(Vector3 point)
    {
        if (float.IsNaN(point.x) || float.IsNaN(point.y) || float.IsNaN(point.z) ||
            float.IsInfinity(point.x) || float.IsInfinity(point.y) || float.IsInfinity(point.z))
            throw new InvalidDataException("Non-finite birth resource point.");
    }

    // New-game generation can already have assigned the injected fields before save callbacks run.
    public void InitializeNewGame(GameData game) { }

    public void IntoOtherSave()
    {
        foreach (var (planet, slot, _) in Points()) BirthResourcePointFields.PlanetSlots[slot]!.Write(planet, default);
    }
}
