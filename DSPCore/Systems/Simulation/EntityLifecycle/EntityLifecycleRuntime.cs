using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using HarmonyLib;

namespace DSPCore;

internal static class EntityLifecycleRuntime
{
    private const int SaveVersion = 2;
    private const string SaveKey = "DSPCore.EntityLifecycle";
    private static readonly ConcurrentDictionary<int, PlanetEntityBucket> BucketsByPlanet = new();
    private static readonly Dictionary<int, Dictionary<int, List<PendingComponentState>>> PendingByPlanet = new();
    private static readonly ConcurrentDictionary<Type, ComponentHookFlags> HookFlagsCache = new();
    private static readonly object PendingSyncRoot = new();
    private static readonly object IndexSyncRoot = new();
    private static volatile PlanetEntityBucket?[] bucketsByIndex = Array.Empty<PlanetEntityBucket?>();
    private static int activePowerCount;
    private static int activeUpdateCount;
    private static int activePostCount;
    private static int totalComponentCount;
    private static volatile bool hasPending;

    internal static bool HasUpdate => Volatile.Read(ref activeUpdateCount) != 0;
    internal static bool HasPost => Volatile.Read(ref activePostCount) != 0;

    public static void Initialize()
    {
        DspCore.Saves.Register(SaveKey, new SaveHandler(), CoreLoadOrder.Postload);
    }

    public static bool TryGet<T>(PlanetFactory factory, int entityId, out T component, string? key = null)
        where T : CoreFactoryComponent
    {
        component = null!;
        if (Volatile.Read(ref totalComponentCount) == 0 || entityId <= 0)
        {
            return false;
        }

        var bucket = TryGetBucketFast(factory);
        return bucket != null && bucket.TryGet(entityId, out component, key);
    }

    public static void EnsureFactory(PlanetFactory factory)
    {
        if (factory?.planet == null || !hasPending)
        {
            return;
        }

        ApplyPending(factory);
    }

    // A callback may demolish and rebuild the same slot before attachment finishes.
    public static bool AttachComponents(PlanetFactory factory, int entityId, PrefabDesc desc, int prebuildId)
    {
        var registry = DspCore.Components;
        if (registry.IsEmpty)
        {
            return true;
        }

        if (!HasEntity(factory, entityId) || desc == null || EntityChange.InProgress(factory, entityId))
        {
            return false;
        }

        var protoId = factory.entityPool[entityId].protoId;
        var itemCandidates = registry.GetItemCandidates(protoId);
        var modelCandidates = registry.GetModelCandidates(desc.modelIndex);
        var predicateCandidates = registry.GetPredicateCandidates();
        if (itemCandidates == null && modelCandidates == null && predicateCandidates.Length == 0)
        {
            return true;
        }

        using var change = new EntityChange(factory, entityId);
        PlanetEntityBucket? bucket = null;
        AttachGroup(itemCandidates);
        AttachGroup(modelCandidates);
        AttachGroup(predicateCandidates);
        return change.IsCurrent;

        void AttachGroup(ComponentDescriptor[]? candidates)
        {
            if (candidates == null) return;
            foreach (var descriptor in candidates)
            {
                if (!change.IsCurrent) return;
                if (Matches(descriptor, factory, entityId, desc) != true || !change.IsCurrent) continue;
                bucket ??= GetOrCreateBucket(factory, change.PlanetId);
                AttachMatched(change, bucket, descriptor, desc, prebuildId);
            }
        }
    }

    private static void AttachMatched(EntityChange change, PlanetEntityBucket bucket, ComponentDescriptor descriptor, PrefabDesc desc, int prebuildId)
    {
        var entityId = change.EntityId;
        if (bucket.Contains(entityId, descriptor.ComponentId)) return;
        var component = CreateComponent(descriptor, change.Factory, entityId, desc, prebuildId);
        if (component == null || !change.IsCurrent) return;

        component.InitializeContext(descriptor.ComponentId, change.Factory, entityId);
        var flags = GetHookFlags(component.GetType());
        var previous = bucket.Add(entityId, descriptor.ComponentId, component, flags);
        UpdateHookCounters(previous, flags);
        ImportOrInitialize(change.PlanetId, entityId, descriptor.ComponentId, component);
        if (change.IsCurrent && bucket.IsAttached(component)) SafeOnAdded(descriptor.ComponentId, component, prebuildId);
    }

    private static bool HasEntity(PlanetFactory factory, int entityId) =>
        factory?.planet != null && entityId > 0 && factory.entityPool != null && entityId < factory.entityPool.Length &&
        factory.entityPool[entityId].id == entityId;

