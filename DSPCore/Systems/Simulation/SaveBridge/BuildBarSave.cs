using System.Collections.Generic;
using System.IO;

namespace DSPCore;

internal static class BuildBarSave
{
    internal static void Write(BinaryWriter writer, IReadOnlyDictionary<BuildBarSlot, int> overrides)
    {
        writer.Write(1);
        writer.Write(overrides.Count);
        foreach (var pair in overrides)
        {
            writer.Write(pair.Key.Category);
            writer.Write(pair.Key.Row);
            writer.Write(pair.Key.Index);
            writer.Write(pair.Value);
        }
    }

    internal static Dictionary<BuildBarSlot, int> Read(BinaryReader reader)
    {
        if (reader.ReadInt32() != 1) throw new InvalidDataException("Unknown BuildBar version.");
        int count = reader.ReadInt32();
        if (count < 0 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / 16)
            throw new InvalidDataException("Invalid BuildBar entry count.");
        var result = new Dictionary<BuildBarSlot, int>();
        for (int i = 0; i < count; i++)
        {
            var slot = new BuildBarSlot(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            int item = reader.ReadInt32();
            if (slot.Category < 1 || slot.Row < 1 || slot.Index < 1 || item < 0) throw new InvalidDataException("Invalid BuildBar override.");
            result.Add(slot, item);
        }
        return result;
    }

    internal static void Apply(IReadOnlyDictionary<BuildBarSlot, int> overrides)
    {
        var map = ProtoIdLoadContext.Current;
        DspCore.BuildBar.ClearPlayerOverrides();
        foreach (var pair in overrides) DspCore.BuildBar.SetPlayerOverride(pair.Key, map?.MapItem(pair.Value) ?? pair.Value);
    }
}
