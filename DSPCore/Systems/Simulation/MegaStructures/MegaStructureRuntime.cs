using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

internal static class MegaStructureRuntime
{
    private static GameData? current;
    private static readonly HashSet<int> assigning = new();
    private static bool clearing;
    private static MegaStructureDescriptor?[] slots = Array.Empty<MegaStructureDescriptor?>();
    private static readonly Dictionary<int, string> unknown = new();
    internal static readonly AmmoRoute Silos = new();
    internal static readonly AmmoRoute Ejectors = new();
    internal static int Count => GameMain.data?.galaxy?.starCount ?? 0;
    private static int stateVersion;
    internal static int Version { get; private set; }
    internal static int StateVersion => stateVersion;
    internal static bool IsCurrent => ReferenceEquals(current, GameMain.data);
    internal static void RefreshEditor() => Version++;

    internal static MegaStructureDescriptor At(int index) =>
        (uint)index < slots.Length && IsCurrent ? slots[index] ?? MegaStructures.Vanilla : MegaStructures.Vanilla;

    internal static string Key(int index) => IsCurrent && unknown.TryGetValue(index, out var key) ? key : At(index).Key;

    internal static int[] StarsWith(string key)
    {
        int count = Count;
        int[] result = Array.Empty<int>();
        int found = 0;
        for (int i = 0; i < count; i++)
        {
            if (Key(i) != key) continue;
            if (found == result.Length) Array.Resize(ref result, found == 0 ? 4 : found * 2);
            result[found++] = i;
        }
        if (found != result.Length) Array.Resize(ref result, found);
        return result;
    }

    internal static bool HasStarsWith(string key)
    {
        int count = Count;
        for (int i = 0; i < count; i++)
            if (Key(i) == key) return true;
        return false;
    }