    // Track only in-flight callbacks. Removing and rebuilding the same slot can leave every pool field unchanged.
    internal sealed class EntityChange : IDisposable
    {
        [ThreadStatic] private static EntityChange? current;
        private readonly EntityChange? previous;
        private bool cancelled;
        internal readonly PlanetFactory Factory;
        internal readonly int EntityId;
        internal readonly int PlanetId;
        internal int ProtoId;
        internal int ModelIndex;

        internal EntityChange(PlanetFactory factory, int entityId)
        {
            Factory = factory;
            EntityId = entityId;
            PlanetId = factory.planet!.id;
            ProtoId = factory.entityPool[entityId].protoId;
            ModelIndex = factory.entityPool[entityId].modelIndex;
            previous = current;
            current = this;
        }

        internal bool IsCurrent => !cancelled && HasEntity(Factory, EntityId) && Factory.planet!.id == PlanetId &&
            Factory.entityPool[EntityId].protoId == ProtoId && Factory.entityPool[EntityId].modelIndex == ModelIndex;

        internal static bool InProgress(PlanetFactory factory, int entityId)
        {
            for (var change = current; change != null; change = change.previous)
                if (!change.cancelled && change.Factory == factory && change.EntityId == entityId) return true;
            return false;
        }

        internal static void Cancel(PlanetFactory? factory = null, int entityId = 0, EntityChange? except = null)
        {
            for (var change = current; change != null; change = change.previous)
                if (change != except && (factory == null || (change.Factory == factory && (entityId == 0 || change.EntityId == entityId)))) change.cancelled = true;
        }

        public void Dispose()
        {
            cancelled = true;
            if (current == this) current = previous;
        }
    }

    internal static EntityChange? BeforeUpgrade(PlanetFactory factory, int entityId, ItemProto newProto)
    {
        if (DspCore.Components.IsEmpty || !HasEntity(factory, entityId) || newProto?.prefabDesc == null) return null;
        return new EntityChange(factory, entityId);
    }

    internal static void UpgradeComponents(PlanetFactory factory, int entityId, ItemProto newProto, EntityChange change)
    {
        if (change.Factory != factory || change.EntityId != entityId || newProto == null) return;
        var desc = newProto.prefabDesc;
        if (desc == null || desc.modelIndex != newProto.ModelIndex) return;
        var oldProtoId = change.ProtoId;
        var oldModelIndex = change.ModelIndex;
        change.ProtoId = newProto.ID;
        change.ModelIndex = newProto.ModelIndex;
        if (!change.IsCurrent || (oldProtoId == change.ProtoId && oldModelIndex == change.ModelIndex)) return;
        EntityChange.Cancel(factory, entityId, except: change);

        var registry = DspCore.Components;
        var matches = new Dictionary<string, ComponentDescriptor?>(StringComparer.Ordinal);
        Collect(registry.GetItemCandidates(change.ProtoId));
        Collect(registry.GetModelCandidates(change.ModelIndex));
        Collect(registry.GetPredicateCandidates());
        if (!change.IsCurrent) return;

        var bucket = TryGetBucketFast(factory);
        if (bucket != null && bucket.HasEntity(entityId))
        {
            var retained = new List<CoreFactoryComponent>();
            Release(bucket.RemoveEntity(entityId, matches, retained));
            foreach (var component in retained)
            {
                if (!change.IsCurrent) return;
                try
                {
                    component.OnUpgraded(oldProtoId, oldModelIndex, desc);
                }
                catch (Exception ex)
                {
                    ReportComponentFailure(component.RuntimeKey, ex);
                }
            }
        }

        foreach (var descriptor in matches.Values)
        {
            if (!change.IsCurrent) return;
            if (descriptor == null) continue;
            bucket ??= GetOrCreateBucket(factory, change.PlanetId);
            AttachMatched(change, bucket, descriptor, desc, 0);
        }

        void Collect(ComponentDescriptor[]? candidates)
        {
            if (candidates == null) return;
            foreach (var descriptor in candidates)
            {
                if (!change.IsCurrent) return;
                var match = Matches(descriptor, factory, entityId, desc);
                // A failed predicate cannot establish that a live instance should be discarded.
                if (match != false) matches[descriptor.ComponentId] = match == true ? descriptor : null;
            }
        }
    }

    public static void RemoveComponents(PlanetFactory factory, int entityId)
    {
        if (factory != null) EntityChange.Cancel(factory, entityId);
        // An entity slot can be reused even while its component's mod is absent.
        if (hasPending && factory?.planet != null && entityId > 0)
        {
            lock (PendingSyncRoot)
            {
                RemovePendingEntity(factory.planet.id, entityId);
            }
        }

        if (Volatile.Read(ref totalComponentCount) == 0 || entityId <= 0)
        {
            return;
        }

        var bucket = TryGetBucketFast(factory);
        if (bucket == null || !bucket.HasEntity(entityId))
        {
            return;
        }

        Release(bucket.RemoveEntity(entityId));
    }

