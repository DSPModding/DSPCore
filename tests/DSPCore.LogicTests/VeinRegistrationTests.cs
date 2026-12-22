using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void VeinRegistrationTests()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(MappingPath)!);
        File.WriteAllText(MappingPath, "Vein\tmod.a\taluminum\t20\n");
        LDB.veins.dataArray = Enumerable.Range(1, 14).Select(id => new VeinProto { ID = id, Name = "V" + id }).ToArray();

        var fractal = new VeinData { type = EVeinType.Fractal, modelIndex = 4 };
        DspCore.Bind("test.tint", ModKind.Standard).SetVeinColor(fractal.type, new Color32(1, 2, 3, 255));
        VeinRuntime.Apply();
        Equal((byte)1, VeinRuntime.ShaderColor(10)!.Value.r, "tint works without added veins");
        var crystal = new Material();
        LDB.veins.Select(10)!.ModelIndex = 4;
        var models = LDB.models.dataArray;
        LDB.models.dataArray = [new ModelProto { ID = 4, prefabDesc = new PrefabDesc { materials = [crystal] } }];
        try { VeinRuntime.ApplyMinerColorTextures(); }
        finally { LDB.models.dataArray = models; }
        Equal((byte)2, crystal.Colors[Shader.PropertyToID("_Color10")].g, "fractal tint reaches the shared crystal material");
        Equal(1, crystal.Colors.Count, "other crystal slots remain unchanged");
        False(VeinRuntime.HasCustomVeins, "a tint does not add a vein type");

        Equal(7, VeinRuntime.NextDetailVeinId(6), "vanilla coal is followed by oil");
        False(VeinRuntime.IsNormalDetailVein(7), "oil retains the highlighted row");
        False(VeinRuntime.IsRareDetailVein(7), "unobserved oil keeps its label");
        True(VeinRuntime.IsRareDetailVein(8), "unobserved fire ice keeps its rare signal");

        var a = DspCore.Bind("mod.a", ModKind.Standard);
        var b = DspCore.Bind("mod.b", ModKind.Standard);
        int callbacks = 0;
        var builder = a.CreateVein("aluminum", 1101, VeinCategory.Normal, new Color32(140, 155, 170, 255)).Name("Aluminum")
            .Description("Al").Icon("icons/aluminum", "al").MiningTime(40).MiningEffect(2).MiningAudio(120)
            .Model(modelIndex: 1, modelCount: 2).MinerModels(58, 59).CircleRadius(1.5f).ShowInSandbox(false)
            .Configure(proto => { callbacks++; proto.ID = 19; });
        False(a.TryGetVeinId("aluminum", out _), "draft is invisible");
        Equal(15, ProtoIds.GetVeinTypeCount(), "draft does not expand the published bound");
        Equal(20, builder.Register(), "saved slot is reused without requesting an ID");
        Equal(0, callbacks, "configuration waits for projection");
        Equal(21, ProtoIds.GetVeinTypeCount(), "published bound includes saved slots before projection");
        var snapshot = Veins.GetAll().Single().Descriptor;
        Equal(VeinCategory.Normal, snapshot.Category, "snapshot preserves the declared category");
        builder.Description("updated");
        Equal("Al", Veins.GetAll().Single().Descriptor.Description, "editing the builder leaves published values intact");
        Equal(20, builder.Register(), "replacement retains published theme ID");
        Equal("Al", snapshot.Description, "previous snapshot survives replacement");
        False(snapshot.ShowInSandbox, "sandbox visibility is captured");
        Equal(15, b.CreateVein("aluminum", 1102, VeinCategory.Rare, default).Name("Other").Register(), "other owner takes first free slot");
        Equal(16, b.CreateVein("zinc", 1103, VeinCategory.Normal, default).Register(), "normal ore can have a lower ID than earlier declarations");
        Equal(17, a.CreateVein("opal", 1104, VeinCategory.Rare, default).Register(), "rare ore can follow a normal ore in the ID table");
        True(a.TryGetVeinId("aluminum", out int original) && original == 20, "other mod cannot displace a returned ID");
        False(ProtoIds.TryGetVeinId("aluminum", out int ambiguous), "no arbitrary winner for a shared short key");
        Equal(0, ambiguous, "ambiguous lookup clears id");

        VeinRuntime.Apply();
        True(VeinRuntime.HasCustomVeins, "runtime applied custom veins");
        Equal((byte)3, VeinRuntime.ShaderColor(10)!.Value.b, "vanilla tint survives custom vein registration");
        Equal(21, ProtoIds.GetVeinTypeCount(), "active bound follows the highest projected vein ID");
        Equal(1, callbacks, "only the latest declaration runs during projection");
        var proto = LDB.veins.Select(20)!;
        Equal(20, proto.ID, "configuration cannot move an allocated ID");
        Equal("updated", proto.Description, "latest declaration reaches LDB");
        Equal("icons/aluminum", proto.IconPath, "icon path");
        Equal("al", proto.IconTag, "icon tag");
        Equal(40, proto.MiningTime, "mining ticks");
        Equal(2, proto.MiningEffect, "mining effect");
        Equal(120, proto.MiningAudio, "mining audio");
        Equal(1.5f, proto.CircleRadius, "circle radius");
        Equal(2, PlanetModelingManager.veinModelCounts![20], "variant count reaches planet modeling");
        Equal(0, VeinRuntime.GetMiningItem(LDB.veins.Select(19)), "detail panels skip sparse vein ID");
        Equal(1101, VeinRuntime.GetMiningItem(proto), "detail panels retain the next occupied slot");

        var normal = new List<int>();
        for (int index = 0; index < 63; index = VeinRuntime.NextPlanetNormalIndex(index))
        {
            True(normal.Count < 63, "planet normal iteration terminates");
            normal.Add(index + 1);
        }
        SequenceEqual(new[] { 1, 2, 3, 4, 5, 6, 16, 20 }, normal, "planet normal rows precede the environment rows");
        var star = new List<int>();
        for (int id = 1; id < ProtoIds.GetVeinTypeCount(); id = VeinRuntime.NextDetailVeinId(id))
        {
            True(star.Count < 63, "star iteration terminates");
            star.Add(id);
        }
        SequenceEqual(new[] { 1, 2, 3, 4, 5, 6, 16, 20, 7, 8, 9, 10, 11, 12, 13, 14, 15, 17 }, star,
            "normal vein 20 precedes oil and rare vein 15 without enumerating unused slots");
        True(VeinRuntime.IsNormalDetailVein(20), "star does not highlight custom normal ore");
        False(VeinRuntime.IsRareDetailVein(20), "unobserved normal ore keeps its label on either panel");
        False(VeinRuntime.IsNormalDetailVein(15), "star highlights custom rare ore");
        True(VeinRuntime.IsRareDetailVein(15), "unobserved custom rare ore is masked on either panel");

        void CheckProjection()
        {
            Equal(2, PlanetModelingManager.veinModelCounts![20], "invalid callback cannot publish an overflowing model span");
            foreach (var (id, product) in new[] { (15, 1102), (19, 0), (20, 1101) })
            {
                Equal(product, VeinRuntime.GetMiningItem(LDB.veins.Select(id)), "deposit details retain product by slot");
                Equal(product, PlanetModelingManager.veinProducts![id], "planet generation agrees with displayed product");
            }
            True(b.TryGetVeinId("aluminum", out var peer) && peer == 15, "reapplying A preserves B's binding");
        }
        CheckProjection();
        builder.Configure(vein => { vein.ModelCount = int.MaxValue; vein.MiningItem = 12000; }).Register();
        VeinRuntime.Apply();
        CheckProjection();

        int sink = ProtoIds.GetVeinTypeCount();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1024; i++)
        {
            sink += ProtoIds.GetVeinTypeCount();
        }
        long after = GC.GetAllocatedBytesForCurrentThread();
        Equal(before, after, "GetVeinTypeCount allocates nothing on the hot path");
        Equal(21 * 1025, sink, "published sparse bound stays stable on every read");
    }
}
