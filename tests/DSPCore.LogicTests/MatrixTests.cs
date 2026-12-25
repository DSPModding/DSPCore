using System;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void MatrixTests()
    {
        Matrices.ResetForTests();

        // 原版 6 矩阵：无注册时下标与总数保持原版。
        MatrixCheck(Matrices.Count == 6, "vanilla count is 6");
        MatrixCheck(!Matrices.HasCustom, "vanilla has no custom matrices");
        for (int i = 0; i < 6; i++)
        {
            int vanillaId = 6001 + i;
            MatrixCheck(Matrices.TryGetIndex(vanillaId, out int index) && index == i, $"vanilla matrix {vanillaId} maps to {i}");
            MatrixCheck(Matrices.TryGetItemId(i, out int resolvedId) && resolvedId == vanillaId, $"vanilla index {i} maps back to {vanillaId}");
        }
        MatrixCheck(!Matrices.TryGetIndex(6278, out _), "unregistered item is not a matrix");
        MatrixCheck(Matrices.Registry.IndexOrDelta(6003, 6001) == 2, "vanilla index-or-delta keeps delta");
        MatrixCheck(Matrices.Registry.ShaderDelta(6006, 6001) == 5, "vanilla shader delta keeps 5");
        MatrixCheck(Matrices.Registry.NormalizeInsertItemId(6001) == 6001, "vanilla insert id unchanged");
        MatrixCheck(Matrices.Registry.EffectCubeIndex(6004, 6001, 16) == 3, "vanilla effect cube index");
        MatrixCheck(!Matrices.Registry.TryBuildPropertyOverrideItems(new[] { 6001, 6006 }, new[] { 3600, 3600 }, 3600, out _, out _),
            "vanilla tech skips property override generation");

        // 8 矩阵：两个非连续 ID（创世式 6278/6279）。
        MatrixRegistration bose = Matrices.Register("test.mod", 6278, 0x3366CCFFu);
        MatrixRegistration dissipate = Matrices.Register("test.mod", 6279, 0xCC6633FFu);
        MatrixCheck(Matrices.Count == 8, "count is 8 after two custom matrices");
        MatrixCheck(Matrices.HasCustom, "custom matrices registered");
        MatrixCheck(bose.Index == 6 && dissipate.Index == 7, "custom indices allocated after vanilla");
        MatrixCheck(Matrices.TryGetIndex(6278, out int boseIndex) && boseIndex == 6, "non-contiguous id 6278 maps to 6");
        MatrixCheck(Matrices.TryGetIndex(6279, out int dissipateIndex) && dissipateIndex == 7, "non-contiguous id 6279 maps to 7");
        MatrixCheck(Matrices.GetItemId(6) == 6278 && Matrices.GetItemId(7) == 6279, "custom index maps back to item id");
        MatrixCheck(!Matrices.TryGetIndex(6007, out _), "contiguous placeholder id is not registered");
        MatrixCheck(Matrices.Registry.IndexOrDelta(6278, 6001) == 6, "custom index-or-delta resolves index");
        MatrixCheck(Matrices.Registry.ShaderDelta(6279, 6001) == 5, "custom shader delta saturates at 5");
        MatrixCheck(Matrices.Registry.NormalizeInsertItemId(6007) < 6001, "unregistered item cannot alias custom slot 6");
        MatrixCheck(Matrices.Registry.NormalizeInsertItemId(6279) == 6008, "custom insert id normalizes to slot delta");
        MatrixCheck(Matrices.Registry.EffectCubeIndex(6278, 6001, 16) == 6, "custom effect cube index");

        // 重复注册保持幂等，不增加槽位。
        MatrixRegistration duplicate = Matrices.Register("test.mod", 6278, 0x3366CCFFu);
        MatrixCheck(duplicate.Index == 6 && Matrices.Count == 8, "duplicate registration is idempotent");

        // 9 矩阵：第三个非连续 ID（奇点式 6280）。
        MatrixRegistration singularity = Matrices.Register("test.mod", 6280, 0xAA33CCFFu);
        MatrixCheck(Matrices.Count == 9, "count is 9 after three custom matrices");
        MatrixCheck(singularity.Index == 8 && Matrices.TryGetIndex(6280, out int singularityIndex) && singularityIndex == 8,
            "non-contiguous id 6280 maps to 8");
        MatrixCheck(!Matrices.TryGetItemId(-1, out _) && !Matrices.TryGetItemId(Matrices.Count, out _), "invalid matrix index has no item");
        MatrixCheck(Matrices.GetItemId(9) == 0, "out-of-range index returns 0");

        // 元数据等价：单基础矩阵、多基础矩阵与倍率累加。
        bose.SetMetadataEquivalent(6001, 2).SetMetadataEquivalent(6002, 1);
        dissipate.SetMetadataEquivalent(6003, 1);
        MatrixCheck(Matrices.TryGetMetadataEquivalents(6278, out int[] baseIds, out int[] ratios)
                    && baseIds.Length == 2 && baseIds[0] == 6001 && ratios[0] == 2 && baseIds[1] == 6002 && ratios[1] == 1,
            "metadata equivalents preserve order and ratios");
        bose.SetMetadataEquivalent(6001, 3);
        MatrixCheck(Matrices.TryGetMetadataEquivalents(6278, out baseIds, out ratios) && ratios[0] == 3 && baseIds.Length == 2,
            "repeated base matrix replaces ratio");
        bose.SetMetadataEquivalent(6001, 2);
        MatrixCheck(!Matrices.TryGetMetadataEquivalents(6280, out _, out _), "custom matrix without equivalents reports false");

        // 元数据等价在科技属性覆盖物品上的聚合结果。
        long hashNeeded = 3600;
        int[] techItems = { 6001, 6278, 6280 };
        int[] itemPoints = { 3600, 7200, 3600 };
        bool built = Matrices.Registry.TryBuildPropertyOverrideItems(techItems, itemPoints, hashNeeded, out int[] overrideIds, out int[] overrideCounts);
        MatrixCheck(built && overrideIds.Length == 3, "property override list built");
        MatrixCheck(overrideIds[0] == 6001 && overrideCounts[0] == 3600 + 7200 * 2, "base matrix count accumulates equivalent contribution");
        MatrixCheck(overrideIds[1] == 6002 && overrideCounts[1] == 7200, "second equivalent base matrix receives ratio count");
        MatrixCheck(overrideIds[2] == 6280 && overrideCounts[2] == 3600, "custom matrix without equivalents keeps itself");

        Matrices.Registry.TryBuildPropertyOverrideItems(techItems, itemPoints, long.MaxValue, out _, out overrideCounts);
        Equal(int.MaxValue, overrideCounts[0], "large hashes and combined metadata ratios saturate without wrapping");

        // 效果立方槽位在超出立方数量时回退到元数据等价基础矩阵。
        MatrixCheck(Matrices.Registry.EffectCubeIndex(6278, 6001, 6) == 0, "effect cube index falls back to equivalent base slot");
        MatrixCheck(Matrices.Registry.EffectCubeIndex(6280, 6001, 6) == 0, "effect cube index clamps when no equivalent fits");

        Reject<ArgumentOutOfRangeException>(() => bose.SetShaderState(float.NaN));
        bose.SetShaderState(0.75f).SetShaderState(0.75f);
        Reject<InvalidOperationException>(() => duplicate.SetShaderState(0.5f));
        dissipate.SetShaderState(0f);
        MatrixLabStocks();
        var factory = new FactorySystem { factory = new PlanetFactory { entityPool = [default, new() { id = 1, labId = 2, modelIndex = 1001 }] } };
        var lab = new LabComponent { id = 2, entityId = 1 };
        var mod = DspCore.Bind("test.mod", ModKind.Standard);
        Reject<ArgumentOutOfRangeException>(() => mod.SetResearchSpeedMultiplier(2048, 2));
        Reject<ArgumentOutOfRangeException>(() => mod.SetResearchSpeedMultiplier(1001, float.NaN));
        mod.SetResearchSpeedMultiplier(1001, 1.5f);
        Reject<InvalidOperationException>(() => mod.SetResearchSpeedMultiplier(1001, 2f));
        Equal(6f, Matrices.ResearchSpeed(4f, factory, ref lab), "model scales research before stock limit");
        Equal(100000f, Matrices.ResearchSpeed(80000f, factory, ref lab), "scale saturates instead of dropping to 1x");
        Equal(120000f, Matrices.ResearchSpeed(120000f, factory, ref lab), "existing boosts above the cap survive");
        lab.id = 3;
        Equal(4f, Matrices.ResearchSpeed(4f, factory, ref lab), "stale lab id leaves speed unchanged");

        // 上限与非法输入。
        Matrices.Register("test.mod", 7001, 0xFFFFFFFFu);
        Matrices.Register("test.mod", 7002, 0xFFFFFFFFu);
        Matrices.Register("test.mod", 7003, 0xFFFFFFFFu);
        MatrixCheck(Matrices.Count == 12, "count reaches supported maximum");
        bool threw = false;
        try { Matrices.Register("test.mod", 7004, 0xFFFFFFFFu); }
        catch (InvalidOperationException) { threw = true; }
        MatrixCheck(threw, "exceeding maximum matrix count throws");
        threw = false;
        try { bose.SetMetadataEquivalent(7777, 1); }
        catch (ArgumentException) { threw = true; }
        MatrixCheck(threw, "unknown base matrix throws");
        threw = false;
        try { Matrices.Register("test.mod", 0, 0xFFFFFFFFu); }
        catch (ArgumentOutOfRangeException) { threw = true; }
        MatrixCheck(threw, "non-positive item id throws");

        // 复位回到原版 6 矩阵。
        Matrices.ResetForTests();
        MatrixCheck(Matrices.Count == 6 && !Matrices.HasCustom, "reset restores vanilla state");
        MatrixCheck(!Matrices.TryGetIndex(6278, out _), "reset clears custom indices");
    }

    private static void MatrixLabStocks()
    {
        var ids = LabComponent.matrixIds;
        var points = LabComponent.matrixPoints;
        var originalShader = LabComponent.matrixShaderStates;
        var shader = (float[])originalShader.Clone();
        try
        {
            MatrixRuntime.EnsureInitialized();
            False(ReferenceEquals(ids, LabComponent.matrixIds), "matrix projection owns its item table");
            Equal(9, LabComponent.matrixIds.Length, "lab slots");
            Equal(0.75f, LabComponent.matrixShaderStates[7], "declared shader state");
            Equal(0f, LabComponent.matrixShaderStates[8], "explicit zero state");
            False(ReferenceEquals(originalShader, LabComponent.matrixShaderStates), "custom shader slots must not overwrite the original table");
            Equal(1, MatrixRuntime.ProductShaderSlot(6001), "vanilla product shader");
            Equal(9, MatrixRuntime.ProductShaderSlot(6280), "sparse product shader");
            Equal(0, MatrixRuntime.ProductShaderSlot(1001), "non-matrix product below base ID");
            Equal(0, MatrixRuntime.ProductShaderSlot(9000), "non-matrix product above shader table");
            Equal(0, MatrixRuntime.ProductShaderSlot(6007), "non-matrix product cannot alias a custom shader");
            Equal(6280, TechProto.matrixIds[8], "tech cache follows lab slots");
            var labs = new LabComponent[2];
            for (int i = 0; i < labs.Length; i++)
            {
                labs[i] = new LabComponent { needs = new int[6], matrixServed = new int[6], matrixIncServed = new int[6] };
                labs[i].matrixServed![2] = 123;
                MatrixRuntime.EnsureResearchArrays(ref labs[i]);
                Equal(123, labs[i].matrixServed![2], "stock survives growth");
                MatrixRuntime.UpdateNeedsResearch(ref labs[i]);
                Equal(6280, labs[i].needs![8], "new slots request real item IDs");
            }
            labs[0].nextLabId = 1;
            labs[0].replicating = true;
            LabComponent.matrixPoints[8] = 3600;
            Equal(0, MatrixRuntime.ResearchSpeedLimit(ref labs[0], 5), "missing ninth matrix stops research");
            False(labs[0].replicating, "lab stopped");
            labs[0].matrixServed![8] = 18000;
            labs[0].matrixIncServed![8] = 36000;
            MatrixRuntime.TransferMatrixToNext(labs, ref labs[0]);
            Equal(7200, labs[0].matrixServed![8], "reserve two cubes");
            Equal(10800, labs[1].matrixServed![8], "transfer whole cubes");
            Equal(14400, labs[0].matrixIncServed![8], "two retained cubes keep their two points each");
            Equal(21600, labs[1].matrixIncServed![8], "three cubes carry their spray points upstairs");
            Equal(2, MatrixRuntime.ResearchSpeedLimit(ref labs[0], 5), "stock limits lab speed");
            var tech = new TechProto { Items = [6278], ItemPoints = [3600], HashNeeded = 1000000 };
            MatrixRuntime.ApplyPropertyOverrideItems(tech);
            Equal(new IDCNT(6001, 2000000), tech.PropertyOverrideItemArray[0], "use 64-bit metadata arithmetic");
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 512; i++)
            {
                MatrixRuntime.UpdateNeedsResearch(ref labs[0]);
                MatrixRuntime.ResearchSpeedLimit(ref labs[0], 5);
                MatrixRuntime.TransferMatrixToNext(labs, ref labs[0]);
                MatrixRuntime.NormalizeInsertItemId(6280);
            }
            Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before, "lab steady state allocations");
            Equal(7200, labs[0].matrixServed![8], "repeated transfers cannot drain reserve");
            Equal(10800, labs[1].matrixServed![8], "recipient cannot collect a second time");
            Equal(36000, labs[0].matrixIncServed![8] + labs[1].matrixIncServed![8], "spray conserved over idle ticks");
            Equal(123, labs[0].matrixServed![2], "vanilla partial cube stays in source");
        }
        finally
        {
            LabComponent.matrixIds = TechProto.matrixIds = ids;
            LabComponent.matrixPoints = points;
            LabComponent.matrixShaderStates = shader;
        }
    }

    private static void MatrixCheck(bool condition, string message)
    {
        if (condition) return;
        throw new InvalidOperationException("Matrix test failed: " + message);
    }
}