    private static void Release(CoreFactoryComponent[]? removed)
    {
        if (removed == null)
        {
            return;
        }

        foreach (var component in removed) DecrementHookCounters(GetHookFlags(component.GetType()));
        NotifyRemoved(removed);
    }

    private static void NotifyRemoved(IEnumerable<CoreFactoryComponent> removed)
    {
        foreach (var component in removed)
        {
            try
            {
                component.OnRemoved();
            }
            catch (Exception ex)
            {
                ReportComponentFailure(component.RuntimeKey, ex);
            }
        }
    }

    public static void PowerUpdate(PlanetFactory factory, long time, bool isActive)
    {
        if (Volatile.Read(ref activePowerCount) == 0)
        {
            return;
        }

        var bucket = TryGetBucketFast(factory);
        if (bucket == null)
        {
            return;
        }

        var components = bucket.GetPowerSnapshot();
        for (var i = 0; i < components.Length; i++)
        {
            var component = components[i];
            if (components != bucket.GetPowerSnapshot() && !bucket.IsAttached(component)) continue;
            try
            {
                component.PowerUpdate(time, isActive);
            }
            catch (Exception ex)
            {
                ReportComponentFailure(component.RuntimeKey, ex);
            }
        }
    }

    public static void Update(PlanetFactory factory, long time, bool isActive)
    {
        if (Volatile.Read(ref activeUpdateCount) == 0)
        {
            return;
        }

        var bucket = TryGetBucketFast(factory);
        if (bucket == null)
        {
            return;
        }

        var components = bucket.GetUpdateSnapshot();
        for (var i = 0; i < components.Length; i++)
        {
            var component = components[i];
            if (components != bucket.GetUpdateSnapshot() && !bucket.IsAttached(component)) continue;
            try
            {
                component.Update(time, isActive);
            }
            catch (Exception ex)
            {
                ReportComponentFailure(component.RuntimeKey, ex);
            }
        }
    }

    public static void PostUpdate(PlanetFactory factory, long time)
    {
        if (Volatile.Read(ref activePostCount) == 0)
        {
            return;
        }

        var bucket = TryGetBucketFast(factory);
        if (bucket == null)
        {
            return;
        }

        var components = bucket.GetPostSnapshot();
        for (var i = 0; i < components.Length; i++)
        {
            var component = components[i];
            if (components != bucket.GetPostSnapshot() && !bucket.IsAttached(component)) continue;
            try
            {
                component.PostUpdate(time);
            }
            catch (Exception ex)
            {
                ReportComponentFailure(component.RuntimeKey, ex);
            }
        }
    }

    private static PlanetEntityBucket? TryGetBucketFast(PlanetFactory? factory)
    {
        var planet = factory?.planet;
        if (planet == null)
        {
            return null;
        }

        var planetId = planet.id;
        var index = factory!.index;
        var fast = bucketsByIndex;
        if ((uint)index < (uint)fast.Length)
        {
            var candidate = fast[index];
            if (candidate != null && candidate.Factory == factory && candidate.PlanetId == planetId)
            {
                return candidate;
            }
        }

        if (BucketsByPlanet.TryGetValue(planetId, out var bucket) && bucket.Factory == factory)
        {
            CacheBucketByIndex(index, bucket);
            return bucket;
        }

        return null;
    }

    private static PlanetEntityBucket GetOrCreateBucket(PlanetFactory factory, int planetId)
    {
        if (!BucketsByPlanet.TryGetValue(planetId, out var bucket))
            bucket = BucketsByPlanet.GetOrAdd(planetId, new PlanetEntityBucket(planetId, factory));
        if (bucket.Factory != factory)
        {
            // A replacement factory can arrive before the old factory's Free hook.
            FreeFactory(bucket.Factory);
            bucket = BucketsByPlanet.GetOrAdd(planetId, new PlanetEntityBucket(planetId, factory));
            if (bucket.Factory != factory) throw new InvalidOperationException("Factory changed during cleanup.");
        }
        CacheBucketByIndex(factory.index, bucket);
        return bucket;
    }

    private static void CacheBucketByIndex(int factoryIndex, PlanetEntityBucket bucket)
    {
        if (factoryIndex < 0)
        {
            return;
        }

        var fast = bucketsByIndex;
        if ((uint)factoryIndex < (uint)fast.Length && ReferenceEquals(fast[factoryIndex], bucket))
        {
            return;
        }

        lock (IndexSyncRoot)
        {
            var current = bucketsByIndex;
            if (factoryIndex >= current.Length)
            {
                var nextSize = Math.Max(factoryIndex + 1, Math.Max(16, current.Length * 2));
                var next = new PlanetEntityBucket?[nextSize];
                Array.Copy(current, next, current.Length);
                current = next;
                bucketsByIndex = current;
            }

            current[factoryIndex] = bucket;
        }
    }