    internal static void Clear()
    {
        if (clearing) return;
        clearing = true;
        try
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] is not { } type) continue;
                if (current?.dysonSpheres != null && i < current.dysonSpheres.Length && current.dysonSpheres[i] is { } sphere)
                    sphere.needRecalculatePower = true;
                try { type.OnReset?.Invoke(i); }
                catch (Exception ex) { DspCore.Errors.ReportException(type.OwnerModGuid, ex); }
                MegaStructures.Reset(i);
            }
        }
        finally
        {
            Silos.Clear();
            Ejectors.Clear();
            unknown.Clear();
            slots = Array.Empty<MegaStructureDescriptor?>();
            current = null;
            Version++;
            stateVersion++;
            clearing = false;
        }
    }

    internal static void ReplaceDescriptor(MegaStructureDescriptor previous, MegaStructureDescriptor updated)
    {
        for (int i = 0; i < slots.Length; i++)
            if (ReferenceEquals(slots[i], previous)) slots[i] = updated;
        RefreshEditor();
    }

    internal static void RestoreUnknown(MegaStructureDescriptor descriptor)
    {
        foreach (var pair in unknown.ToArray())
            if (pair.Value == descriptor.Key) Set(pair.Key, descriptor.Key, true);
    }

    internal static MegaStructureValidationResult Set(int index, string key, bool force, bool loading = false)
    {
        if (clearing || !assigning.Add(index)) return new(false, "巨构正在切换 / Structure change in progress");
        try { return SetCore(index, key, force, loading); }
        finally { assigning.Remove(index); }
    }

    private static MegaStructureValidationResult SetCore(int index, string key, bool force, bool loading)
    {
        var data = GameMain.data;
        if (data?.galaxy?.stars == null || data.dysonSpheres == null || (uint)index >= data.dysonSpheres.Length || (uint)index >= Count || index >= data.galaxy.stars.Length || string.IsNullOrWhiteSpace(key))
            return new(false, "无效的恒星或巨构 / Invalid star or structure");
        if (!ReferenceEquals(current, data)) { Clear(); current = data; }
        if (slots.Length != Count) Array.Resize(ref slots, Count);
        if (!MegaStructures.Types.TryGetValue(key, out var next))
        {
            if (loading && (!unknown.TryGetValue(index, out var retained) || retained != key))
            {
                // A host assignment can replace an active local type with one this client lacks.
                if (slots[index] is { } old)
                {
                    var existing = data.CreateDysonSphere(index);
                    NotifyRemoved(old, existing);
                    slots[index] = null;
                    existing.needRecalculatePower = true;
                }
                unknown[index] = key;
                Version++;
                stateVersion++;
            }
            return new(false, "未知巨构 / Unknown structure " + key);
        }
        if (Key(index) == key && !unknown.ContainsKey(index)) return new(true);
        var star = data.galaxy.stars[index];
        var previous = At(index);
        if (!force)
        {
            if (next.AllowedStarTypes != null && !next.AllowedStarTypes.Contains(star.type))
                return new(false, "恒星类型不符 / Incompatible star type");
            if (next.MaxPerGalaxy > 0 && slots.Count(s => ReferenceEquals(s, next)) >= next.MaxPerGalaxy)
                return new(false, "已达星系上限 / Galaxy limit reached");
            if (next.RequireEmptySphere && data.gameDesc?.isSandboxMode != true && data.dysonSpheres[index]?.totalNodeCount > 0)
                return new(false, "请先移除球壳节点 / Remove sphere nodes first");
            try
            {
                var result = next.CanAssign?.Invoke(star);
                if (result.HasValue && !result.Value.Allowed) return result.Value;
            }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(next.OwnerModGuid, ex);
                return new(false, "巨构条件检查失败 / Structure validation failed");
            }
        }
        var sphere = data.CreateDysonSphere(index);
        NotifyRemoved(previous, sphere);
        next = MegaStructures.Types[key];
        unknown.Remove(index);
        slots[index] = next == MegaStructures.Vanilla ? null : next;
        sphere.needRecalculatePower = true;
        Version++;
        stateVersion++;
        try { next.OnAssigned?.Invoke(sphere); }
        catch (Exception ex) { DspCore.Errors.ReportException(next.OwnerModGuid, ex); }
        MegaStructures.Assigned(sphere);
        return new(true);
    }

    private static void NotifyRemoved(MegaStructureDescriptor previous, DysonSphere sphere)
    {
        try { previous.OnRemoved?.Invoke(sphere); }
        catch (Exception ex) { DspCore.Errors.ReportException(previous.OwnerModGuid, ex); }
        MegaStructures.Removed(sphere);
    }

    internal static MegaStructureReceiverProduct? Product(MegaStructureDescriptor type, int item)
    {
        if (item is <= 0 or >= 12000) return null;
        var products = type.ReceiverProducts;
        if (products == null) return null;
        for (int i = 0; i < products.Count; i++)
        {
            var product = products[i];
            if (product == null || product.ProductHeat <= 0) continue;
            if (product.Id == item) return product;
        }
        return null;
    }

    internal static bool CanReceive(MegaStructureDescriptor type, ref PowerGeneratorComponent generator, PlanetFactory? factory = null)
    {
        if (generator.productId == 0) return type.AllowPowerMode;
        if (ReferenceEquals(type, MegaStructures.Vanilla)) return ValidVanillaReceiver(factory, ref generator);
        var product = Product(type, generator.productId);
        if (product == null) return false;
        generator.productHeat = product.ProductHeat;
        return true;
    }

    internal static bool ValidVanillaReceiver(PlanetFactory? factory, ref PowerGeneratorComponent generator)
    {
        if (generator.productId == 0) return true;
        if (generator.productId is < 0 or >= 12000) return false;
        if (factory?.entityPool is not { } entities) return false;
        int entity = generator.entityId;
        if (entity <= 0 || (uint)entity >= (uint)entities.Length || entities[entity].id != entity) return false;
        var prefabs = PlanetFactory.PrefabDescByModelIndex;
        if (prefabs == null) return false;
        int model = entities[entity].modelIndex;
        if ((uint)model >= (uint)prefabs.Length) return false;
        var prefab = prefabs[model];
        if (prefab == null || prefab.powerProductId != generator.productId || prefab.powerProductHeat <= 0) return false;
        generator.productHeat = prefab.powerProductHeat;
        return true;
    }

    internal static bool ValidDestination(PlanetFactory factory, int entity, int item)
    {
        if (factory == null || factory.entityPool == null || factory.planet?.star == null) return false;
        var system = factory.powerSystem;
        if (system == null || system.genPool == null) return false;
        var entities = factory.entityPool;
        if (entity <= 0 || entity >= entities.Length || entities[entity].id != entity) return false;
        int id = entities[entity].powerGenId;
        if (id <= 0 || id >= system.genCursor || id >= system.genPool.Length) return false;
        ref var gen = ref system.genPool[id];
        if (!gen.gamma || gen.id != id || (gen.productId != item && gen.productCount >= 1)) return false;
        var type = At(factory.planet!.star.index);
        return !ReferenceEquals(type, MegaStructures.Vanilla) && (item == 0 ? type.AllowPowerMode : Product(type, item) != null);
    }

    internal static int Pile(float stock, int level, bool enabled)
    {
        if (!enabled || !(stock >= 1f)) return 1;
        int limit = Math.Min(4, level);
        if (limit < 1) return 1;
        int units = stock >= 4f ? 4 : (int)stock;
        return Math.Max(1, Math.Min(limit, units));
    }

    internal static int InsertReceiverOutput(PlanetFactory factory, int target, int slot, int item, byte count, byte inc, out byte remainInc, ref PowerGeneratorComponent gen)
    {
        remainInc = inc;
        if (factory == null || factory.entityPool == null || target <= 0 || target >= factory.entityPool.Length) return 0;
        var entities = factory.entityPool;
        if (MegaStructures.Ordered.Length > 1 && entities[target].beltId > 0 && factory.planet?.star != null)
        {
            var product = Product(At(factory.planet!.star.index), item);
            if (product?.AllowAutoPile == true)
            {
                count = (byte)Pile(gen.productCount, GameMain.history?.stationPilerLevel ?? 0, true);
            }
        }
        int inserted = factory.InsertInto(target, slot, item, count, inc, out remainInc);
        if (inserted <= 0)
        {
            remainInc = inc;
            return 0;
        }
        // Vanilla subtracts the first item after a return value of 1; account for the rest of a pile here.
        gen.productCount -= inserted - 1;
        return 1;
    }

    internal static bool Apply(PlanetFactory factory, int generator, int item, Player? recipient = null)
    {
        var system = factory?.powerSystem;
        if (system == null || system.genPool == null || factory!.planet?.star == null || generator < 0 || generator >= system.genCursor || generator >= system.genPool.Length || item < 0) return false;
        var type = At(factory!.planet!.star.index);
        var product = Product(type, item);
        if (type == MegaStructures.Vanilla || (item == 0 ? !type.AllowPowerMode : product == null)) return false;
        bool changed = false;
        int end = generator == 0 ? system.genCursor : generator + 1;
        if (end > system.genPool.Length) end = system.genPool.Length;
        for (int i = generator == 0 ? 1 : generator; i < end; i++)
        {
            ref var gen = ref system.genPool[i];
            if (gen.id != i || !gen.gamma) continue;
            if (gen.productId != item && gen.productCount >= 1)
            {
                if (recipient?.package == null || gen.productId is <= 0 or >= 12000 || gen.productCount >= int.MaxValue) continue;
                int oldItem = gen.productId;
                int added = recipient.package.AddItemStacked(oldItem, (int)gen.productCount, 0, out _);
                if (added <= 0) continue;
                gen.productCount -= added;
                recipient.NotifyPackageAddItem(oldItem, added, 0);
                if (gen.id != i || gen.productId != oldItem || gen.productCount >= 1) continue;
            }
            if (gen.productId != item) gen.productCount = 0;
            gen.productId = item;
            gen.productHeat = product?.ProductHeat ?? 0;
            changed = true;
        }
        return changed;
    }

    internal sealed class AmmoRoute
    {
        private (string Id, int Priority, Func<DysonSphere, int, int, int> Resolve)[] rules = Array.Empty<(string, int, Func<DysonSphere, int, int, int>)>();
        private readonly System.Collections.Concurrent.ConcurrentDictionary<(int Planet, int Entity), (int Original, int Applied)> overrides = new();
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> reported = new(StringComparer.Ordinal);
        internal bool Active => rules.Length != 0 || MegaStructures.Ordered.Length > 1;

        internal void Clear()
        {
            overrides.Clear();
            reported.Clear();
        }

        internal void Forget(int planet, int entity) => overrides.TryRemove((planet, entity), out _);

        // 只恢复本路由亲自改写的弹药，第三方后来接管时立即放弃旧记录。
        internal int Select(DysonSphere sphere, int planet, int entity, int currentItem, int count)
        {
            int requested = Resolve(sphere, entity, 0, planet);
            var key = (planet, entity);
            var owned = overrides.TryGetValue(key, out var previous);
            if (owned && previous.Applied != currentItem)
            {
                overrides.TryRemove(key, out _);
                owned = false;
            }
            if (requested == 0)
            {
                if (!owned) return currentItem;
                if (count == 0) overrides.TryRemove(key, out _);
                return previous.Original;
            }
            if (count == 0 && requested != currentItem)
                overrides[key] = (owned ? previous.Original : currentItem, requested);
            return requested;
        }

        internal void Register(string id, Func<DysonSphere, int, int, int> resolve, int priority)
        {
            if (resolve == null || string.IsNullOrWhiteSpace(id)) throw new ArgumentException(nameof(resolve));
            rules = rules.Where(r => r.Id != id).Concat(new[] { (Id: id, Priority: priority, Resolve: resolve) })
                .OrderByDescending(r => r.Priority).ThenBy(r => r.Id, StringComparer.Ordinal).ToArray();
        }
        internal int Resolve(DysonSphere sphere, int entity, int fallback, int planetId = 0)
        {
            foreach (var rule in rules)
            {
                try
                {
                    int id = rule.Resolve(sphere, planetId, entity);
                    if (id is > 0 and < 12000) return id;
                }
                catch (Exception ex)
                {
                    if (reported.TryAdd(rule.Id, 0)) DspCore.Errors.ReportException(rule.Id, ex);
                }
            }
            var type = At(sphere.starData.index);
            if (type == MegaStructures.Vanilla) return fallback;
            try
            {
                int requested = (this == Silos ? type.ResolveRocketItemId : type.ResolveSailItemId)?.Invoke() ?? 0;
                return requested is > 0 and < 12000 ? requested : fallback;
            }
            catch (Exception ex)
            {
                if (reported.TryAdd(type.Key, 0)) DspCore.Errors.ReportException(type.OwnerModGuid, ex);
                return fallback;
            }
        }
    }
}
