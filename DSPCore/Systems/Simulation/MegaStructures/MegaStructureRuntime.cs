using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace DSPCore;

internal static class MegaStructureRuntime
{
    // Guard assignment metadata and the star-list cache together. Never hold this gate across mod callbacks.
    internal static readonly object SnapshotGate = new();
    private static volatile GameData? current;
    private static readonly HashSet<int> assigning = new();
    private static bool clearing;
    private static bool buildingPreset;
    private static MegaStructureDescriptor?[] slots = Array.Empty<MegaStructureDescriptor?>();
    private static readonly Dictionary<int, string> unknown = new();
    internal static readonly AmmoRoute Silos = new();
    internal static readonly AmmoRoute Ejectors = new();
    internal static int Count => GameMain.data?.galaxy?.starCount ?? 0;
    private static volatile int stateVersion;
    internal static int Version { get; private set; }
    internal static int StateVersion => stateVersion;
    internal static bool IsCurrent => ReferenceEquals(current, GameMain.data);
    internal static void RefreshEditor() => Version++;

    internal static MegaStructureDescriptor At(int index)
    {
        var owner = current;
        var snapshot = Volatile.Read(ref slots);
        return owner != null && ReferenceEquals(owner, GameMain.data) && (uint)index < snapshot.Length
            ? Volatile.Read(ref snapshot[index]) ?? MegaStructures.Vanilla : MegaStructures.Vanilla;
    }

