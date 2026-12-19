using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace DSPCore;

internal static class BlueprintIdentityPatches
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(BlueprintData), nameof(BlueprintData.ToBase64String))]
    private static void Share(ref BlueprintData __instance) => __instance = BlueprintIdentity.Project(__instance, ProtoIds.GetSnapshot());

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BlueprintData), nameof(BlueprintData.ToBase64StringBuilder))]
    private static void ShareBuilder(ref BlueprintData __instance) => Share(ref __instance);

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BlueprintData), nameof(BlueprintData.Export))]
    internal static void Export(BlueprintData __instance, BinaryWriter __0) => BlueprintIdentity.WriteTail(__instance, __0);

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BlueprintData), nameof(BlueprintData.Import))]
    internal static void Import(BlueprintData __instance, BinaryReader __0)
    {
        try { BlueprintIdentity.Restore(__instance, __0, ProtoIds.Resolve, validateModels: true); }
        catch (Exception ex) { DspCore.Logger?.LogWarning($"保留蓝图原版主体，无法恢复扩展内容。{ex.Message}"); }
    }
}

internal static class BlueprintIdentity
{
    private static readonly ConditionalWeakTable<BlueprintData, byte[]> Tails = new();
    private static readonly MethodInfo CopyMethod = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance)!;
    private static T Copy<T>(T value) where T : class => (T)CopyMethod.Invoke(value, null)!;
    private const int MaxBuildings = 1_000_000;

    internal static void WriteTail(BlueprintData data, BinaryWriter writer)
    {
        if (Tails.TryGetValue(data, out var tail)) ProtoIdEnvelope.Write(writer, ProtoIdEnvelope.Blueprint, tail);
    }

    internal static BlueprintData Project(BlueprintData source, ProtoIdSnapshot active)
    {
        // Export 会写 Version 和 Patch。仅为本次分享替换 this，直接 Export 和游戏内部复制不附加尾块。
        var body = Copy(source);
        var used = new HashSet<ProtoIdEntry>();
        int Collect(ProtoKind kind, int id)
        {
            if (active.Find(kind, id) is { } entry) used.Add(entry);
            return id;
        }
        int Clear(ProtoKind kind, int id) => active.Find(kind, Collect(kind, id)) == null ? id : 0;
        int Icon(int id) => ProtoIdRemapTable.MapSignal(id, Clear);
        body.icon0 = Icon(source.icon0); body.icon1 = Icon(source.icon1); body.icon2 = Icon(source.icon2);
        body.icon3 = Icon(source.icon3); body.icon4 = Icon(source.icon4);
        var all = source.buildings ?? Array.Empty<BlueprintBuilding>();
        bool Valid(BlueprintBuilding? other) => other == null ||
            ((uint)other.index < (uint)all.Length && ReferenceEquals(all[other.index], other));
        for (int i = 0; i < all.Length; i++)
        {
            var b = all[i];
            if (b == null || b.index != i || !Valid(b.inputObj) || !Valid(b.outputObj))
                throw new InvalidDataException($"Invalid blueprint building or connection at index {i}.");
        }
        var kept = new List<BlueprintBuilding>(all.Length);
        var projected = new BlueprintBuilding?[all.Length];
        var edits = new List<(int Index, BuildingParameterIdRemapper Layout)>();
        for (int i = 0; i < all.Length; i++)
        {
            var b = all[i];
            bool omit = Clear(ProtoKind.Item, b.itemId) != b.itemId | Clear(ProtoKind.Model, b.modelIndex) != b.modelIndex;
            var layout = default(BuildingParameterIdRemapper);
            var p = b.parameters ?? Array.Empty<int>();
            bool tags = BuildingParameterRuntime.DetachBlocks(ref p) != null;
            p ??= Array.Empty<int>();
            if (tags) BuildingParameterIdRemapper.MapBlocks(b.parameters!, Collect);
            bool change = tags;
            if (p.Length > 0 && active.Entries.Count > 0)
            {
                layout = BuildingParameterIdRemapper.From(b);
                p = (int[])p.Clone();
                layout.Map(p, (kind, id) =>
                {
                    int safe = Clear(kind, id);
                    change |= safe != id;
                    return safe;
                });
            }
            int recipe = Clear(ProtoKind.Recipe, b.recipeId), filter = Clear(ProtoKind.Item, b.filterId);
            if (omit || change || recipe != b.recipeId || filter != b.filterId) edits.Add((i, layout));
            if (omit) continue;
            var node = projected[i] = Copy(b);
            node.index = kept.Count;
            node.recipeId = recipe;
            node.filterId = filter;
            node.parameters = p;
            kept.Add(node);
        }
        if (edits.Count == 0 && used.Count == 0) return body;
        if (all.Length > MaxBuildings) throw new InvalidDataException("Blueprint exceeds supported building count.");
        body.buildings = kept.ToArray();
        var links = new List<int>();
        for (int i = 0; i < all.Length; i++)
        {
            var b = all[i];
            if (projected[i] is not { } node) { links.Add(i); continue; }
            node.inputObj = b.inputObj == null ? null : projected[b.inputObj.index];
            node.outputObj = b.outputObj == null ? null : projected[b.outputObj.index];
            node.tempInputObjIdx = node.inputObj?.index ?? -1;
            node.tempOutputObjIdx = node.outputObj?.index ?? -1;
            bool input = b.inputObj != null && node.inputObj == null;
            bool output = b.outputObj != null && node.outputObj == null;
            if (input) node.inputFromSlot = node.inputToSlot = node.inputOffset = 0;
            if (output) node.outputFromSlot = node.outputToSlot = node.outputOffset = 0;
            if (input || output) links.Add(i);
        }

        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        new ProtoIdSnapshot(used).Write(w);
        w.Write(source.icon0); w.Write(source.icon1); w.Write(source.icon2); w.Write(source.icon3); w.Write(source.icon4);
        w.Write(all.Length);
        w.Write(edits.Count);
        foreach (var edit in edits)
        {
            int i = edit.Index;
            var b = all[i];
            var node = projected[i];
            w.Write(i);
            w.Write((byte)edit.Layout.Kind); w.Write((ushort)edit.Layout.Slots); w.Write((byte)edit.Layout.Fighters);
            w.Write(node == null);
            if (node == null) WriteOmitted(w, b);
            w.Write(b.recipeId); w.Write(b.filterId);
            var p = b.parameters ?? Array.Empty<int>();
            if (p.Length > short.MaxValue) throw new InvalidDataException("Blueprint parameter array too long.");
            var safe = node?.parameters ?? Array.Empty<int>();
            w.Write((ushort)p.Length);
            for (int j = 0; j < safe.Length; j++)
                if (safe[j] != p[j]) { w.Write((ushort)j); w.Write(p[j]); }
            w.Write(ushort.MaxValue);
            for (int j = safe.Length; j < p.Length; j++) w.Write(p[j]);
        }
        w.Write(links.Count);
        foreach (int i in links)
        {
            var b = all[i];
            w.Write(i); w.Write(b.inputObj?.index ?? -1); w.Write(b.outputObj?.index ?? -1);
            w.Write(b.inputFromSlot); w.Write(b.inputToSlot); w.Write(b.inputOffset);
            w.Write(b.outputFromSlot); w.Write(b.outputToSlot); w.Write(b.outputOffset);
        }
        // 原版把 null 参数和空字符串规范化。只记录存在差异的连续区间。
        WriteRanges(w, all, b => b.parameters == null);
        WriteRanges(w, all, b => b.content == string.Empty);
        WriteGeometry(w, all, projected);
        Tails.Add(body, stream.ToArray());
        return body;
    }

    private static void WriteRanges(BinaryWriter w, BlueprintBuilding[] all, Predicate<BlueprintBuilding> match)
    {
        for (int i = 0; i < all.Length;)
        {
            if (!match(all[i])) { i++; continue; }
            w.Write(i++);
            while (i < all.Length && match(all[i])) i++;
            w.Write(i);
        }
        w.Write(-1);
    }

    // -102 格式只为原版分拣器序列化完整姿态。记录偏离原版推导值的字段，连续相同值合并为一段。
    private static void WriteGeometry(BinaryWriter w, BlueprintBuilding[] all, BlueprintBuilding?[] projected)
    {
        void Field(Func<BlueprintBuilding, float> value, Func<BlueprintBuilding, float> inferred)
        {
            bool NeedsValue(int i) => projected[i] != null && all[i].itemId is not (> 2010 and < 2020) && value(all[i]) != inferred(all[i]);
            for (int i = 0; i < all.Length;)
            {
                if (!NeedsValue(i)) { i++; continue; }
                float v = value(all[i]);
                w.Write(i++);
                while (i < all.Length && NeedsValue(i) && value(all[i]) == v) i++;
                w.Write(i);
                w.Write(v);
            }
            w.Write(-1);
        }
        static float Tilt(BlueprintBuilding b) => b.itemId is > 2000 and < 2010 ? b.tilt : 0;
        Field(b => b.localOffset_x2, b => b.localOffset_x);
        Field(b => b.localOffset_y2, b => b.localOffset_y);
        Field(b => b.localOffset_z2, b => b.localOffset_z);
        Field(b => b.yaw2, b => b.yaw);
        Field(b => b.tilt, Tilt);
        Field(b => b.tilt2, Tilt);
        Field(b => b.pitch, _ => 0);
        Field(b => b.pitch2, _ => 0);
    }

    private static void WriteOmitted(BinaryWriter w, BlueprintBuilding b)
    {
        w.Write(b.itemId); w.Write(b.modelIndex); w.Write(b.areaIndex);
        w.Write(b.localOffset_x); w.Write(b.localOffset_y); w.Write(b.localOffset_z);
        w.Write(b.localOffset_x2); w.Write(b.localOffset_y2); w.Write(b.localOffset_z2);
        w.Write(b.yaw); w.Write(b.pitch); w.Write(b.tilt); w.Write(b.yaw2); w.Write(b.pitch2); w.Write(b.tilt2);
        w.Write(b.content != null);
        if (b.content != null) w.Write(b.content);
    }

    private static BlueprintBuilding ReadOmitted(BinaryReader r, ProtoIdRemapTable map) => new()
    {
        itemId = checked((short)map.MapItem(r.ReadInt16())), modelIndex = checked((short)map.MapModel(r.ReadInt16())), areaIndex = r.ReadInt32(),
        localOffset_x = r.ReadSingle(), localOffset_y = r.ReadSingle(), localOffset_z = r.ReadSingle(),
        localOffset_x2 = r.ReadSingle(), localOffset_y2 = r.ReadSingle(), localOffset_z2 = r.ReadSingle(),
        yaw = r.ReadSingle(), pitch = r.ReadSingle(), tilt = r.ReadSingle(), yaw2 = r.ReadSingle(), pitch2 = r.ReadSingle(), tilt2 = r.ReadSingle(),
        content = r.ReadBoolean() ? r.ReadString() : null, parameters = Array.Empty<int>()
    };

    internal static void Restore(BlueprintData body, BinaryReader input, Func<ProtoIdSnapshot, ProtoIdRemapTable> resolve, bool validateModels = false)
    {
        var payload = ProtoIdEnvelope.Read(input, ProtoIdEnvelope.Blueprint);
        if (payload == null) return;
        using var r = new BinaryReader(new MemoryStream(payload, false));
        var map = resolve(ProtoIdSnapshot.Read(r));
        if (map.HasUnresolvedEntries) throw new InvalidDataException($"Missing or incompatible proto {map.Unresolved[0]}.");
        int Icon() => map.MapEncodedSignal(r.ReadInt32());
        int icon0 = Icon(), icon1 = Icon(), icon2 = Icon(), icon3 = Icon(), icon4 = Icon();
        int count = r.ReadInt32();
        var kept = body.buildings ?? Array.Empty<BlueprintBuilding>();
        int edits = r.ReadInt32();
        Require(count >= kept.Length && count <= MaxBuildings && edits >= count - kept.Length && edits <= count);
        var all = new BlueprintBuilding[count];
        var compact = new BlueprintBuilding[kept.Length];
        int cursor = 0, next = edits > 0 ? r.ReadInt32() : count;
        for (int i = 0; i < count; i++)
        {
            bool edited = i == next;
            BuildingParameterIdRemapper layout = edited ? new((ParameterKind)r.ReadByte(), r.ReadUInt16(), r.ReadByte()) : default;
            bool omitted = edited && r.ReadBoolean();
            BlueprintBuilding b;
            if (omitted)
            {
                b = ReadOmitted(r, map);
                if (validateModels && (LDB.items.Select(b.itemId) == null || LDB.models.Select(b.modelIndex)?.prefabDesc == null))
                    throw new InvalidDataException($"Unavailable blueprint item/model {b.itemId}/{b.modelIndex}.");
            }
            else
            {
                Require(cursor < kept.Length && kept[cursor].index == cursor);
                b = compact[cursor] = Copy(kept[cursor]);
                cursor++;
            }
            all[i] = b;
            b.index = i;
            if (!edited) continue;
            b.recipeId = map.MapRecipe(r.ReadInt32()); b.filterId = map.MapItem(r.ReadInt32());
            int length = r.ReadUInt16();
            int original = b.parameters?.Length ?? 0;
            Require(length >= original && length <= short.MaxValue && (length - original) * 4 <= r.BaseStream.Length - r.BaseStream.Position);
            var p = new int[length];
            if (original > 0) Array.Copy(b.parameters!, p, original);
            int last = -1;
            for (int j = r.ReadUInt16(); j != ushort.MaxValue; j = r.ReadUInt16())
            {
                Require(j > last && j < original);
                p[last = j] = r.ReadInt32();
            }
            for (int j = original; j < length; j++) p[j] = r.ReadInt32();
            var tagged = BuildingParameterRuntime.DetachBlocks(ref p);
            p ??= Array.Empty<int>();
            layout.Map(p, map.Map);
            if (tagged != null)
            {
                Array.Copy(p, tagged, p.Length);
                p = BuildingParameterIdRemapper.MapBlocks(tagged, map.Map);
            }
            b.parameters = p;
            next = --edits > 0 ? r.ReadInt32() : count;
            Require(next > i && next <= count);
        }
        Require(edits == 0 && cursor == compact.Length);
        foreach (var b in compact)
        {
            if (b.inputObj != null) b.inputObj = compact[b.inputObj.index];
            if (b.outputObj != null) b.outputObj = compact[b.outputObj.index];
        }
        int links = r.ReadInt32(), previous = -1;
        Require(links >= count - kept.Length && links <= count);
        for (int n = 0; n < links; n++)
        {
            int i = r.ReadInt32(), a = r.ReadInt32(), z = r.ReadInt32();
            Require(i > previous && i < count && a >= -1 && a < count && z >= -1 && z < count);
            var b = all[previous = i];
            b.inputObj = a < 0 ? null : all[a]; b.outputObj = z < 0 ? null : all[z];
            b.inputFromSlot = r.ReadInt32(); b.inputToSlot = r.ReadInt32(); b.inputOffset = r.ReadInt32();
            b.outputFromSlot = r.ReadInt32(); b.outputToSlot = r.ReadInt32(); b.outputOffset = r.ReadInt32();
        }
        foreach (var b in all)
        {
            b.tempInputObjIdx = b.inputObj?.index ?? -1;
            b.tempOutputObjIdx = b.outputObj?.index ?? -1;
        }
        ReadRanges(r, all, b => b.parameters = null!);
        ReadRanges(r, all, b => b.content = string.Empty);
        ReadRanges(r, all, null, (b, v) => b.localOffset_x2 = v);
        ReadRanges(r, all, null, (b, v) => b.localOffset_y2 = v);
        ReadRanges(r, all, null, (b, v) => b.localOffset_z2 = v);
        ReadRanges(r, all, null, (b, v) => b.yaw2 = v);
        ReadRanges(r, all, null, (b, v) => b.tilt = v);
        ReadRanges(r, all, null, (b, v) => b.tilt2 = v);
        ReadRanges(r, all, null, (b, v) => b.pitch = v);
        ReadRanges(r, all, null, (b, v) => b.pitch2 = v);
        Require(r.BaseStream.Position == r.BaseStream.Length);
        body.buildings = all;
        body.icon0 = icon0; body.icon1 = icon1; body.icon2 = icon2; body.icon3 = icon3; body.icon4 = icon4;
    }

    private static void ReadRanges(BinaryReader r, BlueprintBuilding[] all, Action<BlueprintBuilding>? apply, Action<BlueprintBuilding, float>? set = null)
    {
        int previous = 0;
        for (int start = r.ReadInt32(); start != -1; start = r.ReadInt32())
        {
            int end = r.ReadInt32();
            Require(start >= previous && end > start && end <= all.Length);
            float value = set == null ? 0 : r.ReadSingle();
            for (int i = start; i < end; i++)
            {
                if (set == null) apply!(all[i]);
                else set(all[i], value);
            }
            previous = end;
        }
    }

    private static void Require(bool condition)
    {
        if (!condition) throw new InvalidDataException("Invalid sparse blueprint record.");
    }
}
