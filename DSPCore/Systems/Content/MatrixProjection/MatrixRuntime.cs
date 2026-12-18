using System;

namespace DSPCore;

/// <summary>
/// 研究矩阵运行时状态：同步实验室静态矩阵表，并提供热路径零分配的下标与点数映射。
/// Runtime state for research matrices: keeps lab static matrix tables in sync and provides allocation-free hot-path index and point mapping.
/// </summary>
internal static class MatrixRuntime
{
    internal const int VanillaBaseItemId = 6001;

    private static bool initialized;
    private static int appliedVersion = -1;
    private static int count = MatrixRegistry.VanillaCount;
    private static bool hasCustom;

    internal static bool HasCustom => hasCustom;

    internal static int Count => count;

    /// <summary>
    /// 确保运行时静态表与注册表一致；注册表版本未变化时只做一次整数比较。
    /// Ensures runtime static tables match the registry; performs a single integer compare when the registry version is unchanged.
    /// </summary>
    internal static void EnsureInitialized()
    {
        if (initialized && appliedVersion == Matrices.Version) return;
        Apply();
    }

    private static void Apply()
    {
        initialized = true;
        appliedVersion = Matrices.Version;
        MatrixRegistry registry = Matrices.Registry;
        count = registry.Count;
        hasCustom = registry.HasCustom;
        if (!hasCustom)
        {
            // 无自定义矩阵时不触碰原版静态表，原版路径保持原样。
            return;
        }

        int[] ids = registry.ItemIdsCopy();
        LabComponent.matrixIds = ids;
        TechProto.matrixIds = ids;
        if (LabComponent.matrixPoints == null || LabComponent.matrixPoints.Length != count)
        {
            LabComponent.matrixPoints = new int[count];
        }

        float[]? shader = LabComponent.matrixShaderStates;
        if (shader == null || shader.Length < count + 1)
        {
            var resized = new float[count + 1];
            if (shader != null) Array.Copy(shader, resized, Math.Min(shader.Length, resized.Length));
            LabComponent.matrixShaderStates = resized;
            shader = resized;
        }

        for (int i = 7; i <= count; i++)
        {
            if (shader[i] == 0f) shader[i] = shader[MatrixRegistry.VanillaCount];
        }
    }

    internal static bool TryGetColorRgba(int index, out uint rgba)
    {
        rgba = 0u;
        if (!hasCustom || index < MatrixRegistry.VanillaCount || index >= count) return false;
        rgba = Matrices.Registry.GetColorRgba(index);
        return true;
    }

    internal static int MatrixIndexOrDelta(int itemId, int baseItemId)
    {
        EnsureInitialized();
        return Matrices.Registry.IndexOrDelta(itemId, baseItemId);
    }

    internal static int ShaderDelta(int itemId, int baseItemId)
    {
        EnsureInitialized();
        return Matrices.Registry.ShaderDelta(itemId, baseItemId);
    }

    internal static int NormalizeInsertItemId(int itemId)
    {
        EnsureInitialized();
        return Matrices.Registry.NormalizeInsertItemId(itemId);
    }

    internal static int MatrixCount()
    {
        EnsureInitialized();
        return count;
    }

    internal static int ProductShaderSlot(int productItemId)
    {
        EnsureInitialized();
        // GameTickLabProduceMode 直接用返回值索引 matrixShaderStates，普通产物使用空闲状态。
        return Matrices.TryGetIndex(productItemId, out int index) ? index + 1 : 0;
    }

    internal static int EffectCubeIndex(int itemId, int baseItemId)
    {
        EnsureInitialized();
        return Matrices.Registry.EffectCubeIndex(itemId, baseItemId, 16);
    }

    /// <summary>
    /// 规范化研究模式实验室的矩阵库存数组长度，保留已有库存。
    /// Normalizes research-mode lab matrix stock array lengths while preserving existing stock.
    /// </summary>
    internal static void EnsureResearchArrays(ref LabComponent lab)
    {
        if (!hasCustom) return;
        lab.needs = EnsureLength(lab.needs, count);
        lab.matrixServed = EnsureLength(lab.matrixServed, count);
        lab.matrixIncServed = EnsureLength(lab.matrixIncServed, count);
    }

    private static int[]? EnsureLength(int[]? source, int length)
    {
        if (source == null) return null;
        if (source.Length == length) return source;
        var resized = new int[length];
        Array.Copy(source, resized, Math.Min(source.Length, length));
        return resized;
    }