    private static void UpdateHookCounters(CoreFactoryComponent? replaced, ComponentHookFlags addedFlags)
    {
        if (replaced != null)
        {
            DecrementHookCounters(GetHookFlags(replaced.GetType()));
        }

        Interlocked.Increment(ref totalComponentCount);
        if (addedFlags.HasPowerUpdate)
        {
            Interlocked.Increment(ref activePowerCount);
        }

        if (addedFlags.HasUpdate)
        {
            Interlocked.Increment(ref activeUpdateCount);
        }

        if (addedFlags.HasPostUpdate)
        {
            Interlocked.Increment(ref activePostCount);
        }
    }

    private static void DecrementHookCounters(ComponentHookFlags removedFlags)
    {
        Interlocked.Decrement(ref totalComponentCount);
        if (removedFlags.HasPowerUpdate)
        {
            Interlocked.Decrement(ref activePowerCount);
        }

        if (removedFlags.HasUpdate)
        {
            Interlocked.Decrement(ref activeUpdateCount);
        }

        if (removedFlags.HasPostUpdate)
        {
            Interlocked.Decrement(ref activePostCount);
        }
    }

    internal static void FreeFactory(PlanetFactory factory)
    {
        EntityChange.Cancel(factory);
        var bucket = TryGetBucketFast(factory);
        if (bucket == null || !((ICollection<KeyValuePair<int, PlanetEntityBucket>>)BucketsByPlanet)
            .Remove(new KeyValuePair<int, PlanetEntityBucket>(bucket.PlanetId, bucket))) return;
        lock (IndexSyncRoot)
        {
            var index = factory.index;
            if ((uint)index < (uint)bucketsByIndex.Length && bucketsByIndex[index] == bucket) bucketsByIndex[index] = null;
        }
        bucket.InvalidateSnapshots();
        Release(bucket.DetachedComponents().ToArray());
    }

    internal static void ClearAllState()
    {
        EntityChange.Cancel();
        var retired = BucketsByPlanet.Values;
        BucketsByPlanet.Clear();
        foreach (var bucket in retired) bucket.InvalidateSnapshots();
        lock (IndexSyncRoot)
        {
            bucketsByIndex = Array.Empty<PlanetEntityBucket?>();
        }

        lock (PendingSyncRoot)
        {
            PendingByPlanet.Clear();
            hasPending = false;
        }

        Volatile.Write(ref totalComponentCount, 0);
        Volatile.Write(ref activePowerCount, 0);
        Volatile.Write(ref activeUpdateCount, 0);
        Volatile.Write(ref activePostCount, 0);

        // Callouts can start another session. Only touch detached buckets from here on.
        foreach (var bucket in retired) NotifyRemoved(bucket.DetachedComponents());
    }

    private static CoreFactoryComponent? CreateComponent(ComponentDescriptor descriptor, PlanetFactory factory, int entityId, PrefabDesc desc, int prebuildId)
    {
        try
        {
            return descriptor.Factory(factory, entityId, desc, prebuildId);
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            DspCore.Logger?.LogError($"Failed to create DSPCore component {descriptor.ComponentId}: {ex}");
            return null;
        }
    }

    private static bool? Matches(ComponentDescriptor descriptor, PlanetFactory factory, int entityId, PrefabDesc desc)
    {
        try
        {
            return descriptor.Matches(factory, entityId, desc);
        }
        catch (Exception ex)
        {
            ReportComponentFailure(descriptor.OwnerModGuid, ex);
            return null;
        }
    }

    private static void RemovePendingEntity(int planetId, int entityId)
    {
        if (!PendingByPlanet.TryGetValue(planetId, out var entities) || !entities.Remove(entityId)) return;
        if (entities.Count != 0) return;
        PendingByPlanet.Remove(planetId);
        hasPending = PendingByPlanet.Count != 0;
    }

    private static void ImportOrInitialize(int planetId, int entityId, string componentId, CoreFactoryComponent component)
    {
        PendingComponentState? state = null;
        lock (PendingSyncRoot)
        {
            if (PendingByPlanet.TryGetValue(planetId, out var entities) && entities.TryGetValue(entityId, out var pending))
            {
                var index = pending.FindIndex(item => DspCore.Components.Keys.Resolve(item.ComponentId) == componentId);
                if (index >= 0)
                {
                    state = pending[index];
                    pending.RemoveAt(index);
                    if (pending.Count == 0) RemovePendingEntity(planetId, entityId);
                }
            }
        }

        if (state != null && (state.ProtoId == 0 || state.ProtoId == component.Factory!.entityPool[entityId].protoId))
        {
            try
            {
                using var stream = new MemoryStream(state.Data);
                using var reader = new BinaryReader(stream);
                component.Import(reader);
            }
            catch (Exception ex)
            {
                ReportComponentFailure(componentId, ex);
            }

            return;
        }

        try
        {
            component.IntoOtherSave();
        }
        catch (Exception ex)
        {
            ReportComponentFailure(componentId, ex);
        }
    }

