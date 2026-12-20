using System;
using System.Collections.Generic;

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

    private static bool capturedVanilla;
    private static int[]? vanillaLabMatrixIds;
    private static int[]? vanillaTechMatrixIds;
    private static int[]? vanillaMatrixPoints;
    private static float[]? vanillaMatrixShaderStates;

    private sealed class TrackedLabTech
    {
        internal TechProto Proto = null!;
        internal bool OriginalIsLabTech;
        internal bool LastAppliedIsLabTech;
        internal bool Manual;
    }

    private static readonly object TrackedTechSync = new object();
    private static readonly List<TrackedLabTech> TrackedLabTechs = new List<TrackedLabTech>();
    private static readonly List<TechProto> GeneratedPropertyOverrides = new List<TechProto>();

    internal static bool HasCustom => hasCustom;

    internal static int Count => count;

    private static readonly Dictionary<ItemProto, float> ResearchSpeeds = new();
    internal static float[]? ItemResearchSpeeds { get; private set; }

    internal static void DeclareResearchSpeed(ItemProto item, float multiplier)
    {
        if (!(multiplier > 0) || float.IsInfinity(multiplier)) throw new ArgumentOutOfRangeException(nameof(multiplier));
        if (ResearchSpeeds.TryGetValue(item, out float previous) && previous != multiplier)
            throw new InvalidOperationException($"Research speed already declared for item {item.ID}.");
        ResearchSpeeds[item] = multiplier;
    }

    // Only the registered object can claim the final ID, even if another mod reused its preferred ID.
    private static void RebuildResearchSpeeds()
    {
        if (ResearchSpeeds.Count == 0) return;
        var rates = new float[StableProtoIdRuntime.MaxVanillaProtoId + 1];
        foreach (var entry in ResearchSpeeds)
        {
            int id = entry.Key.ID;
            if (id > 0 && id < rates.Length && LDB.items?.Select(id) == entry.Key) rates[id] = entry.Value;
        }
        ItemResearchSpeeds = rates;
    }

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
        count = ids.Length;
        hasCustom = count > MatrixRegistry.VanillaCount;
        if (!hasCustom) return;

        if (!capturedVanilla)
        {
            vanillaLabMatrixIds = LabComponent.matrixIds;
            vanillaTechMatrixIds = TechProto.matrixIds;
            vanillaMatrixPoints = LabComponent.matrixPoints;
            vanillaMatrixShaderStates = LabComponent.matrixShaderStates;
            capturedVanilla = true;
        }

        LabComponent.matrixIds = ids;
        TechProto.matrixIds = ids;
        if (LabComponent.matrixPoints == null || LabComponent.matrixPoints.Length != count)
        {
            var resizedPoints = new int[count];
            if (LabComponent.matrixPoints != null)
            {
                Array.Copy(LabComponent.matrixPoints, resizedPoints, Math.Min(LabComponent.matrixPoints.Length, resizedPoints.Length));
            }
            LabComponent.matrixPoints = resizedPoints;
        }

        var source = LabComponent.matrixShaderStates;
        var shader = new float[Math.Max(source?.Length ?? 0, count + 1)];
        if (source != null) Array.Copy(source, shader, source.Length);
        registry.ApplyShaderStates(shader, count);
        LabComponent.matrixShaderStates = shader;

        ReconcileLabTechs();
        RefreshGeneratedPropertyOverrides();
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
    /// 解析矩阵窗口缓存的配方，矩阵物品原型缺失时返回空而不抛出异常。
    /// Resolves the recipe for a lab-window matrix cache slot, returning null instead of throwing when the matrix item proto is missing.
    /// </summary>
    internal static RecipeProto? GetMatrixRecipe(ItemProto? proto) => proto?.maincraft;

    /// <summary>
    /// 在实体携带的实验室上按需补齐矩阵库存数组，覆盖晚注册到下次 Tick/Import 之间的窗口。
    /// Expands matrix stock arrays on the entity's lab on demand, covering late registrations before the next Tick/Import.
    /// </summary>
    internal static void EnsureEntityLabResearchArrays(PlanetFactory? factory, int entityId)
    {
        if (factory == null || factory.entityPool == null || entityId <= 0 || entityId >= factory.entityPool.Length) return;
        if (factory.entityPool[entityId].id != entityId) return;
        int labId = factory.entityPool[entityId].labId;
        FactorySystem? factorySystem = factory.factorySystem;
        if (factorySystem?.labPool == null || labId <= 0 || labId >= factorySystem.labPool.Length) return;
        ref LabComponent lab = ref factorySystem.labPool[labId];
        if (lab.id == labId) EnsureResearchArrays(ref lab);
    }

    /// <summary>
    /// 规范化研究模式实验室的矩阵库存数组长度，保留已有库存。
    /// Normalizes research-mode lab matrix stock array lengths while preserving existing stock.
    /// </summary>
    internal static void EnsureResearchArrays(ref LabComponent lab)
    {
        EnsureInitialized();
        if (!hasCustom || lab.matrixServed == null) return;
        lab.needs = EnsureLength(lab.needs, count);
        lab.matrixServed = EnsureLength(lab.matrixServed, count);
        lab.matrixIncServed = EnsureLength(lab.matrixIncServed ?? new int[count], count);
    }

    /// <summary>
    /// 在研究站插入矩阵前补齐库存数组，并返回扩容后的已服务矩阵数组。
    /// Ensures research lab stock arrays before matrix insertion and returns the expanded served array.
    /// </summary>
    internal static int[]? EnsureResearchArraysAndGetServed(ref LabComponent lab)
    {
        EnsureResearchArrays(ref lab);
        return lab.matrixServed;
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
        EnsureResearchArrays(ref lab);
        int[]? needs = lab.needs;
        int[]? served = lab.matrixServed;
        int[]? ids = LabComponent.matrixIds;
        if (needs == null || served == null || ids == null) return;
        int length = count;
        if (needs.Length < length) length = needs.Length;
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
        EnsureResearchArrays(ref lab);
        int speed = (int)(researchSpeed + 2f);
        int[]? points = LabComponent.matrixPoints;
        int[]? served = lab.matrixServed;
        if (points == null || served == null) return speed;
        int length = count;
        if (points.Length < length) length = points.Length;
        if (served.Length < length) length = served.Length;
        int[]? ids = LabComponent.matrixIds;
        if (ids != null && ids.Length < length) length = ids.Length;
        for (int i = 0; i < length; i++)
        {
            int point = points[i];
            if (point <= 0) continue;
            int available = served[i] / point;
            if (available <= 0)
            {
                lab.replicating = false;
                return 0;
            }
            if (available >= speed) continue;
            speed = available;
        }
        return speed;
    }

    /// <summary>
    /// 把实验室库存中的多余矩阵转给下一个实验室，覆盖全部已注册矩阵下标。
    /// Transfers surplus lab matrix stock to the next lab across all registered matrix indices.
    /// </summary>
    internal static void TransferMatrixToNext(LabComponent[]? labPool, ref LabComponent lab)
    {
        EnsureResearchArrays(ref lab);
        int nextLabId = lab.nextLabId;
        if (labPool == null || nextLabId <= 0 || nextLabId >= labPool.Length) return;
        ref LabComponent next = ref labPool[nextLabId];
        EnsureResearchArrays(ref next);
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
        EnsureInitialized();
        RefreshPropertyOverrideItems(proto);
    }

    internal static void TrackLabTech(TechProto proto)
    {
        if (proto == null) return;
        lock (TrackedTechSync)
        {
            for (int i = 0; i < TrackedLabTechs.Count; i++)
            {
                if (ReferenceEquals(TrackedLabTechs[i].Proto, proto)) return;
            }
            TrackedLabTechs.Add(new TrackedLabTech
            {
                Proto = proto,
                OriginalIsLabTech = proto.IsLabTech,
                LastAppliedIsLabTech = proto.IsLabTech
            });
        }
    }

    private static void ReconcileLabTechs()
    {
        lock (TrackedTechSync)
        {
            for (int i = 0; i < TrackedLabTechs.Count; i++)
            {
                TrackedLabTech entry = TrackedLabTechs[i];
                if (entry.Manual) continue;
                if (entry.Proto.IsLabTech != entry.LastAppliedIsLabTech)
                {
                    entry.Manual = true;
                    continue;
                }
                bool desired = entry.Proto.Items != null && Array.Exists(entry.Proto.Items, item => Matrices.TryGetIndex(item, out _));
                if (entry.Proto.IsLabTech != desired) entry.Proto.IsLabTech = desired;
                entry.LastAppliedIsLabTech = desired;
            }
        }
    }

    private static void RefreshPropertyOverrideItems(TechProto? proto)
    {
        if (proto == null || proto.Items == null || proto.ItemPoints == null) return;
        lock (TrackedTechSync)
        {
            int trackedIndex = -1;
            for (int i = 0; i < GeneratedPropertyOverrides.Count; i++)
            {
                if (!ReferenceEquals(GeneratedPropertyOverrides[i], proto)) continue;
                trackedIndex = i;
                break;
            }
            if (trackedIndex < 0 && proto.PropertyOverrideItemArray != null && proto.PropertyOverrideItemArray.Length > 0)
            {
                return;
            }

            bool built = Matrices.Registry.TryBuildPropertyOverrideItems(
                proto.Items, proto.ItemPoints, proto.GetHashNeeded(proto.Level), out int[] ids, out int[] counts);
            if (built)
            {
                var array = new IDCNT[ids.Length];
                for (int i = 0; i < ids.Length; i++) array[i] = new IDCNT(ids[i], counts[i]);
                proto.PropertyOverrideItemArray = array;
                if (trackedIndex < 0) GeneratedPropertyOverrides.Add(proto);
            }
            else if (trackedIndex >= 0)
            {
                proto.PropertyOverrideItemArray = Array.Empty<IDCNT>();
                GeneratedPropertyOverrides.RemoveAt(trackedIndex);
            }
        }
    }

    private static void RefreshGeneratedPropertyOverrides()
    {
        TechProto[] snapshot;
        lock (TrackedTechSync)
        {
            if (GeneratedPropertyOverrides.Count == 0) return;
            snapshot = GeneratedPropertyOverrides.ToArray();
        }
        for (int i = 0; i < snapshot.Length; i++) RefreshPropertyOverrideItems(snapshot[i]);
    }

    private static void RefreshAllPropertyOverrides()
    {
        var techs = LDB.techs?.dataArray;
        if (techs != null)
        {
            for (int i = 0; i < techs.Length; i++) RefreshPropertyOverrideItems(techs[i]);
        }
        RefreshGeneratedPropertyOverrides();
    }

    /// <summary>
    /// 在派生缓存重建阶段同步矩阵静态表、实验室科技标记与元数据覆盖物品缓存。
    /// Synchronizes matrix static tables, lab-tech flags, and metadata override caches during derived-cache rebuilds.
    /// </summary>
    internal static void RefreshDerivedCaches()
    {
        RebuildResearchSpeeds();
        EnsureInitialized();
        ReconcileLabTechs();
        RefreshAllPropertyOverrides();
    }

    internal static void ResetForTests()
    {
        ResearchSpeeds.Clear();
        ItemResearchSpeeds = null;
        lock (TrackedTechSync)
        {
            for (int i = 0; i < TrackedLabTechs.Count; i++)
            {
                TrackedLabTech entry = TrackedLabTechs[i];
                if (!entry.Manual) entry.Proto.IsLabTech = entry.OriginalIsLabTech;
            }
            TrackedLabTechs.Clear();
            for (int i = 0; i < GeneratedPropertyOverrides.Count; i++)
            {
                GeneratedPropertyOverrides[i].PropertyOverrideItemArray = Array.Empty<IDCNT>();
            }
            GeneratedPropertyOverrides.Clear();
        }

        if (capturedVanilla)
        {
            if (vanillaLabMatrixIds != null) LabComponent.matrixIds = vanillaLabMatrixIds;
            if (vanillaTechMatrixIds != null) TechProto.matrixIds = vanillaTechMatrixIds;
            if (vanillaMatrixPoints != null) LabComponent.matrixPoints = vanillaMatrixPoints;
            if (vanillaMatrixShaderStates != null) LabComponent.matrixShaderStates = vanillaMatrixShaderStates;
            capturedVanilla = false;
        }

        initialized = false;
        appliedVersion = -1;
        count = MatrixRegistry.VanillaCount;
        hasCustom = false;
    }
}
