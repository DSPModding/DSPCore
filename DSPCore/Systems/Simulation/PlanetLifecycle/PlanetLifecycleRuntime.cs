using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace DSPCore;

internal static class PlanetLifecycleRuntime
{
    private const int SaveVersion = 1;
    private const string SaveKey = "DSPCore.PlanetLifecycle";
    private static readonly ConcurrentDictionary<int, PlanetSystemBucket> BucketsByPlanet = new();
    private static readonly ConcurrentDictionary<int, List<PendingSystemState>> PendingByPlanet = new();
    private static readonly ConcurrentDictionary<Type, PlanetHookFlags> HookFlagsCache = new();
    private static readonly object PendingSyncRoot = new();

    public static void Initialize()
    {
        DspCore.Saves.Register(SaveKey, new SaveHandler(), CoreLoadOrder.Postload);
    }

    public static bool TryGet<T>(PlanetFactory factory, string systemId, out T system)
        where T : CorePlanetSystem
    {
        system = null!;
        if (factory?.planet == null || !BucketsByPlanet.TryGetValue(factory.planet.id, out var bucket))
        {
            return false;
        }

        return bucket.TryGet(systemId, out system);
    }

    public static void EnsureFactory(PlanetFactory factory)
    {
        if (factory?.planet == null)
        {
            return;
        }

        var planetId = factory.planet.id;
        var bucket = BucketsByPlanet.GetOrAdd(planetId, static _ => new PlanetSystemBucket());
        foreach (var descriptor in DspCore.PlanetSystems.GetAll())
        {
            if (bucket.Contains(descriptor.SystemId))
            {
                continue;
            }

            var system = CreateSystem(descriptor, factory);
            if (system == null)
            {
                continue;
            }

            bucket.Add(descriptor.SystemId, system, GetHookFlags(system.GetType()));
            ImportOrInitialize(planetId, descriptor.SystemId, system);
            try
            {
                system.Init();
            }
            catch (Exception ex)
            {
                ReportSystemFailure(descriptor.SystemId, ex);
            }
        }
    }

    public static void DrawUpdate(PlanetFactory factory)
    {
        if (factory?.planet == null || !BucketsByPlanet.TryGetValue(factory.planet.id, out var bucket))
        {
            return;
        }

        var systems = bucket.GetDrawSnapshot();
        for (var i = 0; i < systems.Length; i++)
        {
            var system = systems[i];
            try
            {
                system.DrawUpdate();
            }
            catch (Exception ex)
            {
                ReportSystemFailure(system.SystemId, ex);
            }
        }
    }

    public static void PowerUpdate(PlanetFactory factory, long time, bool isActive)
    {
        if (factory?.planet == null || !BucketsByPlanet.TryGetValue(factory.planet.id, out var bucket))
        {
            return;
        }

        var systems = bucket.GetPowerSnapshot();
        for (var i = 0; i < systems.Length; i++)
        {
            var system = systems[i];
            try
            {
                system.PowerUpdate(time, isActive);
            }
            catch (Exception ex)
            {
                ReportSystemFailure(system.SystemId, ex);
            }
        }
    }

    public static void PreUpdate(PlanetFactory factory, long time, bool isActive)
    {
        if (factory?.planet == null || !BucketsByPlanet.TryGetValue(factory.planet.id, out var bucket))
        {
            return;
        }

        var systems = bucket.GetPreSnapshot();
        for (var i = 0; i < systems.Length; i++)
        {
            var system = systems[i];
            try
            {
                system.PreUpdate(time, isActive);
            }
            catch (Exception ex)
            {
                ReportSystemFailure(system.SystemId, ex);
            }
        }
    }

    public static void Update(PlanetFactory factory, long time, bool isActive)
    {
        if (factory?.planet == null || !BucketsByPlanet.TryGetValue(factory.planet.id, out var bucket))
        {
            return;
        }

        var systems = bucket.GetUpdateSnapshot();
        for (var i = 0; i < systems.Length; i++)
        {
            var system = systems[i];
            try
            {
                system.Update(time, isActive);
            }
            catch (Exception ex)
            {
                ReportSystemFailure(system.SystemId, ex);
            }
        }
    }

    public static void PostUpdate(PlanetFactory factory, long time)
    {
        if (factory?.planet == null || !BucketsByPlanet.TryGetValue(factory.planet.id, out var bucket))
        {
            return;
        }

        var systems = bucket.GetPostSnapshot();
        for (var i = 0; i < systems.Length; i++)
        {
            var system = systems[i];
            try
            {
                system.PostUpdate(time);
            }
            catch (Exception ex)
            {
                ReportSystemFailure(system.SystemId, ex);
            }
        }
    }

