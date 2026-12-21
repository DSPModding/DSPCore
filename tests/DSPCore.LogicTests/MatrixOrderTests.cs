using System;
using System.Linq;
using System.Threading.Tasks;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void MatrixRegistryConflictTests()
    {
        Matrices.ResetForTests();
        try
        {
            var first = Matrices.Register("mod.a", 6278, 0x3366CCFFu);
            Equal(6, first.Index, "first custom matrix index");
            Equal(7, Matrices.Count, "first custom matrix count");

            // 相同颜色重复注册保持幂等；并发注册不能破坏注册表快照。
            var handles = new MatrixRegistration[8];
            Parallel.For(0, handles.Length, i =>
            {
                handles[i] = Matrices.Register("mod." + (i % 2), 6278, 0x3366CCFFu);
            });
            True(handles.All(handle => handle.Index == 6 && handle.ColorRgba == 0x3366CCFFu),
                "concurrent same-color registration returns the existing slot");
            Equal(7, Matrices.Count, "idempotent registration does not add slots");

            // 相同物品 ID 换颜色必须拒绝，不能静默丢弃新颜色。
            Reject<InvalidOperationException>(() => Matrices.Register("mod.a", 6278, 0xCC6633FFu));
            Reject<InvalidOperationException>(() => Matrices.Register("mod.b", 6278, 0xCC6633FFu));
            Equal(7, Matrices.Count, "color conflict does not add a slot");
            Equal(0x3366CCFFu, Matrices.Registry.GetColorRgba(6), "existing color is preserved");
            Equal(0x3366CCFFu, Matrices.Register("mod.a", 6278, 0x3366CCFFu).ColorRgba, "same-color handle keeps original color");

            var second = Matrices.Register("mod.a", 6279, 0xCC6633FFu);
            Equal(7, second.Index, "second custom matrix index");

            // 元数据等价只能指向原版矩阵，不能自指或指向另一个自定义矩阵。
            Reject<ArgumentException>(() => second.SetMetadataEquivalent(6279, 1));
            Reject<ArgumentException>(() => second.SetMetadataEquivalent(6278, 1));
            Reject<ArgumentException>(() => second.SetMetadataEquivalent(7777, 1));
            Reject<ArgumentOutOfRangeException>(() => second.SetMetadataEquivalent(6001, 0));
            True(!Matrices.TryGetMetadataEquivalents(6279, out _, out _), "rejected equivalence leaves no entry");

            second.SetMetadataEquivalent(6001, 2);
            True(Matrices.TryGetMetadataEquivalents(6279, out int[] baseIds, out int[] ratios)
                 && baseIds.Length == 1 && baseIds[0] == 6001 && ratios[0] == 2,
                "valid vanilla equivalence is stored");

            True(Matrices.Registry.TryBuildPropertyOverrideItems(new[] { 6279 }, new[] { 3600 }, 3600,
                    out int[] overrideIds, out int[] overrideCounts),
                "custom matrix with vanilla equivalence builds override items");
            Equal(1, overrideIds.Length, "single-level equivalence expands only to vanilla");
            Equal(6001, overrideIds[0], "equivalence target is vanilla matrix");
            Equal(7200, overrideCounts[0], "equivalence ratio applies once");
            True(Matrices.Registry.TryBuildPropertyOverrideItems(new[] { 6278 }, new[] { 3600 }, 3600,
                    out overrideIds, out overrideCounts),
                "custom matrix without equivalence keeps itself");
            Equal(6278, overrideIds[0], "unmapped custom matrix is not rewritten to another custom matrix");
        }
        finally
        {
            Matrices.ResetForTests();
        }
    }

    private static void MatrixOrderAndRuntimeCacheTests()
    {
        Matrices.ResetForTests();
        var savedIds = LabComponent.matrixIds;
        var savedTechIds = TechProto.matrixIds;
        var savedPoints = LabComponent.matrixPoints;
        var savedShader = (float[])LabComponent.matrixShaderStates.Clone();
        try
        {
            TechProto? firstTech = null;
            TechProto? secondTech = null;

            // Mod A 在 Data 阶段登记科技时，Mod B 的矩阵尚未登记。
            DspCore.Bind("mod.alpha", ModKind.Standard).Data(data =>
            {
                data.RegisterItem(new ItemProto { ID = 8801, Name = "matrix-one" });
                firstTech = data.CreateTech(new ProtoStableId("first", 9300)).Matrix(8801, 3600).Proto;
            });
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.Data);
            True(firstTech != null, "first tech registered");
            True(firstTech!.IsLabTech, "matrix tech uses a lab before matrix registration");

            // Mod B 在 DataUpdates 阶段先登记科技、再登记矩阵，制造同阶段错序。
            var beta = DspCore.Bind("mod.beta", ModKind.Standard);
            beta.DataUpdates(data =>
            {
                secondTech = data.CreateTech(new ProtoStableId("second", 9301)).Matrix(8802, 3600).Proto;
                beta.RegisterMatrix(8801, new UnityEngine.Color32(0x11, 0x22, 0x33, 0xFF)).SetMetadataEquivalent(6001, 2);
                beta.RegisterMatrix(8802, new UnityEngine.Color32(0x44, 0x55, 0x66, 0xFF));
            });
            ProtoRegistrationRuntime.ApplyPhase(CoreDataPhase.DataUpdates);
            True(secondTech != null, "second tech registered");
            True(secondTech!.IsLabTech, "same-phase matrix registration order does not affect lab selection");

            ProtoRegistrationRuntime.RebuildDerivedCaches();

            True(firstTech.IsLabTech, "Data tech reconciles after later matrix registration");
            True(secondTech.IsLabTech, "DataUpdates tech reconciles after same-phase matrix registration");
            Equal(8, LabComponent.matrixIds.Length, "lab static table includes both custom matrices");
            Equal(8, TechProto.matrixIds.Length, "tech static table includes both custom matrices");
            int[] initialIds = [6001, 6002, 6003, 6004, 6005, 6006, 8801, 8802];
            SequenceEqual(initialIds, LabComponent.matrixIds, "save slot order keeps six vanilla matrices first");
            SequenceEqual(initialIds, TechProto.matrixIds, "tech view covers both new slots");

            True(firstTech.PropertyOverrideItemArray.Length == 1
                 && firstTech.PropertyOverrideItemArray[0].id == 6001
                 && firstTech.PropertyOverrideItemArray[0].count == 7200,
                "first tech metadata cache is built during derived cache rebuild");
            True(secondTech.PropertyOverrideItemArray.Length == 1
                 && secondTech.PropertyOverrideItemArray[0].id == 8802
                 && secondTech.PropertyOverrideItemArray[0].count == 3600,
                "second tech metadata cache keeps un-equivalent custom matrix");

            // 旧 6 槽研究站：在速度、需求、插入和连廊路径前自动补齐数组并保留旧库存。
            var lab = new LabComponent
            {
                needs = new int[6],
                matrixServed = new int[6],
                matrixIncServed = new int[6]
            };
            lab.matrixServed![2] = 123;
            MatrixRuntime.EnsureResearchArrays(ref lab);
            Equal(8, lab.needs!.Length, "old six-slot needs expanded");
            Equal(8, lab.matrixServed!.Length, "old six-slot served expanded");
            Equal(8, lab.matrixIncServed!.Length, "old six-slot inc served expanded");
            Equal(123, lab.matrixServed[2], "existing stock survives expansion");
            MatrixRuntime.UpdateNeedsResearch(ref lab);
            Equal(8801, lab.needs![6], "seventh matrix is requested");
            Equal(8802, lab.needs[7], "eighth matrix is requested");

            LabComponent.matrixPoints[6] = 3600;
            LabComponent.matrixPoints[7] = 0;
            lab.matrixServed![6] = 0;
            lab.replicating = true;
            Equal(0, MatrixRuntime.ResearchSpeedLimit(ref lab, 5), "missing seventh matrix stops research");
            False(lab.replicating, "missing seventh matrix clears replicating");

            lab.matrixServed![6] = -3600;
            lab.matrixServed[7] = 36000;
            lab.replicating = true;
            Equal(0, MatrixRuntime.ResearchSpeedLimit(ref lab, 5), "negative matrix stock stops research");
            False(lab.replicating, "negative matrix stock clears replicating");

            lab.matrixServed![6] = 36000;
            lab.replicating = true;
            Equal(7, MatrixRuntime.ResearchSpeedLimit(ref lab, 5), "full custom matrix stock restores speed");

            // 等价关系变化后，已有科技的元数据缓存按版本刷新。
            beta.RegisterMatrix(8801, new UnityEngine.Color32(0x11, 0x22, 0x33, 0xFF)).SetMetadataEquivalent(6001, 4);
            ProtoRegistrationRuntime.RebuildDerivedCaches();
            True(firstTech.PropertyOverrideItemArray.Length == 1
                 && firstTech.PropertyOverrideItemArray[0].id == 6001
                 && firstTech.PropertyOverrideItemArray[0].count == 14400,
                "equivalence change refreshes existing metadata cache");

            // 后续注册的矩阵继续扩大静态表，并触发版本化派生缓存刷新。
            DspCore.Bind("mod.gamma", ModKind.Standard).RegisterMatrix(8803, new UnityEngine.Color32(0xAA, 0xBB, 0xCC, 0xFF));
            ProtoRegistrationRuntime.RebuildDerivedCaches();
            Equal(9, LabComponent.matrixIds.Length, "late matrix grows lab static table");
            Equal(9, TechProto.matrixIds.Length, "late matrix grows tech static table");
            var expectedIds = initialIds.Append(8803).ToArray();
            SequenceEqual(expectedIds, LabComponent.matrixIds, "late owner appends without reordering stock");
            SequenceEqual(expectedIds, TechProto.matrixIds, "tech cost icons use lab order");
            MatrixRuntime.EnsureResearchArrays(ref lab);
            MatrixRuntime.UpdateNeedsResearch(ref lab);
            Equal(8803, lab.needs![8], "running lab requests the late matrix");
            Equal(36000, lab.matrixServed![6], "metadata changes do not convert physical stock");
            Equal(new IDCNT(6001, 14400), firstTech.PropertyOverrideItemArray.Single(), "later rebuild cannot multiply converted cost twice");
            Equal(new IDCNT(8802, 3600), secondTech.PropertyOverrideItemArray.Single(), "sibling tech keeps independent cost");

            Matrices.ResetForTests();
            Equal(6, Matrices.Count, "reset restores vanilla matrix count");
            False(Matrices.HasCustom, "reset clears custom matrix flag");
            Equal(6, LabComponent.matrixIds.Length, "reset restores vanilla lab table");
            Equal(6, TechProto.matrixIds.Length, "reset restores vanilla tech table");
            True(firstTech.IsLabTech, "reset preserves the builder lab setting");
            True(secondTech.IsLabTech, "reset preserves lab setting on later declarations");
        }
        finally
        {
            Matrices.ResetForTests();
            LabComponent.matrixIds = savedIds;
            TechProto.matrixIds = savedTechIds;
            LabComponent.matrixPoints = savedPoints;
            LabComponent.matrixShaderStates = savedShader;
        }
    }
}
