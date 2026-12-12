using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace DSPCore;

internal static class EntityLifecycleRuntime
{
    private const int SaveVersion = 1;
    private const string SaveKey = "DSPCore.EntityLifecycle";
    private static readonly ConcurrentDictionary<int, PlanetEntityBucket> BucketsByPlanet = new();
    private static readonly ConcurrentDictionary<int, List<PendingComponentState>> PendingByPlanet = new();
    private static readonly ConcurrentDictionary<Type, ComponentHookFlags> HookFlagsCache = new();
    private static readonly object PendingSyncRoot = new();

    public static void Initialize()
    {
        DspCore.Saves.Register(SaveKey, new SaveHandler(), CoreLoadOrder.Postload);
    }

    public static bool TryGet<T>(PlanetFactory factory, int entityId, out T component)
        where T : CoreFactoryComponent
    {
        component = null!;
        if (factory?.planet == null || !BucketsByPlanet.TryGetValue(factory.planet.id, out var bucket))
        {
            return false;
        }

        return bucket.TryGet(entityId, out component);
    }

    public static void EnsureFactory(PlanetFactory factory)
    {
        if (factory?.planet == null)
        {
            return;
        }

        BucketsByPlanet.GetOrAdd(factory.planet.id, static _ => new PlanetEntityBucket());
        ApplyPending(factory);
    }

    public static void AttachComponents(PlanetFactory factory, int entityId, PrefabDesc desc, int prebuildId)
    {
        if (factory?.planet == null || entityId <= 0 || desc == null || entityId >= factory.entityPool.Length || factory.entityPool[entityId].id != entityId)
        {
            return;
        }

        EnsureFactory(factory);
        var planetId = factory.planet.id;
        var bucket = BucketsByPlanet.GetOrAdd(planetId, static _ => new PlanetEntityBucket());
        foreach (var descriptor in DspCore.Components.GetAll())
        {
            if (bucket.Contains(entityId, descriptor.ComponentId) || !descriptor.Matches(factory, entityId, desc))
            {
                continue;
            }

            var component = CreateComponent(descriptor, factory, entityId, desc, prebuildId);
            if (component == null)
            {
                continue;
            }

            bucket.Add(entityId, descriptor.ComponentId, component, GetHookFlags(component.GetType()));
            ImportOrInitialize(planetId, entityId, descriptor.ComponentId, component);
            InjectedFieldAccess.SetEntityMarker(factory, entityId, descriptor.ComponentId);
            SafeOnAdded(descriptor.ComponentId, component, prebuildId);
        }
    }

