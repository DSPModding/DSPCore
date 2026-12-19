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
    private const int SaveVersion = 1;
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

    public static void Initialize()
    {
        DspCore.Saves.Register(SaveKey, new SaveHandler(), CoreLoadOrder.Postload);
    }

    public static bool TryGet<T>(PlanetFactory factory, int entityId, out T component)
        where T : CoreFactoryComponent
    {
        component = null!;
        if (Volatile.Read(ref totalComponentCount) == 0 || entityId <= 0)
        {
            return false;
        }

        var bucket = TryGetBucketFast(factory);
        return bucket != null && bucket.TryGet(entityId, out component);
    }

    public static void EnsureFactory(PlanetFactory factory)
    {
        if (factory?.planet == null || !hasPending)
        {
            return;
        }

        ApplyPending(factory);
    }

    public static void AttachComponents(PlanetFactory factory, int entityId, PrefabDesc desc, int prebuildId)
    {
        var registry = DspCore.Components;
        if (registry.IsEmpty)
        {
            return;
        }

        if (factory?.planet == null || entityId <= 0 || desc == null || entityId >= factory.entityPool.Length || factory.entityPool[entityId].id != entityId)
        {
            return;
        }

        var protoId = factory.entityPool[entityId].protoId;
        var itemCandidates = registry.GetItemCandidates(protoId);
        var modelCandidates = registry.GetModelCandidates(desc.modelIndex);
        var predicateCandidates = registry.GetPredicateCandidates();
        if (itemCandidates == null && modelCandidates == null && predicateCandidates.Length == 0)
        {
            return;
        }

        var planetId = factory.planet.id;
        PlanetEntityBucket? bucket = null;
        if (itemCandidates != null)
        {
            AttachCandidateGroup(itemCandidates, factory, planetId, entityId, desc, prebuildId, ref bucket);
        }

        if (modelCandidates != null)
        {
            AttachCandidateGroup(modelCandidates, factory, planetId, entityId, desc, prebuildId, ref bucket);
        }

        if (predicateCandidates.Length > 0)
        {
            AttachCandidateGroup(predicateCandidates, factory, planetId, entityId, desc, prebuildId, ref bucket);
        }
    }

    private static void AttachCandidateGroup(
        ComponentDescriptor[] candidates,
        PlanetFactory factory,
        int planetId,
        int entityId,
        PrefabDesc desc,
        int prebuildId,
        ref PlanetEntityBucket? bucket)
    {
        for (var i = 0; i < candidates.Length; i++)
        {
            var descriptor = candidates[i];
            if (!Matches(descriptor, factory, entityId, desc))
            {
                continue;
            }

            bucket ??= GetOrCreateBucket(factory, planetId);
            if (bucket.Contains(entityId, descriptor.ComponentId))
            {
                continue;
            }

            var component = CreateComponent(descriptor, factory, entityId, desc, prebuildId);
            if (component == null)
            {
                continue;
            }

            var flags = GetHookFlags(component.GetType());
            var previous = bucket.Add(entityId, descriptor.ComponentId, component, flags);
            UpdateHookCounters(previous, flags);
            ImportOrInitialize(planetId, entityId, descriptor.ComponentId, component);
            if (bucket.IsAttached(component)) SafeOnAdded(descriptor.ComponentId, component, prebuildId);
        }
    }

    public static void RemoveComponents(PlanetFactory factory, int entityId)
    {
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

        var removed = bucket.RemoveEntity(entityId);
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
                ReportComponentFailure(component.ComponentId, ex);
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
                ReportComponentFailure(component.ComponentId, ex);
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
                ReportComponentFailure(component.ComponentId, ex);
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
                ReportComponentFailure(component.ComponentId, ex);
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
            if (candidate != null && candidate.PlanetId == planetId)
            {
                return candidate;
            }
        }

        if (BucketsByPlanet.TryGetValue(planetId, out var bucket))
        {
            CacheBucketByIndex(index, bucket);
            return bucket;
        }

        return null;
    }

    private static PlanetEntityBucket GetOrCreateBucket(PlanetFactory factory, int planetId)
    {
        var bucket = BucketsByPlanet.GetOrAdd(planetId, static id => new PlanetEntityBucket(id));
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

    internal static void ClearAllState()
    {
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
            var component = descriptor.Factory(factory, entityId, desc, prebuildId);
            if (component == null)
            {
                return null;
            }

            component.InitializeContext(descriptor.ComponentId, factory, entityId);
            return component;
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            DspCore.Logger?.LogError($"Failed to create DSPCore component {descriptor.ComponentId}: {ex}");
            return null;
        }
    }

    private static bool Matches(ComponentDescriptor descriptor, PlanetFactory factory, int entityId, PrefabDesc desc)
    {
        try
        {
            return descriptor.Matches(factory, entityId, desc);
        }
        catch (Exception ex)
        {
            ReportComponentFailure(descriptor.OwnerModGuid, ex);
            return false;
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
                var index = pending.FindIndex(item => item.ComponentId == componentId);
                if (index >= 0)
                {
                    state = pending[index];
                    pending.RemoveAt(index);
                    if (pending.Count == 0) RemovePendingEntity(planetId, entityId);
                }
            }
        }

        if (state != null)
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
            var state = snapshot[i];
            var entityId = state.EntityId;
            if (entityId <= 0 || entityId >= factory.entityPool.Length || factory.entityPool[entityId].id != entityId)
            {
                continue;
            }

            if (bucket.Contains(entityId, state.ComponentId))
            {
                continue;
            }

            var model = LDB.models.Select(factory.entityPool[entityId].modelIndex);
            var desc = model?.prefabDesc;
            if (desc == null || !DspCore.Components.TryGet(state.ComponentId, out var descriptor)
                || !Matches(descriptor, factory, entityId, desc))
            {
                continue;
            }

            var component = CreateComponent(descriptor, factory, entityId, desc, 0);
            if (component == null)
            {
                continue;
            }

            var flags = GetHookFlags(component.GetType());
            var previous = bucket.Add(entityId, state.ComponentId, component, flags);
            UpdateHookCounters(previous, flags);
            ImportOrInitialize(planetId, entityId, state.ComponentId, component);
            if (bucket.IsAttached(component)) SafeOnAdded(state.ComponentId, component, 0);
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
        DspCore.Errors.ReportException(owner, ex);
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
            var records = new List<(int PlanetId, int EntityId, string ComponentId, byte[] Data)>();
            foreach (var planetPair in BucketsByPlanet)
            {
                foreach (var item in planetPair.Value.GetAllForExport())
                {
                    var data = SaveRuntime.CaptureLifecycleRecord(item.Component.ComponentId, item.Component.Export);
                    if (data != null) records.Add((planetPair.Key, item.EntityId, item.Component.ComponentId, data));
                }
            }

            lock (PendingSyncRoot)
            {
                foreach (var entities in PendingByPlanet.Values)
                {
                    foreach (var pending in entities.Values.SelectMany(states => states))
                    {
                        records.Add((pending.PlanetId, pending.EntityId, pending.ComponentId, pending.Data));
                    }
                }
            }

            writer.Write(SaveVersion);
            writer.Write(records.Count);
            foreach (var record in records)
            {
                writer.Write(record.PlanetId);
                writer.Write(record.EntityId);
                writer.Write(record.ComponentId);
                writer.Write(record.Data.Length);
                writer.Write(record.Data);
            }
        }

        public void Import(BinaryReader reader)
        {
            ClearAllState();

            var version = reader.ReadInt32();
            if (version > SaveVersion)
            {
                DspCore.Logger?.LogWarning($"DSPCore entity lifecycle save version {version} is newer than runtime version {SaveVersion}.");
            }

            var count = reader.ReadInt32();
            lock (PendingSyncRoot)
            {
                for (var i = 0; i < count; i++)
                {
                    var state = new PendingComponentState(reader.ReadInt32(), reader.ReadInt32(), reader.ReadString(), SaveBlockFormat.ReadPayload(reader));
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

        public PlanetEntityBucket(int planetId)
        {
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

        public bool TryGet<T>(int entityId, out T component)
            where T : CoreFactoryComponent
        {
            var slots = entitySlots;
            if ((uint)entityId < (uint)slots.Length)
            {
                var entry = Volatile.Read(ref slots[entityId]);
                if (entry is T single)
                {
                    component = single;
                    return true;
                }

                if (entry is CoreFactoryComponent[] multiple)
                {
                    for (var i = 0; i < multiple.Length; i++)
                    {
                        if (multiple[i] is T typed)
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

        public CoreFactoryComponent[]? RemoveEntity(int entityId)
        {
            lock (syncRoot)
            {
                if (!byEntity.TryGetValue(entityId, out var byComponent))
                {
                    return null;
                }

                var removed = byComponent.Values.ToArray();
                byEntity.Remove(entityId);
                ClearEntitySlotUnlocked(entityId);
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

    private sealed record PendingComponentState(int PlanetId, int EntityId, string ComponentId, byte[] Data);
}

internal static class EntityLifecycleRuntimePatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.CreateEntityLogicComponents))]
    private static void CreateEntityLogicComponents(PlanetFactory __instance, int entityId, PrefabDesc desc, int prebuildId)
    {
        EntityLifecycleRuntime.AttachComponents(__instance, entityId, desc, prebuildId);
    }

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