    private static void ApplyPending(PlanetFactory factory)
    {
        if (factory?.planet == null)
        {
            return;
        }

        var planetId = factory.planet.id;
        PendingComponentState[] snapshot;
        lock (PendingSyncRoot)
        {
            if (!PendingByPlanet.TryGetValue(planetId, out var pending) || pending.Count == 0)
            {
                return;
            }

            snapshot = pending.Values.SelectMany(states => states).ToArray();
        }

        var bucket = GetOrCreateBucket(factory, planetId);
        for (var i = 0; i < snapshot.Length; i++)
        {
            if (!ReferenceEquals(bucket, TryGetBucketFast(factory))) return;
            var state = snapshot[i];
            var entityId = state.EntityId;
            if (!HasEntity(factory, entityId) || EntityChange.InProgress(factory, entityId) || bucket.Contains(entityId, DspCore.Components.Keys.Resolve(state.ComponentId))) continue;
            lock (PendingSyncRoot)
            {
                if (!PendingByPlanet.TryGetValue(planetId, out var pending) || !pending.TryGetValue(entityId, out var states)
                    || !states.Contains(state)) continue;
            }

            var desc = LDB.models.Select(factory.entityPool[entityId].modelIndex)?.prefabDesc;
            if (desc == null || !DspCore.Components.TryGet(state.ComponentId, out var descriptor)) continue;
            using var change = new EntityChange(factory, entityId);
            if (Matches(descriptor, factory, entityId, desc) == true && change.IsCurrent)
                AttachMatched(change, bucket, descriptor, desc, 0);
        }
    }

    private static void SafeOnAdded(string componentId, CoreFactoryComponent component, int prebuildId)
    {
        try
        {
            component.OnAdded(prebuildId);
        }
        catch (Exception ex)
        {
            ReportComponentFailure(componentId, ex);
        }
    }

    private static void ReportComponentFailure(string owner, Exception ex)
    {
        DspCore.Errors.ReportException(LocalKeyIndex.Owner(owner), ex, new ErrorDiagnosticContext(Note: owner));
        DspCore.Logger?.LogError($"DSPCore entity component callback failed for {owner}: {ex}");
    }

    private static ComponentHookFlags GetHookFlags(Type type)
    {
        return HookFlagsCache.GetOrAdd(type, static candidate => new ComponentHookFlags(
            IsOverridden(candidate, nameof(CoreFactoryComponent.PowerUpdate), new[] { typeof(long), typeof(bool) }),
            IsOverridden(candidate, nameof(CoreFactoryComponent.Update), new[] { typeof(long), typeof(bool) }),
            IsOverridden(candidate, nameof(CoreFactoryComponent.PostUpdate), new[] { typeof(long) })));
    }

