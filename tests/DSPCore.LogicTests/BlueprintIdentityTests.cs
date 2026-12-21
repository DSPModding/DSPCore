using System;
using System.IO;
using System.Linq;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void BlueprintLayouts()
    {
        static void Check(BuildingParameterIdRemapper layout, bool filters, params int[] expected)
        {
            var p = Enumerable.Repeat(9001, 2050).ToArray();
            p[1] = filters ? 9 : 0;
            var original = (int[])p.Clone();
            foreach (int slot in expected) original[slot] = 9002;
            layout.Map(p, (kind, id) => kind == ProtoKind.Item && id == 9001 ? 9002 : id);
            SequenceEqual(original, p, $"{layout} preserves counters and flags outside item references");
        }
        Check(new(ParameterKind.Station, 32), false, Enumerable.Range(0, 32).Select(i => 6 * i).ToArray());
        Check(new(ParameterKind.Storage, 2), true, 10, 11);
        Check(new(ParameterKind.Storage, 2), false);
        Check(new(ParameterKind.BattleBase, 3, 2), true, 10, 11, 12, 77, 78);
        Check(new(ParameterKind.BattleBase, 3, 2), false, 17, 18);
        Check(new(ParameterKind.Splitter), false, 5);
        Check(new(ParameterKind.Monitor), false, 14, 17);
        Check(new(ParameterKind.Marker), false, 5);
        Check(new(ParameterKind.Receiver), false, 0);
        Check(new(ParameterKind.Belt), false, 0);
        Check(default, false);
    }

    private static void BlueprintRoundTrip()
    {
        static byte[] Tail(BlueprintData data)
        {
            using var stream = new MemoryStream();
            BlueprintIdentityPatches.Export(data, new BinaryWriter(stream));
            return stream.ToArray();
        }
        DspCore.Blueprints.Register(new BuildingParameterDescriptor("mod.tag", "mod", (_, _) => null, (_, _, _) => { })
        {
            RemapIds = (p, map) => p[0] = map(ProtoKind.Tech, p[0])
        });
        var entries = new ProtoIdEntry[] { new(ProtoKind.Item, "mod", "a", 9001), new(ProtoKind.Model, "mod", "b", 1101),
            new(ProtoKind.Recipe, "mod", "r", 9011), new(ProtoKind.Signal, "mod", "s", 989), new(ProtoKind.Tech, "mod", "t", 9111),
            new(ProtoKind.Item, "mod", "unused", 9007) };
        var active = new ProtoIdSnapshot(entries);
        foreach (int invalid in new[] { -1, 0, 1 })
        {
            var malformed = new BlueprintData { buildings = [new BlueprintBuilding { inputObj = new BlueprintBuilding { index = invalid } }] };
            Reject<InvalidDataException>(() => BlueprintIdentity.Project(malformed, active));
        }
        LDB.models.dataArray = [new ModelProto { ID = 35, prefabDesc = new() { isBelt = true } }];
        var all = Enumerable.Range(0, 10010).Select(i => new BlueprintBuilding { index = i, modelIndex = 35, itemId = 2001,
            inputFromSlot = 2, inputToSlot = 3, outputToSlot = 4, outputFromSlot = 5, outputOffset = -1, inputOffset = 6,
            content = "内容 " + i, localOffset_x = i, parameters = [1001, 9001] }).ToArray();
        foreach (var b in all)
        {
            b.inputObj = all[(b.index + all.Length - 1) % all.Length];
            b.outputObj = all[(b.index + 1) % all.Length];
        }
        var source = new BlueprintData { buildings = all, icon0 = 1001 };
        Equal(0, Tail(BlueprintIdentity.Project(source, active)).Length, "vanilla, even with active mappings");
        var tagged = BuildingParameterRuntime.AppendBlocks([989, 99], [new BuildingParameterBlock("foreign.tag", [9001, 41]), new BuildingParameterBlock("mod.tag", [9111, 9001])]);
        all[2].parameters = tagged;
        True(Tail(BlueprintIdentity.Project(source, new ProtoIdSnapshot([]))).Length > 0, "tag alone");
        for (int i = 4; i < 14; i++)
        {
            all[i].itemId = 9001; all[i].modelIndex = 1101; all[i].pitch2 = 2.125f;
            all[i].parameters = [7, 9001];
        }
        all[17].localOffset_y2 = 9.5f; all[17].pitch = 1.25f; all[17].yaw2 = 27; all[17].tilt2 = 0.5f;
        all[19].recipeId = 9011; all[20].filterId = 9001;
        all[22].content = ""; all[23].parameters = null!;
        source.icon1 = 989; source.icon2 = 9001; source.icon3 = 29011; source.icon4 = 1002;
        var body = BlueprintIdentity.Project(source, active);
        var tail = Tail(body);
        True(tail.Length is > 0 and < 4096, "only ten omitted buildings and sparse edits");
        Equal(0, Tail(source).Length, "direct export unchanged");
        Equal(10000, body.buildings.Length, "safe count");
        True(body.buildings[3].outputObj == null && body.buildings[4].inputObj == null, "removed edges");
        Equal(4, body.buildings[4].index, "compact");
        Equal(0, body.icon2, "safe icon");
        SequenceEqual(new[] { 0, 99 }, body.buildings[2].parameters, "safe params");
        Equal(0, body.buildings[9].recipeId, "safe recipe");
        Equal(0, body.buildings[10].filterId, "safe filter");
        True(ReferenceEquals(all[2].parameters, tagged) && tagged[0] == 989 && all[3].outputObj == all[4] && all[14].index == 14, "caller intact");
        var corrupt = (byte[])tail.Clone(); corrupt[25] ^= 1;
        static BinaryReader Reader(byte[] bytes) => new(new MemoryStream(bytes));
        Reject<InvalidDataException>(() => BlueprintIdentity.Restore(body, Reader(corrupt), ProtoIds.Resolve));
        Reject<InvalidDataException>(() => BlueprintIdentity.Restore(body, Reader(tail), ProtoIds.Resolve));
        Equal(10000, body.buildings.Length, "atomic rollback");
        SequenceEqual(new[] { 0, 99 }, body.buildings[2].parameters, "failed restore publishes no private data");
        True(body.buildings[3].outputObj == null && body.icon2 == 0, "failed restore leaves links and icons safe");
        var shifted = body;
        var current = new ProtoIdSnapshot(entries.Select(e => e with { RuntimeId = e.RuntimeId + 1 }));
        BlueprintIdentity.Restore(shifted, Reader(tail), saved => new(saved, current));
        Equal(1102, (int)shifted.buildings[4].modelIndex, "moved model");
        Equal(9002, (int)shifted.buildings[4].itemId, "moved item");
        Equal(29012, shifted.icon3, "moved recipe signal");
        Equal(990, shifted.buildings[2].parameters[0], "moved belt signal");
        var restoredBlocks = BuildingParameterRuntime.ReadBlocks(shifted.buildings[2].parameters);
        SequenceEqual(new[] { 9001, 41 }, restoredBlocks[0].Data, "unregistered owner retains opaque data even when a number matches a moved item");
        SequenceEqual(new[] { 9112, 9001 }, restoredBlocks[1].Data, "other owner still remaps only its tech field");
        Equal((9012, 9002), ((int)shifted.buildings[19].recipeId, (int)shifted.buildings[20].filterId), "original indices after reinsertion");
        SequenceEqual(new[] { 9111, 9001 }, BuildingParameterRuntime.ReadBlocks(tagged)[1].Data, "sharing never edits the source");
        body = BlueprintIdentity.Project(source, active);
        body = WireRoundTrip(body, active);
        BlueprintIdentity.Restore(body, Reader(tail), saved =>
        {
            Equal(5, saved.Entries.Count, "only referenced identities");
            return new(saved, active);
        });
        Equal((source.icon0, source.icon1, source.icon2, source.icon3, source.icon4), (body.icon0, body.icon1, body.icon2, body.icon3, body.icon4), "icons");
        Equal(all.Length, body.buildings.Length, "restored length");
        foreach (var a in all)
        {
            var b = body.buildings[a.index];
            True(a.index == b.index && b.inputObj == body.buildings[a.inputObj!.index] && b.outputObj == body.buildings[a.outputObj!.index], "topology");
            True(a.itemId == b.itemId && a.modelIndex == b.modelIndex && a.content == b.content && a.pitch2 == b.pitch2 && a.localOffset_x == b.localOffset_x, "data");
            True(a.localOffset_x2 == b.localOffset_x2 && a.localOffset_y2 == b.localOffset_y2 && a.localOffset_z2 == b.localOffset_z2 &&
                a.pitch == b.pitch && a.tilt == b.tilt && a.yaw == b.yaw && a.yaw2 == b.yaw2 && a.tilt2 == b.tilt2, "geometry");
            True(a.recipeId == b.recipeId && a.filterId == b.filterId && a.inputFromSlot == b.inputFromSlot && a.inputToSlot == b.inputToSlot &&
                a.inputOffset == b.inputOffset && a.outputOffset == b.outputOffset && a.outputFromSlot == b.outputFromSlot && a.outputToSlot == b.outputToSlot, "slots");
            True(a.parameters == null ? b.parameters == null : a.parameters.SequenceEqual(b.parameters), "parameters");
        }
    }
}