    internal static void UpdateNeedsResearch(ref LabComponent lab)
    {
        int[]? needs = lab.needs;
        int[]? served = lab.matrixServed;
        int[]? ids = LabComponent.matrixIds;
        if (needs == null || served == null || ids == null) return;
        int length = needs.Length;
        if (served.Length < length) length = served.Length;
        if (ids.Length < length) length = ids.Length;
        for (int i = 0; i < length; i++) needs[i] = served[i] < 36000 ? ids[i] : 0;
        for (int i = length; i < needs.Length; i++) needs[i] = 0;
    }

    /// <summary>
    /// 按当前科技全部矩阵点数计算研究速度上限；任一矩阵断供时停止复制并返回 0。
    /// Computes the research speed limit across all current tech matrix points; stops replication and returns 0 when any matrix is missing.
    /// </summary>
    internal static int ResearchSpeedLimit(ref LabComponent lab, float researchSpeed)
    {
        int speed = (int)(researchSpeed + 2f);
        int[]? points = LabComponent.matrixPoints;
        int[]? served = lab.matrixServed;
        if (points == null || served == null) return speed;
        int length = points.Length < served.Length ? points.Length : served.Length;
        for (int i = 0; i < length; i++)
        {
            int point = points[i];
            if (point <= 0) continue;
            int available = served[i] / point;
            if (available >= speed) continue;
            speed = available;
            if (speed != 0) continue;
            lab.replicating = false;
            return 0;
        }
        return speed;
    }

    /// <summary>
    /// 把实验室库存中的多余矩阵转给下一个实验室，覆盖全部已注册矩阵下标。
    /// Transfers surplus lab matrix stock to the next lab across all registered matrix indices.
    /// </summary>
    internal static void TransferMatrixToNext(LabComponent[]? labPool, ref LabComponent lab)
    {
        int nextLabId = lab.nextLabId;
        if (labPool == null || nextLabId <= 0 || nextLabId >= labPool.Length) return;
        ref LabComponent next = ref labPool[nextLabId];
        int[]? served = lab.matrixServed;
        int[]? incServed = lab.matrixIncServed;
        int[]? nextServed = next.matrixServed;
        int[]? nextInc = next.matrixIncServed;
        int[]? nextNeeds = next.needs;
        int[]? ids = LabComponent.matrixIds;
        if (served == null || incServed == null || nextServed == null || nextInc == null || nextNeeds == null || ids == null) return;
        int length = served.Length;
        if (incServed.Length < length) length = incServed.Length;
        if (nextServed.Length < length) length = nextServed.Length;
        if (nextInc.Length < length) length = nextInc.Length;
        if (nextNeeds.Length < length) length = nextNeeds.Length;
        if (ids.Length < length) length = ids.Length;
        for (int i = 0; i < length; i++)
        {
            if (nextNeeds[i] != ids[i] || served[i] < 7200) continue;
            int amount = (served[i] - 7200) / 3600 * 3600;
            if (amount > 36000) amount = 36000;
            int inc = SplitInc(ref served[i], ref incServed[i], amount);
            nextInc[i] += inc;
            nextServed[i] += amount;
        }
    }

    private static int SplitInc(ref int n, ref int m, int p)
    {
        int num = m / n;
        int num2 = m - num * n;
        n -= p;
        num2 -= n;
        num = num2 > 0 ? num * p + num2 : num * p;
        m -= num;
        return num;
    }

    /// <summary>
    /// 为含自定义矩阵的科技生成元数据等价物品列表。
    /// Builds the metadata-equivalent item list for a tech that contains custom matrices.
    /// </summary>
    internal static void ApplyPropertyOverrideItems(TechProto proto)
    {
        if (proto == null || proto.Items == null || proto.ItemPoints == null) return;
        if (proto.PropertyOverrideItemArray != null && proto.PropertyOverrideItemArray.Length > 0) return;
        if (!Matrices.Registry.TryBuildPropertyOverrideItems(proto.Items, proto.ItemPoints, proto.GetHashNeeded(proto.Level), out int[] ids, out int[] counts))
        {
            return;
        }

        var array = new IDCNT[ids.Length];
        for (int i = 0; i < ids.Length; i++) array[i] = new IDCNT(ids[i], counts[i]);
        proto.PropertyOverrideItemArray = array;
    }
}