    private static bool IsOverridden(Type type, string methodName, Type[] parameterTypes)
    {
        var method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public, null, parameterTypes, null);
        return method != null && method.DeclaringType != typeof(CoreFactoryComponent);
    }

    private sealed class SaveHandler : IOptionalSaveHandler
    {
        public bool HasData => Volatile.Read(ref totalComponentCount) != 0 || hasPending;

        public void Export(BinaryWriter writer)
        {
            var records = new List<PendingComponentState>();
            foreach (var planetPair in BucketsByPlanet)
            {
                foreach (var item in planetPair.Value.GetAllForExport())
                {
                    var data = SaveRuntime.CaptureLifecycleRecord(LocalKeyIndex.Owner(item.Component.RuntimeKey), item.Component.Export);
                    var factory = item.Component.Factory;
                    if (data != null && factory != null && HasEntity(factory, item.EntityId) && planetPair.Value.IsAttached(item.Component))
                        records.Add(new PendingComponentState(planetPair.Key, item.EntityId, item.Component.RuntimeKey, data,
                            factory.entityPool[item.EntityId].protoId));
                }
            }

            lock (PendingSyncRoot)
            {
                foreach (var entities in PendingByPlanet.Values)
                {
                    foreach (var pending in entities.Values.SelectMany(states => states))
                    {
                        records.Add(pending);
                    }
                }
            }

            bool tagged = records.Any(record => record.ProtoId != 0);
            writer.Write(tagged ? SaveVersion : 1);
            writer.Write(records.Count);
            foreach (var record in records)
            {
                writer.Write(record.PlanetId);
                writer.Write(record.EntityId);
                writer.Write(record.ComponentId);
                writer.Write(record.Data.Length);
                writer.Write(record.Data);
            }
            // Preserve the v1 record layout for older readers. The identity table follows all payloads.
            if (tagged) foreach (var record in records) writer.Write(record.ProtoId);
        }

        public void Import(BinaryReader reader)
        {
            ClearAllState();

            var version = reader.ReadInt32();
            if (version is < 1 or > SaveVersion) throw new SaveImportRejectedException($"Unsupported component save version {version}.");
            int count = reader.ReadInt32();
            var stream = reader.BaseStream;
            if (count < 0 || count > (stream.Length - stream.Position) / (version == 1 ? 13 : 17))
                throw new SaveImportRejectedException("Invalid component count.");
            var records = new List<PendingComponentState>();
            for (int i = 0; i < count; i++)
                records.Add(new PendingComponentState(reader.ReadInt32(), reader.ReadInt32(), reader.ReadString(), SaveBlockFormat.ReadPayload(reader), 0));
            if (version == 2)
            {
                if (stream.Length - stream.Position != count * sizeof(int)) throw new SaveImportRejectedException("Invalid component identity table.");
                for (int i = 0; i < count; i++)
                {
                    int id = reader.ReadInt32();
                    if (id < 0 || id >= 12000 || (id != 0 && ProtoIdLoadContext.Current is { } map && !map.TryMap(ProtoKind.Item, id, out id)))
                        throw new SaveImportRejectedException("Invalid component item identity.");
                    records[i] = records[i] with { ProtoId = id };
                }
            }
            lock (PendingSyncRoot)
            {
                foreach (var state in records)
                {
                    if (!PendingByPlanet.TryGetValue(state.PlanetId, out var entities))
                    {
                        PendingByPlanet[state.PlanetId] = entities = new Dictionary<int, List<PendingComponentState>>();
                    }

                    if (!entities.TryGetValue(state.EntityId, out var pending))
                    {
                        entities[state.EntityId] = pending = new List<PendingComponentState>(1);
                    }

                    pending.Add(state);
                }

                hasPending = PendingByPlanet.Count != 0;
            }

            foreach (var factory in LoadedFactories())
            {
                EnsureFactory(factory);
            }
        }

        public void IntoOtherSave()
        {
            ClearAllState();
        }
    }

    private static IEnumerable<PlanetFactory> LoadedFactories()
    {
        var data = GameMain.data;
        if (data?.factories == null)
        {
            yield break;
        }

        for (var i = 0; i < data.factoryCount; i++)
        {
            var factory = data.factories[i];
            if (factory != null)
            {
                yield return factory;
            }
        }
    }

    private readonly struct ComponentHookFlags
    {
        public ComponentHookFlags(bool hasPowerUpdate, bool hasUpdate, bool hasPostUpdate)
        {
            HasPowerUpdate = hasPowerUpdate;
            HasUpdate = hasUpdate;
            HasPostUpdate = hasPostUpdate;
        }

        public bool HasPowerUpdate { get; }
        public bool HasUpdate { get; }
        public bool HasPostUpdate { get; }
    }

    private sealed class PlanetEntityBucket
    {
        private readonly object syncRoot = new();
        private readonly Dictionary<int, Dictionary<string, CoreFactoryComponent>> byEntity = new();
        private readonly List<CoreFactoryComponent> powerList = new();
        private readonly List<CoreFactoryComponent> updateList = new();
        private readonly List<CoreFactoryComponent> postList = new();
        private volatile object?[] entitySlots = Array.Empty<object?>();
        private volatile CoreFactoryComponent[] powerSnapshot = Array.Empty<CoreFactoryComponent>();
        private volatile CoreFactoryComponent[] updateSnapshot = Array.Empty<CoreFactoryComponent>();
        private volatile CoreFactoryComponent[] postSnapshot = Array.Empty<CoreFactoryComponent>();

        public PlanetFactory Factory { get; }

        public PlanetEntityBucket(int planetId, PlanetFactory factory)
        {
            Factory = factory;
            PlanetId = planetId;
        }

        public int PlanetId { get; }

        public bool HasEntity(int entityId)
        {
            var slots = entitySlots;
            return (uint)entityId < (uint)slots.Length && Volatile.Read(ref slots[entityId]) != null;
        }

        // A previous callback may have removed this entity and reused its ID in the same tick.
        public bool IsAttached(CoreFactoryComponent component)
        {
            var slots = entitySlots;
            if ((uint)component.EntityId >= (uint)slots.Length) return false;
            var entry = Volatile.Read(ref slots[component.EntityId]);
            if (ReferenceEquals(entry, component)) return true;
            if (entry is CoreFactoryComponent[] multiple)
                foreach (var candidate in multiple)
                    if (ReferenceEquals(candidate, component)) return true;
            return false;
        }

        public bool Contains(int entityId, string componentId)
        {
            if (!HasEntity(entityId))
            {
                return false;
            }

            lock (syncRoot)
            {
                return byEntity.TryGetValue(entityId, out var byComponent) && byComponent.ContainsKey(componentId);
            }
        }

        public bool TryGet<T>(int entityId, out T component, string? key = null)
            where T : CoreFactoryComponent
        {
            var slots = entitySlots;
            if ((uint)entityId < (uint)slots.Length)
            {
                var entry = Volatile.Read(ref slots[entityId]);
                if (entry is T single && (key == null || single.RuntimeKey == key))
                {
                    component = single;
                    return true;
                }

                if (entry is CoreFactoryComponent[] multiple)
                {
                    for (var i = 0; i < multiple.Length; i++)
                    {
                        if (multiple[i] is T typed && (key == null || typed.RuntimeKey == key))
                        {
                            component = typed;
                            return true;
                        }
                    }
                }
            }

            component = null!;
            return false;
        }

        public CoreFactoryComponent? Add(int entityId, string componentId, CoreFactoryComponent component, ComponentHookFlags flags)
        {
            lock (syncRoot)
            {
                if (!byEntity.TryGetValue(entityId, out var byComponent))
                {
                    byComponent = new Dictionary<string, CoreFactoryComponent>(StringComparer.Ordinal);
                    byEntity[entityId] = byComponent;
                }

                if (byComponent.TryGetValue(componentId, out var previous))
                {
                    RemoveFromHookListsUnlocked(previous);
                    if (!flags.HasPowerUpdate)
                    {
                        powerSnapshot = powerList.Count == 0 ? Array.Empty<CoreFactoryComponent>() : powerList.ToArray();
                    }

                    if (!flags.HasUpdate)
                    {
                        updateSnapshot = updateList.Count == 0 ? Array.Empty<CoreFactoryComponent>() : updateList.ToArray();
                    }

                    if (!flags.HasPostUpdate)
                    {
                        postSnapshot = postList.Count == 0 ? Array.Empty<CoreFactoryComponent>() : postList.ToArray();
                    }
                }

                byComponent[componentId] = component;
                WriteEntitySlotUnlocked(entityId, byComponent);

                if (flags.HasPowerUpdate)
                {
                    powerList.Add(component);
                    powerSnapshot = powerList.ToArray();
                }

                if (flags.HasUpdate)
                {
                    updateList.Add(component);
                    updateSnapshot = updateList.ToArray();
                }

                if (flags.HasPostUpdate)
                {
                    postList.Add(component);
                    postSnapshot = postList.ToArray();
                }

                return previous;
            }
        }

        public CoreFactoryComponent[]? RemoveEntity(int entityId, Dictionary<string, ComponentDescriptor?>? matches = null,
            List<CoreFactoryComponent>? retained = null)
        {
            lock (syncRoot)
            {
                if (!byEntity.TryGetValue(entityId, out var byComponent))
                {
                    return null;
                }

                var removed = byComponent.Values.ToArray();
                if (matches != null)
                {
                    var count = 0;
                    foreach (var component in removed)
                    {
                        if (matches.TryGetValue(component.RuntimeKey, out var descriptor))
                        {
                            matches.Remove(component.RuntimeKey);
                            if (descriptor != null) retained!.Add(component);
                            continue;
                        }

                        byComponent.Remove(component.RuntimeKey);
                        removed[count++] = component;
                    }

                    if (count == 0) return null;
                    Array.Resize(ref removed, count);
                }

                if (matches == null || byComponent.Count == 0)
                {
                    byEntity.Remove(entityId);
                    ClearEntitySlotUnlocked(entityId);
                }
                else
                {
                    WriteEntitySlotUnlocked(entityId, byComponent);
                }

                for (var i = 0; i < removed.Length; i++)
                {
                    RemoveFromHookListsUnlocked(removed[i]);
                }

                powerSnapshot = powerList.Count == 0 ? Array.Empty<CoreFactoryComponent>() : powerList.ToArray();
                updateSnapshot = updateList.Count == 0 ? Array.Empty<CoreFactoryComponent>() : updateList.ToArray();
                postSnapshot = postList.Count == 0 ? Array.Empty<CoreFactoryComponent>() : postList.ToArray();
                return removed;
            }
        }

        public void InvalidateSnapshots()
        {
            lock (syncRoot)
            {
                entitySlots = Array.Empty<object?>();
                powerSnapshot = updateSnapshot = postSnapshot = Array.Empty<CoreFactoryComponent>();
            }
        }

        public IEnumerable<CoreFactoryComponent> DetachedComponents() => byEntity.Values.SelectMany(group => group.Values);

        public CoreFactoryComponent[] GetPowerSnapshot() => powerSnapshot;
        public CoreFactoryComponent[] GetUpdateSnapshot() => updateSnapshot;
        public CoreFactoryComponent[] GetPostSnapshot() => postSnapshot;

        public (int EntityId, CoreFactoryComponent Component)[] GetAllForExport()
        {
            lock (syncRoot)
            {
                var result = new List<(int EntityId, CoreFactoryComponent Component)>();
                foreach (var entityPair in byEntity)
                {
                    foreach (var component in entityPair.Value.Values)
                    {
                        result.Add((entityPair.Key, component));
                    }
                }

                return result.ToArray();
            }
        }

        private void WriteEntitySlotUnlocked(int entityId, Dictionary<string, CoreFactoryComponent> byComponent)
        {
            var slots = entitySlots;
            if (entityId >= slots.Length)
            {
                var nextSize = Math.Max(entityId + 1, Math.Max(64, slots.Length * 2));
                var next = new object?[nextSize];
                Array.Copy(slots, next, slots.Length);
                slots = next;
                entitySlots = slots;
            }

            if (byComponent.Count == 1)
            {
                foreach (var single in byComponent.Values)
                {
                    Volatile.Write(ref slots[entityId], single);
                    return;
                }
            }

            var array = new CoreFactoryComponent[byComponent.Count];
            byComponent.Values.CopyTo(array, 0);
            Volatile.Write(ref slots[entityId], array);
        }

        private void ClearEntitySlotUnlocked(int entityId)
        {
            var slots = entitySlots;
            if ((uint)entityId < (uint)slots.Length)
            {
                Volatile.Write(ref slots[entityId], null);
            }
        }

        private void RemoveFromHookListsUnlocked(CoreFactoryComponent component)
        {
            RemoveInstance(powerList, component);
            RemoveInstance(updateList, component);
            RemoveInstance(postList, component);
        }

        private static void RemoveInstance(List<CoreFactoryComponent> list, CoreFactoryComponent component)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (!ReferenceEquals(list[i], component)) continue;
                list.RemoveAt(i);
                return;
            }
        }
    }

    private sealed record PendingComponentState(int PlanetId, int EntityId, string ComponentId, byte[] Data, int ProtoId);
}