    private static CorePlanetSystem? CreateSystem(PlanetSystemDescriptor descriptor, PlanetFactory factory)
    {
        try
        {
            var system = descriptor.Factory(factory);
            system.InitializeContext(descriptor.SystemId, factory);
            return system;
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            DspCore.Logger?.LogError($"Failed to create DSPCore planet system {descriptor.SystemId}: {ex}");
            return null;
        }
    }

    private static void ImportOrInitialize(int planetId, string systemId, CorePlanetSystem system)
    {
        PendingSystemState? state = null;
        lock (PendingSyncRoot)
        {
            if (PendingByPlanet.TryGetValue(planetId, out var pending))
            {
                var index = pending.FindIndex(item => item.SystemId == systemId);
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
                system.Import(reader);
            }
            catch (Exception ex)
            {
                ReportSystemFailure(systemId, ex);
            }

            return;
        }

        try
        {
            system.IntoOtherSave();
        }
        catch (Exception ex)
        {
            ReportSystemFailure(systemId, ex);
        }
    }

    private static void ReportSystemFailure(string owner, Exception ex)
    {
        DspCore.Errors.ReportException(owner, ex);
        DspCore.Logger?.LogError($"DSPCore planet system callback failed for {owner}: {ex}");
    }

    private static PlanetHookFlags GetHookFlags(Type type)
    {
        return HookFlagsCache.GetOrAdd(type, static candidate => new PlanetHookFlags(
            IsOverridden(candidate, nameof(CorePlanetSystem.DrawUpdate), Type.EmptyTypes),
            IsOverridden(candidate, nameof(CorePlanetSystem.PowerUpdate), new[] { typeof(long), typeof(bool) }),
            IsOverridden(candidate, nameof(CorePlanetSystem.PreUpdate), new[] { typeof(long), typeof(bool) }),
            IsOverridden(candidate, nameof(CorePlanetSystem.Update), new[] { typeof(long), typeof(bool) }),
            IsOverridden(candidate, nameof(CorePlanetSystem.PostUpdate), new[] { typeof(long) })));
    }