    internal static string Key(int index)
    {
        lock (SnapshotGate) return IsCurrent && unknown.TryGetValue(index, out var key) ? key : At(index).Key;
    }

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
            lock (SnapshotGate)
            {
                current = null;
                unknown.Clear();
                Volatile.Write(ref slots, Array.Empty<MegaStructureDescriptor?>());
                Version++;
                stateVersion++;
            }
            clearing = false;
        }
    }

    internal static void ReplaceDescriptor(MegaStructureDescriptor previous, MegaStructureDescriptor updated)
    {
        lock (SnapshotGate)
            for (int i = 0; i < slots.Length; i++)
                if (ReferenceEquals(slots[i], previous)) Volatile.Write(ref slots[i], updated);
        RefreshEditor();
    }

    internal static MegaStructureDescriptor ForSphere(DysonSphere sphere)
    {
        int index = sphere.starData?.index ?? -1;
        return IsCurrent && current?.dysonSpheres is { } spheres && (uint)index < spheres.Length &&
            ReferenceEquals(spheres[index], sphere) ? At(index) : MegaStructures.Vanilla;
    }

    internal static void Draw(DysonSphere sphere)
    {
        var type = ForSphere(sphere);
        try { type.OnDraw?.Invoke(sphere); }
        catch (Exception ex) { DspCore.Errors.ReportException(type.OwnerModGuid, ex); }
    }

    internal static void OpenEditor(DysonSphere sphere)
    {
        var type = ForSphere(sphere);
        try { type.OpenEditor?.Invoke(sphere); }
        catch (Exception ex) { DspCore.Errors.ReportException(type.OwnerModGuid, ex); }
    }

    internal static void RestoreUnknown(MegaStructureDescriptor descriptor)
    {
        foreach (var pair in unknown.ToArray())
            if (IsCurrent && pair.Value == descriptor.Key && Key(pair.Key) == descriptor.Key)
                Set(pair.Key, descriptor.Key, true, true);
    }

    internal static MegaStructureValidationResult Set(int index, string key, bool force, bool loading = false)
    {
        bool outerPreset = buildingPreset;
        bool restoringMissing = loading && IsCurrent && unknown.TryGetValue(index, out var missing) && missing == key;
        if (clearing || (outerPreset && !restoringMissing) || !assigning.Add(index))
            return new(false, "巨构正在切换 / Structure change in progress");
        try { return SetCore(index, key, force, loading); }
        finally
        {
            buildingPreset = outerPreset;
            assigning.Remove(index);
        }
    }

    private static MegaStructureValidationResult SetCore(int index, string key, bool force, bool loading)
    {
        var data = GameMain.data;
        if (data?.galaxy?.stars == null || data.dysonSpheres == null || (uint)index >= data.dysonSpheres.Length || (uint)index >= Count || index >= data.galaxy.stars.Length || string.IsNullOrWhiteSpace(key))
            return new(false, "无效的恒星或巨构 / Invalid star or structure");
        if (!ReferenceEquals(current, data))
        {
            Clear();
            if (!ReferenceEquals(data, GameMain.data)) return Interrupted;
            current = data;
        }
        if (slots.Length != Count)
        {
            var resized = slots;
            Array.Resize(ref resized, Count);
            Volatile.Write(ref slots, resized);
        }
        var originalSlots = slots;
        bool StillCurrent() => IsCurrent && ReferenceEquals(current, data) && ReferenceEquals(slots, originalSlots);
        if (!MegaStructures.Types.TryGetValue(key, out var next))
        {
            if (loading && (!unknown.TryGetValue(index, out var retained) || retained != key))
            {
                // A host assignment can replace an active local type with one this client lacks.
                if (slots[index] is { } old)
                {
                    var existing = data.CreateDysonSphere(index);
                    NotifyRemoved(old, existing);
                    if (!StillCurrent()) return Interrupted;
                    existing.needRecalculatePower = true;
                }
                lock (SnapshotGate)
                {
                    Volatile.Write(ref slots[index], null);
                    unknown[index] = key;
                    Version++;
                    stateVersion++;
                }
            }
            return new(false, "未知巨构 / Unknown structure " + key);
        }
        if (Key(index) == key && !unknown.ContainsKey(index)) return new(true);
        var star = data.galaxy.stars[index];
        var previous = At(index);
        // Restored assignments already have their geometry. Reserve fresh plans through validation and removal.
        var build = loading ? null : next.BuildPreset;
        if (build != null) buildingPreset = true;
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
        if (!StillCurrent()) return Interrupted;
        if (build != null && (Multiplayer.IsClient || data.dysonSpheres[index]?.totalNodeCount > 0))
            return new(false, "预设只能由主机在无节点球体上建造 / Presets require an empty sphere on the host");
        var sphere = data.CreateDysonSphere(index);
        if (!StillCurrent() || !ReferenceEquals(data.dysonSpheres[index], sphere)) return Interrupted;
        if (build != null)
        {
            try { build(sphere); }
            catch (Exception ex)
            {
                DspCore.Errors.ReportException(next.OwnerModGuid, ex);
                return new(false, "预设失败，可能已写入部分节点，不会自动重试 / Preset failed, geometry may be incomplete. No automatic retry.");
            }
            if (!StillCurrent() || !ReferenceEquals(data.dysonSpheres[index], sphere)) return Interrupted;
        }
        NotifyRemoved(previous, sphere);
        if (!StillCurrent() || !ReferenceEquals(data.dysonSpheres[index], sphere)) return Interrupted;
        next = MegaStructures.Types[key];
        lock (SnapshotGate)
        {
            unknown.Remove(index);
            Volatile.Write(ref slots[index], next == MegaStructures.Vanilla ? null : next);
            Version++;
            stateVersion++;
        }
        sphere.needRecalculatePower = true;
        if (build != null) buildingPreset = false;
        try { next.OnAssigned?.Invoke(sphere); }
        catch (Exception ex) { DspCore.Errors.ReportException(next.OwnerModGuid, ex); }
        if (!StillCurrent()) return Interrupted;
        MegaStructures.Assigned(sphere);
        return StillCurrent() ? new(true) : Interrupted;
    }

    private static MegaStructureValidationResult Interrupted => new(false, "巨构分配已中止 / Assignment interrupted");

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
        if (factory == null || factory.planet?.star == null) return false;
        if (entity < 0)
        {
            if (!BuildingParameterRuntime.TryGetTarget(factory, entity, out var proto) ||
                LDB.items.Select(proto)?.prefabDesc?.gammaRayReceiver != true) return false;
            var destination = At(factory.planet!.star.index);
            return destination != MegaStructures.Vanilla && (item == 0 ? destination.AllowPowerMode : Product(destination, item) != null);
        }
        if (factory.entityPool == null) return false;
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

    private static bool refunding;

    internal static bool Apply(PlanetFactory factory, int generator, int item, Player? recipient = null, bool authoritative = false)
    {
        if (refunding) return false;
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
            if (!authoritative && gen.productId != item && gen.productCount >= 1)
            {
                if (recipient?.package == null || gen.productId is <= 0 or >= 12000 || gen.productCount >= int.MaxValue) continue;
                int oldItem = gen.productId;
                refunding = true;
                try
                {
                    int added = recipient.package.AddItemStacked(oldItem, (int)gen.productCount, 0, out _);
                    if (added <= 0) continue;
                    gen.productCount -= added;
                    recipient.NotifyPackageAddItem(oldItem, added, 0);
                }
                finally { refunding = false; }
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
        private volatile (string Id, int Priority, Func<DysonSphere, int, int, int> Resolve)[] rules = Array.Empty<(string, int, Func<DysonSphere, int, int, int>)>();
        private readonly System.Collections.Concurrent.ConcurrentDictionary<(int Planet, int Entity), Launcher> overrides = new();
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> reported = new(StringComparer.Ordinal);
        internal bool Active => rules.Length != 0 || MegaStructures.Ordered.Length > 1;

        internal void Clear()
        {
            foreach (var pair in overrides) pair.Value.Withdraw();
            overrides.Clear();
            reported.Clear();
        }

        internal void Forget(int planet, int entity)
        {
            if (overrides.TryRemove((planet, entity), out var launcher)) launcher.Withdraw();
        }

        internal sealed class Launcher
        {
            internal int Original, Applied, Star;
            internal IReadOnlyList<int>? Candidates;
            private int[]? needs;
            private int[]? written;

            internal void Withdraw()
            {
                if (needs == null || written == null) return;
                for (int i = 1; i < written.Length && i < needs.Length; i++)
                {
                    if (written[i] != 0 && needs[i] == written[i]) needs[i] = 0;
                    written[i] = 0;
                }
                needs = null;
            }

            internal void Publish(int[]? slots, int bullet, int count)
            {
                if (count != 0 || slots == null || slots.Length < 2 || slots[0] != Applied || bullet != Applied || Candidates == null) return;
                needs = slots;
                written ??= new int[6];
                int slot = 1;
                for (int i = 0; i < Candidates.Count; i++)
                {
                    int id = Candidates[i];
                    if (id == bullet) continue;
                    while (slot < slots.Length && slot < written.Length && slots[slot] != 0) slot++;
                    if (slot >= slots.Length || slot >= written.Length) break;
                    written[slot] = slots[slot] = id;
                    slot++;
                }
            }

            internal bool Owns(int[] slots, int bullet) => needs == slots && bullet == Applied && slots[0] == Applied;

            internal void Accept(int[] slots, ref int bullet, int item)
            {
                if (written == null) return;
                if (item != bullet)
                {
                    int slot = Array.IndexOf(written, item);
                    if (slot <= 0 || slots[slot] != item) return;
                    Applied = bullet = slots[0] = item;
                }
                Withdraw();
            }
        }

        // Called under the vanilla entity mutex before both the needs and bullet checks.
        internal int PrepareInsert(int planet, int entity, int[] needs, ref int bullet, int count, int item, int amount)
        {
            if (count != 0 || amount <= 0 || item <= 0 || !overrides.TryGetValue((planet, entity), out var launcher) ||
                !launcher.Owns(needs, bullet)) return needs[0];
            var type = At(launcher.Star);
            if (!ReferenceEquals(launcher.Candidates, this == Silos ? type.RocketItemIds : type.SailItemIds)) return 0;
            launcher.Accept(needs, ref bullet, item);
            return needs[0];
        }

        internal int Select(DysonSphere sphere, int planet, int entity, int currentItem, int count) =>
            Select(sphere, planet, entity, currentItem, count, out _);

        internal int Select(DysonSphere sphere, int planet, int entity, int currentItem, int count, out Launcher? offer)
        {
            offer = null;
            int requested = Request(sphere, entity, currentItem, planet, out var candidates);
            var key = (planet, entity);
            if (overrides.TryGetValue(key, out var previous))
            {
                previous.Withdraw();
                if (previous.Applied != currentItem)
                {
                    overrides.TryRemove(key, out _);
                    previous = null;
                }
            }
            if (requested == 0)
            {
                if (previous == null) return currentItem;
                if (count == 0) overrides.TryRemove(key, out _);
                return previous.Original;
            }
            // InternalUpdate can consume the last loaded item before the postfix publishes demand.
            if (count == 0 && requested != currentItem || candidates != null && (count == 0 || requested == currentItem))
            {
                if (previous == null) overrides[key] = previous = new Launcher { Original = currentItem };
                previous.Applied = requested;
                previous.Candidates = candidates;
                if (candidates != null)
                {
                    previous.Star = sphere.starData.index;
                    offer = previous;
                }
            }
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
            int requested = Request(sphere, entity, fallback, planetId, out _);
            return requested == 0 ? fallback : requested;
        }

        private int Request(DysonSphere sphere, int entity, int currentItem, int planetId, out IReadOnlyList<int>? candidates)
        {
            candidates = null;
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
            if (ReferenceEquals(type, MegaStructures.Vanilla)) return 0;
            try
            {
                int requested = (this == Silos ? type.ResolveRocketItemId : type.ResolveSailItemId)?.Invoke() ?? 0;
                if (requested is > 0 and < 12000) return requested;
            }
            catch (Exception ex)
            {
                if (reported.TryAdd(type.Key, 0)) DspCore.Errors.ReportException(type.OwnerModGuid, ex);
            }
            var items = this == Silos ? type.RocketItemIds : type.SailItemIds;
            if (items.Count == 0) return 0;
            if (items.Count > 1) candidates = items;
            for (int i = 0; i < items.Count; i++)
                if (items[i] == currentItem) return currentItem;
            return items[0];
        }
    }
}