internal static class EntityLifecycleRuntimePatches
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.Free))]
    internal static void FreeFactory(PlanetFactory __instance)
    {
        EntityLifecycleRuntime.FreeFactory(__instance);
        PlanetLifecycleRuntime.FreeFactory(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.CreateEntityLogicComponents))]
    internal static void CreateEntityLogicComponents(PlanetFactory __instance, int entityId, PrefabDesc desc, int prebuildId)
    {
        var parameters = BuildingParameterRuntimePatches.TakePrebuildParameters(__instance, entityId, prebuildId);
        if (EntityLifecycleRuntime.AttachComponents(__instance, entityId, desc, prebuildId) && parameters != null)
            BuildingParameterRuntime.ApplyPrebuild(entityId, parameters, __instance);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.UpgradeEntityWithComponents))]
    internal static void BeforeUpgrade(PlanetFactory __instance, int entityId, ItemProto newProto, out EntityLifecycleRuntime.EntityChange? __state)
    {
        __state = EntityLifecycleRuntime.BeforeUpgrade(__instance, entityId, newProto);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.UpgradeEntityWithComponents))]
    internal static void AfterUpgrade(PlanetFactory __instance, int entityId, ItemProto newProto, EntityLifecycleRuntime.EntityChange? __state)
    {
        if (__state == null) return;
        using (__state) EntityLifecycleRuntime.UpgradeComponents(__instance, entityId, newProto, __state);
    }

    [HarmonyFinalizer]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.UpgradeEntityWithComponents))]
    internal static void FinishUpgrade(EntityLifecycleRuntime.EntityChange? __state) => __state?.Dispose();

    [HarmonyPrefix]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.RemoveEntityWithComponents))]
    private static void RemoveEntityWithComponents(PlanetFactory __instance, int id)
    {
        EntityLifecycleRuntime.RemoveComponents(__instance, id);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameData), nameof(GameData.GetOrCreateFactory))]
    private static void GetOrCreateFactory(PlanetFactory __result)
    {
        EntityLifecycleRuntime.EnsureFactory(__result);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(PowerSystem), nameof(PowerSystem.GameTick))]
    private static void PowerSystemGameTick(PowerSystem __instance, long time, bool isActive)
    {
        EntityLifecycleRuntime.PowerUpdate(__instance.factory, time, isActive);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(FactorySystem), nameof(FactorySystem.GameTick))]
    private static void FactorySystemGameTick(FactorySystem __instance, long time, bool isActive)
    {
        EntityLifecycleRuntime.Update(__instance.factory, time, isActive);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(FactorySystem), nameof(FactorySystem.GameTickLabOutputToNext))]
    private static void FactorySystemGameTickLabOutputToNext(FactorySystem __instance, long time)
    {
        EntityLifecycleRuntime.PostUpdate(__instance.factory, time);
    }
}