    private static bool IsOverridden(Type type, string methodName, Type[] parameterTypes)
    {
        var method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public, null, parameterTypes, null);
        return method != null && method.DeclaringType != typeof(CorePlanetSystem);
    }

    private sealed class SaveHandler : ICoreSaveHandler
    {
        public void Export(BinaryWriter writer)
        {
            var records = new List<(int PlanetId, string SystemId, byte[] Data)>();
            foreach (var planetPair in BucketsByPlanet)
            {
                foreach (var system in planetPair.Value.GetAllForExport())
                {
                    using var stream = new MemoryStream();
                    using (var blockWriter = new BinaryWriter(stream))
                    {
                        system.Export(blockWriter);
                    }

                    records.Add((planetPair.Key, system.SystemId, stream.ToArray()));
                }
            }

            lock (PendingSyncRoot)
            {
                foreach (var pendingList in PendingByPlanet.Values)
                {
                    foreach (var pending in pendingList)
                    {
                        records.Add((pending.PlanetId, pending.SystemId, pending.Data));
                    }
                }
            }

            writer.Write(SaveVersion);
            writer.Write(records.Count);
            foreach (var record in records)
            {
                writer.Write(record.PlanetId);
                writer.Write(record.SystemId);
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
                DspCore.Logger?.LogWarning($"DSPCore planet lifecycle save version {version} is newer than runtime version {SaveVersion}.");
            }

            var count = reader.ReadInt32();
            lock (PendingSyncRoot)
            {
                for (var i = 0; i < count; i++)
                {
                    var state = new PendingSystemState(reader.ReadInt32(), reader.ReadString(), reader.ReadBytes(reader.ReadInt32()));
                    if (!PendingByPlanet.TryGetValue(state.PlanetId, out var pending))
                    {
                        pending = new List<PendingSystemState>();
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

    private readonly struct PlanetHookFlags
    {
        public PlanetHookFlags(bool hasDraw, bool hasPower, bool hasPre, bool hasUpdate, bool hasPost)
        {
            HasDraw = hasDraw;
            HasPower = hasPower;
            HasPre = hasPre;
            HasUpdate = hasUpdate;
            HasPost = hasPost;
        }

        public bool HasDraw { get; }
        public bool HasPower { get; }
        public bool HasPre { get; }
        public bool HasUpdate { get; }
        public bool HasPost { get; }
    }

    private sealed class PlanetSystemBucket
    {
        private readonly object syncRoot = new();
        private readonly Dictionary<string, CorePlanetSystem> bySystem = new(StringComparer.Ordinal);
        private readonly List<CorePlanetSystem> drawList = new();
        private readonly List<CorePlanetSystem> powerList = new();
        private readonly List<CorePlanetSystem> preList = new();
        private readonly List<CorePlanetSystem> updateList = new();
        private readonly List<CorePlanetSystem> postList = new();
        private volatile CorePlanetSystem[] drawSnapshot = Array.Empty<CorePlanetSystem>();
        private volatile CorePlanetSystem[] powerSnapshot = Array.Empty<CorePlanetSystem>();
        private volatile CorePlanetSystem[] preSnapshot = Array.Empty<CorePlanetSystem>();
        private volatile CorePlanetSystem[] updateSnapshot = Array.Empty<CorePlanetSystem>();
        private volatile CorePlanetSystem[] postSnapshot = Array.Empty<CorePlanetSystem>();

        public bool Contains(string systemId)
        {
            lock (syncRoot)
            {
                return bySystem.ContainsKey(systemId);
            }
        }

        public bool TryGet<T>(string systemId, out T system)
            where T : CorePlanetSystem
        {
            lock (syncRoot)
            {
                if (bySystem.TryGetValue(systemId, out var candidate) && candidate is T typed)
                {
                    system = typed;
                    return true;
                }
            }

            system = null!;
            return false;
        }

        public void Add(string systemId, CorePlanetSystem system, PlanetHookFlags flags)
        {
            lock (syncRoot)
            {
                if (bySystem.TryGetValue(systemId, out var previous))
                {
                    drawList.Remove(previous);
                    powerList.Remove(previous);
                    preList.Remove(previous);
                    updateList.Remove(previous);
                    postList.Remove(previous);
                }

                bySystem[systemId] = system;
                if (flags.HasDraw)
                {
                    drawList.Add(system);
                    drawSnapshot = drawList.ToArray();
                }

                if (flags.HasPower)
                {
                    powerList.Add(system);
                    powerSnapshot = powerList.ToArray();
                }

                if (flags.HasPre)
                {
                    preList.Add(system);
                    preSnapshot = preList.ToArray();
                }

                if (flags.HasUpdate)
                {
                    updateList.Add(system);
                    updateSnapshot = updateList.ToArray();
                }

                if (flags.HasPost)
                {
                    postList.Add(system);
                    postSnapshot = postList.ToArray();
                }
            }
        }

        public CorePlanetSystem[] GetDrawSnapshot() => drawSnapshot;
        public CorePlanetSystem[] GetPowerSnapshot() => powerSnapshot;
        public CorePlanetSystem[] GetPreSnapshot() => preSnapshot;
        public CorePlanetSystem[] GetUpdateSnapshot() => updateSnapshot;
        public CorePlanetSystem[] GetPostSnapshot() => postSnapshot;

        public CorePlanetSystem[] GetAllForExport()
        {
            lock (syncRoot)
            {
                return bySystem.Values.ToArray();
            }
        }
    }

    private sealed record PendingSystemState(int PlanetId, string SystemId, byte[] Data);
}

internal static class PlanetLifecycleRuntimePatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameData), nameof(GameData.GetOrCreateFactory))]
    private static void GetOrCreateFactory(PlanetFactory __result)
    {
        PlanetLifecycleRuntime.EnsureFactory(__result);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(FactoryModel), "OnCameraPostRender")]
    private static void FactoryModelOnCameraPostRender(FactoryModel __instance)
    {
        if (__instance.planet?.factory != null)
        {
            PlanetLifecycleRuntime.DrawUpdate(__instance.planet.factory);
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(PowerSystem), nameof(PowerSystem.GameTick))]
    private static void PowerSystemGameTick(PowerSystem __instance, long time, bool isActive)
    {
        PlanetLifecycleRuntime.PowerUpdate(__instance.factory, time, isActive);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(FactorySystem), nameof(FactorySystem.GameTick))]
    private static void FactorySystemPreGameTick(FactorySystem __instance, long time, bool isActive)
    {
        PlanetLifecycleRuntime.PreUpdate(__instance.factory, time, isActive);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(FactorySystem), nameof(FactorySystem.GameTick))]
    private static void FactorySystemPostGameTick(FactorySystem __instance, long time, bool isActive)
    {
        PlanetLifecycleRuntime.Update(__instance.factory, time, isActive);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(FactorySystem), nameof(FactorySystem.GameTickLabOutputToNext))]
    private static void FactorySystemGameTickLabOutputToNext(FactorySystem __instance, long time)
    {
        PlanetLifecycleRuntime.PostUpdate(__instance.factory, time);
    }
}