    public static void RemoveComponents(PlanetFactory factory, int entityId)
    {
        if (factory?.planet == null || !BucketsByPlanet.TryGetValue(factory.planet.id, out var bucket))
        {
            return;
        }

        var removed = bucket.RemoveEntity(entityId);
        if (removed == null)
        {
            return;
        }

        for (var i = 0; i < removed.Length; i++)
        {
            var component = removed[i];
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
        if (factory?.planet == null || !BucketsByPlanet.TryGetValue(factory.planet.id, out var bucket))
        {
            return;
        }

        var components = bucket.GetPowerSnapshot();
        for (var i = 0; i < components.Length; i++)
        {
            var component = components[i];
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
        if (factory?.planet == null || !BucketsByPlanet.TryGetValue(factory.planet.id, out var bucket))
        {
            return;
        }

        var components = bucket.GetUpdateSnapshot();
        for (var i = 0; i < components.Length; i++)
        {
            var component = components[i];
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
        if (factory?.planet == null || !BucketsByPlanet.TryGetValue(factory.planet.id, out var bucket))
        {
            return;
        }

        var components = bucket.GetPostSnapshot();
        for (var i = 0; i < components.Length; i++)
        {
            var component = components[i];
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

    private static CoreFactoryComponent? CreateComponent(ComponentDescriptor descriptor, PlanetFactory factory, int entityId, PrefabDesc desc, int prebuildId)
    {
        try
        {
            var component = descriptor.Factory(factory, entityId, desc, prebuildId);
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

    private static void ImportOrInitialize(int planetId, int entityId, string componentId, CoreFactoryComponent component)
    {
        PendingComponentState? state = null;
        lock (PendingSyncRoot)
        {
            if (PendingByPlanet.TryGetValue(planetId, out var pending))
            {
                var index = pending.FindIndex(item => item.EntityId == entityId && item.ComponentId == componentId);
                if (index >= 0)
                {
                    state = pending[index];
                    pending.RemoveAt(index);
                    if (pending.Count == 0)
                    {
                        PendingByPlanet.TryRemove(planetId, out _);
                    }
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

            snapshot = pending.ToArray();
        }

        var bucket = BucketsByPlanet.GetOrAdd(planetId, static _ => new PlanetEntityBucket());
        for (var i = 0; i < snapshot.Length; i++)
        {
            var state = snapshot[i];
            var entityId = state.EntityId;
            if (entityId <= 0 || entityId >= factory.entityPool.Length || factory.entityPool[entityId].id != entityId)
            {
                continue;
            }

            var model = LDB.models.Select(factory.entityPool[entityId].modelIndex);
            var desc = model?.prefabDesc;
            if (desc == null || !DspCore.Components.TryGet(state.ComponentId, out var descriptor))
            {
                continue;
            }

            var component = CreateComponent(descriptor, factory, entityId, desc, 0);
            if (component == null)
            {
                continue;
            }

            bucket.Add(entityId, state.ComponentId, component, GetHookFlags(component.GetType()));
            ImportOrInitialize(planetId, entityId, state.ComponentId, component);
            InjectedFieldAccess.SetEntityMarker(factory, entityId, state.ComponentId);
            SafeOnAdded(state.ComponentId, component, 0);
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

    private sealed class SaveHandler : ICoreSaveHandler
    {
        public void Export(BinaryWriter writer)
        {
            var records = new List<(int PlanetId, int EntityId, string ComponentId, byte[] Data)>();
            foreach (var planetPair in BucketsByPlanet)
            {
                foreach (var item in planetPair.Value.GetAllForExport())
                {
                    using var stream = new MemoryStream();
                    using (var blockWriter = new BinaryWriter(stream))
                    {
                        item.Component.Export(blockWriter);
                    }

                    records.Add((planetPair.Key, item.EntityId, item.Component.ComponentId, stream.ToArray()));
                }
            }

            lock (PendingSyncRoot)
            {
                foreach (var pendingList in PendingByPlanet.Values)
                {
                    foreach (var pending in pendingList)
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
            BucketsByPlanet.Clear();
            lock (PendingSyncRoot)
            {
                PendingByPlanet.Clear();
            }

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
                    var state = new PendingComponentState(reader.ReadInt32(), reader.ReadInt32(), reader.ReadString(), reader.ReadBytes(reader.ReadInt32()));
                    if (!PendingByPlanet.TryGetValue(state.PlanetId, out var pending))
                    {
                        pending = new List<PendingComponentState>();
                        PendingByPlanet[state.PlanetId] = pending;
                    }

                    pending.Add(state);
                }
            }

            foreach (var factory in LoadedFactories())
            {
                EnsureFactory(factory);
            }
        }

        public void IntoOtherSave()
        {
            BucketsByPlanet.Clear();
            lock (PendingSyncRoot)
            {
                PendingByPlanet.Clear();
            }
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

    internal static void ResetForTests()
    {
        BucketsByPlanet.Clear();
        lock (PendingSyncRoot)
        {
            PendingByPlanet.Clear();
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
        private volatile CoreFactoryComponent[] powerSnapshot = Array.Empty<CoreFactoryComponent>();
        private volatile CoreFactoryComponent[] updateSnapshot = Array.Empty<CoreFactoryComponent>();
        private volatile CoreFactoryComponent[] postSnapshot = Array.Empty<CoreFactoryComponent>();

        public bool Contains(int entityId, string componentId)
        {
            lock (syncRoot)
            {
                return byEntity.TryGetValue(entityId, out var byComponent) && byComponent.ContainsKey(componentId);
            }
        }

        public bool TryGet<T>(int entityId, out T component)
            where T : CoreFactoryComponent
        {
            lock (syncRoot)
            {
                if (byEntity.TryGetValue(entityId, out var byComponent))
                {
                    foreach (var candidate in byComponent.Values)
                    {
                        if (candidate is T typed)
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

        public void Add(int entityId, string componentId, CoreFactoryComponent component, ComponentHookFlags flags)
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
                }

                byComponent[componentId] = component;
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

        private void RemoveFromHookListsUnlocked(CoreFactoryComponent component)
        {
            powerList.Remove(component);
            updateList.Remove(component);
            postList.Remove(component);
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
