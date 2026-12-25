using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>管理恒星巨构、接收器和星图扩展。Manages stellar structures, receivers and starmap extensions.</summary>
public static class MegaStructures
{
    /// <summary>原版戴森球的稳定键。Stable vanilla Dyson sphere key.</summary>
    public const string VanillaDysonSphereKey = "dsp:dyson_sphere";
    internal static readonly MegaStructureDescriptor Vanilla = new();
    internal static readonly Dictionary<string, MegaStructureDescriptor> Types = new(StringComparer.Ordinal) { [VanillaDysonSphereKey] = Vanilla };
    internal static volatile MegaStructureDescriptor[] Ordered = { Vanilla };
    internal static readonly Dictionary<string, (string Label, Action<bool> Change)> Toggles = new();
    internal static readonly Dictionary<string, Func<StarData, string>> Cursor = new();
    internal static int Revision;
    private static readonly Dictionary<string, IReadOnlyList<int>> StarSnapshots = new(StringComparer.Ordinal);
    private static bool snapshotCurrent;
    private static int StarSnapshotVersion = -1;
    private static int StarSnapshotCount = -1;

    /// <summary>在概览数据变化后请求重绘编辑器。Requests an editor refresh after telemetry changes.</summary>
    public static void RefreshMegaStructureEditor(this ModContext mod)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        MegaStructureRuntime.RefreshEditor();
    }

    /// <summary>注册巨构，键和旧编号须唯一。Registers a structure with a unique key and legacy ID.</summary>
    internal static void Register(MegaStructureDescriptor descriptor)
    {
        if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid) || string.IsNullOrWhiteSpace(descriptor.Key) ||
            !descriptor.Key.StartsWith(descriptor.OwnerModGuid + ":", StringComparison.Ordinal) || descriptor.Key.EndsWith(":", StringComparison.Ordinal) ||
            descriptor.MaxPerGalaxy < 0 || descriptor.LegacyTypeId < 0 || Types.ContainsKey(descriptor.Key) ||
            descriptor.LegacyTypeId.HasValue && Ordered.Any(d => d.LegacyTypeId == descriptor.LegacyTypeId) ||
            descriptor.ReceiverProducts == null || descriptor.ReceiverProducts.Any(p => p == null || p.ProductHeat <= 0 || (p.ItemId is <= 0 or >= 12000) && p.ResolveItemId == null))
            throw new ArgumentException("Invalid or duplicate structure key, legacy ID, limit or receiver product.", nameof(descriptor));
        MegaStructureSync.Initialize();
        Types.Add(descriptor.Key, descriptor);
        Ordered = Types.Values.OrderBy(x => x.Order).ThenBy(x => x.Key, StringComparer.Ordinal).ToArray();
        Revision++;
        MegaStructureRuntime.RestoreUnknown(descriptor);
    }

    /// <summary>
    /// 替换已注册巨构的接收器可选产品列表并刷新编辑器与接收器界面，便于跨模组平衡调整而无需强转数组。
    /// Replaces the receiver product list of a registered structure and refreshes UI without casting internal arrays.
    /// </summary>
    public static bool UpdateReceiverProducts(this ModContext mod,
        string key,
        Func<IReadOnlyList<MegaStructureReceiverProduct>, IReadOnlyList<MegaStructureReceiverProduct>> transform)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (transform == null) throw new ArgumentNullException(nameof(transform));
        if (string.IsNullOrWhiteSpace(key) || key == VanillaDysonSphereKey || !Types.TryGetValue(key, out var existing))
        {
            return false;
        }

        var updatedProducts = transform(existing.ReceiverProducts)?.ToArray() ?? Array.Empty<MegaStructureReceiverProduct>();
        if (updatedProducts.Any(p => p == null || p.ProductHeat <= 0 || (p.ItemId is <= 0 or >= 12000) && p.ResolveItemId == null))
        {
            throw new ArgumentException("Updated receiver products contain an invalid item ID or heat value.", nameof(transform));
        }

        var updated = existing with { ReceiverProducts = Array.AsReadOnly(updatedProducts) };
        Types[key] = updated;
        Ordered = Types.Values.OrderBy(x => x.Order).ThenBy(x => x.Key, StringComparer.Ordinal).ToArray();
        Revision++;
        MegaStructureRuntime.ReplaceDescriptor(existing, updated);
        return true;
    }

    /// <summary>按显示顺序读取所有类型。Lists all types in display order.</summary>
    public static IReadOnlyList<MegaStructureDescriptor> GetAll() => Array.AsReadOnly(Ordered);

    /// <summary>读取分配，缺失时按原版处理。Returns the assignment with vanilla fallback.</summary>
    public static MegaStructureDescriptor GetAssigned(int starIndex) => MegaStructureRuntime.At(starIndex);

    /// <summary>读取稳定键，保留缺失模组的键。Reads the stable key, preserving unavailable mods.</summary>
    public static string GetAssignedKey(int starIndex) => MegaStructureRuntime.Key(starIndex);

    /// <summary>尝试读取有效恒星上已注册的类型。Looks up a registered type on a valid star.</summary>
    public static bool TryGetAssigned(int starIndex, out MegaStructureDescriptor descriptor)
    {
        lock (MegaStructureRuntime.SnapshotGate)
        {
            descriptor = GetAssigned(starIndex);
            return (uint)starIndex < MegaStructureRuntime.Count && descriptor.Key == GetAssignedKey(starIndex);
        }
    }

    /// <summary>返回使用指定键的恒星下标只读快照，分配、读档、重置或联机同步改变结果后才重建。Returns a read-only snapshot of star indices assigned to a key, rebuilt only after assignments, loads, resets or network updates change the result.</summary>
    public static IReadOnlyList<int> GetStarsWith(string key)
    {
        lock (MegaStructureRuntime.SnapshotGate)
        {
            if (string.IsNullOrEmpty(key)) return Array.Empty<int>();
            int version = MegaStructureRuntime.StateVersion, count = MegaStructureRuntime.Count;
            if (snapshotCurrent != MegaStructureRuntime.IsCurrent || StarSnapshotVersion != version || StarSnapshotCount != count)
            {
                snapshotCurrent = MegaStructureRuntime.IsCurrent;
                StarSnapshots.Clear();
                StarSnapshotVersion = version;
                StarSnapshotCount = count;
            }
            if (StarSnapshots.TryGetValue(key, out var snapshot)) return snapshot;
            var stars = MegaStructureRuntime.StarsWith(key);
            if (stars.Length == 0) return Array.Empty<int>();
            snapshot = Array.AsReadOnly(stars);
            StarSnapshots.Add(key, snapshot);
            return snapshot;
        }
    }

    /// <summary>检查是否有恒星使用指定键，不分配内存。Tests whether any star uses a key without allocating.</summary>
    public static bool HasStarsWith(string key)
    {
        lock (MegaStructureRuntime.SnapshotGate)
        {
            if (string.IsNullOrEmpty(key)) return false;
            if (snapshotCurrent == MegaStructureRuntime.IsCurrent && StarSnapshotVersion == MegaStructureRuntime.StateVersion && StarSnapshotCount == MegaStructureRuntime.Count
                && StarSnapshots.TryGetValue(key, out var snapshot))
                return snapshot.Count > 0;
            return MegaStructureRuntime.HasStarsWith(key);
        }
    }

    /// <summary>在单机或主机分配，强制模式跳过建造条件。Assigns locally or on the host, optionally bypassing construction constraints.</summary>
    public static MegaStructureValidationResult AssignMegaStructure(this ModContext mod, int starIndex, string key, bool force = false)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return MegaStructureSync.Assign(starIndex, key, force, false);
    }

    /// <summary>向主机请求切换，单机直接执行。Requests a host change or executes it offline.</summary>
    public static MegaStructureValidationResult RequestMegaStructureAssignment(this ModContext mod, int starIndex, string key)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return RequestAssign(starIndex, key);
    }

    internal static MegaStructureValidationResult RequestAssign(int starIndex, string key) => MegaStructureSync.Assign(starIndex, key, false, true);

    /// <summary>按恒星下标以读档加载语义迁移旧类型，跳过未知编号。Migrates legacy types by star index with loading semantics, skipping unknown IDs.</summary>
    public static void ImportLegacyMegaStructureTypes(this ModContext mod, int[] legacyTypes)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (legacyTypes == null) throw new ArgumentNullException(nameof(legacyTypes));
        if (Multiplayer.IsClient) return;
        var map = Ordered.Where(x => x.LegacyTypeId.HasValue).ToDictionary(x => x.LegacyTypeId!.Value);
        for (int i = 0; i < Math.Min(legacyTypes.Length, MegaStructureRuntime.Count); i++)
            if (map.TryGetValue(legacyTypes[i], out var type)) MegaStructureRuntime.Set(i, type.Key, true, true);
    }

    /// <summary>选择接收器产品，编号零表示发电，生成器编号零表示全星球。Selects a receiver product, using zero for power or generator zero for the planet.</summary>
    public static bool RequestReceiverProduct(this ModContext mod, int planetId, int generatorId, int itemId)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return RequestReceiverProduct(planetId, generatorId, itemId);
    }

    internal static bool RequestReceiverProduct(int planetId, int generatorId, int itemId) => MegaStructureSync.Receiver(planetId, generatorId, itemId);

    /// <summary>查询发射井首选弹药，不修改库存。Resolves the preferred silo ammunition without changing inventory.</summary>
    public static int ResolveSiloAmmo(this DysonSphere sphere, int planetId, int entityId, int currentItemId) =>
        MegaStructureRuntime.Silos.Resolve(sphere ?? throw new ArgumentNullException(nameof(sphere)), entityId, currentItemId, planetId);

    /// <summary>查询弹射器弹药，规则均未命中时返回传入的当前物品，不修改库存。Resolves ejector ammunition without changing inventory, returning the current item if no rule matches.</summary>
    public static int ResolveEjectorAmmo(this DysonSphere sphere, int planetId, int entityId, int currentItemId) =>
        MegaStructureRuntime.Ejectors.Resolve(sphere ?? throw new ArgumentNullException(nameof(sphere)), entityId, currentItemId, planetId);

    /// <summary>在共享星图面板添加开关。Adds a toggle to the shared starmap panel.</summary>
    internal static void RegisterStarmapToggle(string id, string labelKey, Action<bool> change)
    {
        Toggles.Add(id, (labelKey, change ?? throw new ArgumentNullException(nameof(change))));
        Revision++;
    }

    /// <summary>登记星图悬停信息。Registers starmap hover text.</summary>
    internal static void RegisterStarmapCursorInfo(string id, Func<StarData, string> format)
    {
        Cursor.Add(id, format ?? throw new ArgumentNullException(nameof(format)));
        Revision++;
    }

    /// <summary>分配完成。Assignment completed.</summary>
    public static IDisposable OnMegaStructureAssigned(this ModContext mod, Action<DysonSphere> callback)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        Action<DysonSphere> entry = value => callback(value);
        OnAssigned += entry;
        return new SimulationSubscription(() => OnAssigned -= entry);
    }

    private static event Action<DysonSphere>? OnAssigned;
    internal static void Assigned(DysonSphere s) => Notify(OnAssigned, s);

    /// <summary>巨构移除。Structure removed.</summary>
    public static IDisposable OnMegaStructureRemoved(this ModContext mod, Action<DysonSphere> callback)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        Action<DysonSphere> entry = value => callback(value);
        OnRemoved += entry;
        return new SimulationSubscription(() => OnRemoved -= entry);
    }

    private static event Action<DysonSphere>? OnRemoved;
    internal static void Removed(DysonSphere s) => Notify(OnRemoved, s);

    /// <summary>发电计算前。Before power calculation.</summary>
    public static IDisposable OnMegaStructureBeforeGameTick(this ModContext mod, Action<DysonSphere> callback)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        Action<DysonSphere> entry = value =>
        {
            try { callback(value); }
            catch (Exception ex) { DspCore.Errors.ReportException(mod.Guid, ex); }
        };
        OnBeforeGameTick += entry;
        return new SimulationSubscription(() => OnBeforeGameTick -= entry);
    }

    private static event Action<DysonSphere>? OnBeforeGameTick;
    internal static void BeforeGameTick(DysonSphere s) => OnBeforeGameTick?.Invoke(s);

    /// <summary>球体更新后。After sphere tick.</summary>
    public static IDisposable OnMegaStructureGameTick(this ModContext mod, Action<DysonSphere, long> callback)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        Action<DysonSphere, long> entry = (first, second) =>
        {
            try { callback(first, second); }
            catch (Exception ex) { DspCore.Errors.ReportException(mod.Guid, ex); }
        };
        OnGameTick += entry;
        return new SimulationSubscription(() => OnGameTick -= entry);
    }

    private static event Action<DysonSphere, long>? OnGameTick;
    internal static void GameTick(DysonSphere s, long time) => OnGameTick?.Invoke(s, time);

    /// <summary>星系更新后。After galaxy tick.</summary>
    public static IDisposable OnMegaStructureGalaxyTick(this ModContext mod, Action<long> callback)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        Action<long> entry = value =>
        {
            try { callback(value); }
            catch (Exception ex) { DspCore.Errors.ReportException(mod.Guid, ex); }
        };
        OnGalaxyTick += entry;
        return new SimulationSubscription(() => OnGalaxyTick -= entry);
    }

    private static event Action<long>? OnGalaxyTick;
    internal static void GalaxyTick(long time) => OnGalaxyTick?.Invoke(time);

    /// <summary>恒星重置。Star reset.</summary>
    public static IDisposable OnMegaStructureReset(this ModContext mod, Action<int> callback)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        Action<int> entry = value => callback(value);
        OnReset += entry;
        return new SimulationSubscription(() => OnReset -= entry);
    }

    private static event Action<int>? OnReset;
    internal static void Reset(int index) => Notify(OnReset, index);

    private static void Notify<T>(Action<T>? handlers, T value)
    {
        if (handlers == null) return;
        foreach (Action<T> handler in handlers.GetInvocationList())
        {
            try { handler(value); }
            catch (Exception ex) { DspCore.Errors.ReportException(nameof(MegaStructures), ex); }
        }
    }

    /// <summary>编辑器目标或面板可见性变化。Editor target or panel visibility changed.</summary>
    public static IDisposable OnMegaStructureEditorStarChanged(this ModContext mod, Action<StarData?, bool> callback)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        Action<StarData?, bool> entry = (first, second) => callback(first, second);
        OnEditorStarChanged += entry;
        return new SimulationSubscription(() => OnEditorStarChanged -= entry);
    }

    private static event Action<StarData?, bool>? OnEditorStarChanged;
    internal static void EditorStarChanged(StarData? star, bool visible) => OnEditorStarChanged?.Invoke(star, visible);
}
