using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DSPCore;

internal static class ProtoIdSaveRuntime
{
    private const int WithBuildBar = 0x32424244;
    internal static IReadOnlyDictionary<BuildBarSlot, int>? Overrides { get; set; }
    internal const string BlockId = "DSPCore.StableProtoIds";
    internal static ProtoIdRemapTable? Pending { get; set; }

    // 仅改 GameSave 的磁盘写入点。GameData.Export 还用于其他数据流。
    internal static IEnumerable<CodeInstruction> InsertFooter(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var export = AccessTools.Method(typeof(GameData), nameof(GameData.Export), new[] { typeof(BinaryWriter) });
        int index = code.FindIndex(i => i.operand is MethodInfo method && method == export);
        if (index < 1 || code.FindLastIndex(i => i.operand is MethodInfo method && method == export) != index ||
            !code.Skip(index + 1).Take(6).Any(i => i.operand is MethodInfo m && m.Name == "get_Position"))
            throw new InvalidOperationException("Expected one GameData.Export before the save length write.");
        var load = code[index - 1];
        if (load.opcode != OpCodes.Ldloc_S && load.opcode != OpCodes.Ldloc && load.opcode != OpCodes.Ldloc_0 &&
            load.opcode != OpCodes.Ldloc_1 && load.opcode != OpCodes.Ldloc_2 && load.opcode != OpCodes.Ldloc_3)
            throw new InvalidOperationException("Cannot identify the GameSave BinaryWriter local.");
        code.Insert(index + 1, new CodeInstruction(load.opcode, load.operand));
        code.Insert(index + 2, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ProtoIdSaveRuntime), nameof(WriteFooter))));
        return code;
    }

    internal static void WriteFooter(BinaryWriter writer)
    {
        var snapshot = ProtoIds.GetSnapshot();
        if (snapshot.Entries.Count == 0) return;
        using var buffer = new MemoryStream();
        using var data = new BinaryWriter(buffer);
        var overrides = DspCore.BuildBar.GetPlayerOverrides();
        if (overrides.Count != 0) data.Write(WithBuildBar);
        snapshot.Write(data);
        if (overrides.Count != 0) BuildBarSave.Write(data, overrides);
        ProtoIdEnvelope.Write(writer, ProtoIdEnvelope.Save, buffer.ToArray());
    }

    internal static ProtoIdSnapshot? ReadFooter(string path)
    {
        if (!File.Exists(path)) return null;
        using var file = File.OpenRead(path);
        using var reader = new BinaryReader(file);
        var payload = ProtoIdEnvelope.Read(reader, ProtoIdEnvelope.Save);
        if (payload == null) return null;
        using var block = new BinaryReader(new MemoryStream(payload, false));
        if (block.ReadInt32() != WithBuildBar)
        {
            block.BaseStream.Position = 0;
            return ReadExact(block);
        }
        var saved = ProtoIdSnapshot.Read(block);
        Overrides = BuildBarSave.Read(block);
        if (block.BaseStream.Position != payload.Length) throw new InvalidDataException("Trailing BuildBar data.");
        return saved;
    }

    private static ProtoIdSnapshot ReadExact(BinaryReader reader)
    {
        var snapshot = ProtoIdSnapshot.Read(reader);
        if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException("Trailing proto snapshot bytes.");
        return snapshot;
    }

    internal static ProtoIdSnapshot ReadSidecar(BinaryReader reader)
    {
        int version = reader.ReadInt32();
        if (version == 2) return ReadExact(reader);
        if (version != 1) throw new InvalidDataException($"Unsupported stable ID block version {version}.");
        var stream = reader.BaseStream;
        string Text() => LegacyModSaveReader.ReadBoundedString(reader, stream, stream.Length, 1024);
        int count = reader.ReadInt32();
        if (count < 0 || count > 51042) throw new InvalidDataException("Invalid legacy mapping count.");
        var entries = new HashSet<ProtoIdEntry>();
        for (int i = 0; i < count; i++)
        {
            var kind = (ProtoKind)reader.ReadInt32();
            var e = new ProtoIdEntry(kind, Text(), Text(), reader.ReadInt32());
            // 旧版可能同时写出已改名的主键与别名。只有声明指向同一身份、同一编号时才合并。
            var canonical = StableProtoIdRuntime.ResolveAlias(e);
            entries.Add(canonical == null ? e : e with { StableKey = canonical.StableKey });
        }
        if (stream.Position != stream.Length) throw new InvalidDataException("Trailing legacy mapping bytes.");
        return new ProtoIdSnapshot(entries);
    }

    internal static void Validate(ProtoIdSnapshot? saved)
    {
        Pending = null;
        if (saved == null) return;
        ValidateMap(ProtoIds.Resolve(saved));
    }

    internal static void ValidateMap(ProtoIdRemapTable? map)
    {
        if (map == null) return;
        var saved = map.Saved;
        // Vanilla vein types cannot be converted safely by the item and model import patches.
        var veinIssues = new List<string>();
        foreach (var entry in saved.Entries)
        {
            if (entry.Kind != ProtoKind.Vein) continue;
            string name = $"{entry.OwnerModGuid}:{entry.StableKey} ({entry.RuntimeId})";
            if (!map.TryMap(entry.Kind, entry.RuntimeId, out int target)) veinIssues.Add($"{name} 缺失或绑定不兼容");
            else if (target != entry.RuntimeId) veinIssues.Add($"{name} 当前编号为 {target}");
        }
        if (veinIssues.Count != 0)
            throw new InvalidDataException($"矿脉编号无法安全转换。{string.Join("，", veinIssues)}。请恢复原模组和 StableProtoIds.tsv。");
        if (map.HasUnresolvedEntries)
        {
            var issues = new List<string>();
            foreach (var e in saved.Entries)
            {
                string name = $"{e.Kind} {e.OwnerModGuid}:{e.StableKey} ({e.RuntimeId})";
                if (!map.TryMap(e.Kind, e.RuntimeId, out _)) issues.Add($"{name} 缺失或绑定不兼容");
            }
            throw new InvalidDataException($"{issues.Count} 项原型身份无法安全载入。{string.Join("，", issues)}。请恢复存档对应的模组和 StableProtoIds.tsv。");
        }
        ProtoIdLoadContext.Begin(map);
        Pending = map;
    }
}
