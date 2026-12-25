using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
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
    private static readonly object IndexSyncRoot = new();
    private static volatile PlanetSystemBucket?[] bucketsByIndex = Array.Empty<PlanetSystemBucket?>();
    private static int activeDrawCount;
    private static int activePowerCount;
    private static int activePreCount;
    private static int activeUpdateCount;
    private static int activePostCount;
    private static int totalSystemCount;

    internal static bool HasPre => Volatile.Read(ref activePreCount) != 0 || SimulationEvents.BeforeFactoryTick.Snapshot.Length != 0;
    internal static bool HasUpdate => Volatile.Read(ref activeUpdateCount) != 0 || SimulationEvents.FactoryTick.Snapshot.Length != 0;
    internal static bool HasPost => Volatile.Read(ref activePostCount) != 0 || SimulationEvents.AfterLabOutput.Snapshot.Length != 0;

    public static void Initialize()
    {
        DspCore.Saves.Register(SaveKey, new SaveHandler(), CoreLoadOrder.Postload);
    }

    public static bool TryGet<T>(PlanetFactory factory, string systemId, out T system)
        where T : CorePlanetSystem
    {
        system = null!;
        if (Volatile.Read(ref totalSystemCount) == 0)
        {
            return false;
        }

        var bucket = TryGetBucketFast(factory);
        return bucket != null && !string.IsNullOrWhiteSpace(systemId) && bucket.TryGet(DspCore.PlanetSystems.Keys.Resolve(systemId), out system);
    }

    public static void EnsureFactory(PlanetFactory factory)
    {
        if (factory?.planet == null || DspCore.PlanetSystems.IsEmpty)
        {
            return;
        }

        var descriptors = DspCore.PlanetSystems.GetSnapshot();
        var planetId = factory.planet.id;
        var bucket = GetOrCreateBucket(factory, planetId);
        for (var i = 0; i < descriptors.Length; i++)
        {
            var descriptor = descriptors[i];
            if (bucket.Contains(descriptor.SystemId))
            {
                continue;
            }

            var system = CreateSystem(descriptor, factory);
            if (system == null)
            {
                continue;
            }

            var flags = GetHookFlags(system.GetType());
            var replaced = bucket.Add(descriptor.SystemId, system, flags);
            UpdateHookCounters(replaced, flags);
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
        foreach (var callback in SimulationEvents.FactoryDraw.Snapshot)
        {
            try { callback(factory); }
            catch (Exception ex) { DspCore.Errors.ReportException("DSPCore.Simulation", ex); }
        }
        if (Volatile.Read(ref activeDrawCount) == 0)
        {
            return;
        }

        var bucket = TryGetBucketFast(factory);
        if (bucket == null)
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
                ReportSystemFailure(system.RuntimeKey, ex);
            }
        }
    }

    public static void PowerUpdate(PlanetFactory factory, long time, bool isActive)
    {
        SimulationEvents.Raise(SimulationEvents.PowerTick, factory, time, isActive);
        if (Volatile.Read(ref activePowerCount) == 0)
        {
            return;
        }

        var bucket = TryGetBucketFast(factory);
        if (bucket == null)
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
                ReportSystemFailure(system.RuntimeKey, ex);
            }
        }
    }

    public static void PreUpdate(PlanetFactory factory, long time, bool isActive)
    {
        SimulationEvents.Raise(SimulationEvents.BeforeFactoryTick, factory, time, isActive);
        if (Volatile.Read(ref activePreCount) == 0)
        {
            return;
        }

        var bucket = TryGetBucketFast(factory);
        if (bucket == null)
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
                ReportSystemFailure(system.RuntimeKey, ex);
            }
        }
    }

    public static void Update(PlanetFactory factory, long time, bool isActive)
    {
        SimulationEvents.Raise(SimulationEvents.FactoryTick, factory, time, isActive);
        if (Volatile.Read(ref activeUpdateCount) == 0)
        {
            return;
        }

        var bucket = TryGetBucketFast(factory);
        if (bucket == null)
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
                ReportSystemFailure(system.RuntimeKey, ex);
            }
        }
    }

    public static void PostUpdate(PlanetFactory factory, long time)
    {
        SimulationEvents.Raise(SimulationEvents.AfterLabOutput, factory, time);
        if (Volatile.Read(ref activePostCount) == 0)
        {
            return;
        }

        var bucket = TryGetBucketFast(factory);
        if (bucket == null)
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
                ReportSystemFailure(system.RuntimeKey, ex);
            }
        }
    }

    private static PlanetSystemBucket? TryGetBucketFast(PlanetFactory? factory)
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

    private static PlanetSystemBucket GetOrCreateBucket(PlanetFactory factory, int planetId)
    {
        if (!BucketsByPlanet.TryGetValue(planetId, out var bucket))
            bucket = BucketsByPlanet.GetOrAdd(planetId, new PlanetSystemBucket(planetId, factory));
        if (bucket.Factory != factory)
        {
            // A replacement factory can arrive before the old factory's Free hook.
            FreeFactory(bucket.Factory);
            bucket = BucketsByPlanet.GetOrAdd(planetId, new PlanetSystemBucket(planetId, factory));
            if (bucket.Factory != factory) throw new InvalidOperationException("Factory changed during cleanup.");
        }
        CacheBucketByIndex(factory.index, bucket);
        return bucket;
    }

    private static void CacheBucketByIndex(int factoryIndex, PlanetSystemBucket bucket)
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
                var next = new PlanetSystemBucket?[nextSize];
                Array.Copy(current, next, current.Length);
                current = next;
                bucketsByIndex = current;
            }

            current[factoryIndex] = bucket;
        }
    }

    private static void UpdateHookCounters(CorePlanetSystem? replaced, PlanetHookFlags addedFlags)
    {
        if (replaced != null) RemoveHookCounters(replaced);
        Interlocked.Increment(ref totalSystemCount);
        if (addedFlags.HasDraw) Interlocked.Increment(ref activeDrawCount);
        if (addedFlags.HasPower) Interlocked.Increment(ref activePowerCount);
        if (addedFlags.HasPre) Interlocked.Increment(ref activePreCount);
        if (addedFlags.HasUpdate) Interlocked.Increment(ref activeUpdateCount);
        if (addedFlags.HasPost) Interlocked.Increment(ref activePostCount);
    }

    private static void RemoveHookCounters(CorePlanetSystem system)
    {
        var old = GetHookFlags(system.GetType());
        Interlocked.Decrement(ref totalSystemCount);
        if (old.HasDraw) Interlocked.Decrement(ref activeDrawCount);
        if (old.HasPower) Interlocked.Decrement(ref activePowerCount);
        if (old.HasPre) Interlocked.Decrement(ref activePreCount);
        if (old.HasUpdate) Interlocked.Decrement(ref activeUpdateCount);
        if (old.HasPost) Interlocked.Decrement(ref activePostCount);
    }

    internal static void FreeFactory(PlanetFactory factory)
    {
        var bucket = TryGetBucketFast(factory);
        if (bucket == null) return;
        if (!((ICollection<KeyValuePair<int, PlanetSystemBucket>>)BucketsByPlanet)
            .Remove(new KeyValuePair<int, PlanetSystemBucket>(bucket.PlanetId, bucket))) return;
        lock (IndexSyncRoot)
        {
            var index = factory.index;
            if ((uint)index < (uint)bucketsByIndex.Length && bucketsByIndex[index] == bucket) bucketsByIndex[index] = null;
        }
        var systems = bucket.GetAllForExport();
        foreach (var system in systems) RemoveHookCounters(system);
        foreach (var system in systems)
        {
            try { system.Free(); }
            catch (Exception ex) { ReportSystemFailure(system.RuntimeKey, ex); }
        }
    }

    internal static void ClearAllState() => ClearExcept(null);

    private static void ClearExcept(HashSet<PlanetFactory>? retained)
    {
        var previous = BucketsByPlanet.Values;
        BucketsByPlanet.Clear();
        lock (IndexSyncRoot)
        {
            bucketsByIndex = Array.Empty<PlanetSystemBucket?>();
        }

        lock (PendingSyncRoot)
        {
            PendingByPlanet.Clear();
        }

        Volatile.Write(ref totalSystemCount, 0);
        Volatile.Write(ref activeDrawCount, 0);
        Volatile.Write(ref activePowerCount, 0);
        Volatile.Write(ref activePreCount, 0);
        Volatile.Write(ref activeUpdateCount, 0);
        Volatile.Write(ref activePostCount, 0);

        // Mods can create the birth factory before GameData.NewGame returns. Retain only
        // systems belonging to the exact new factories, never a previous game's planet IDs.
        if (retained != null)
        {
            foreach (var bucket in previous)
            {
                foreach (var system in bucket.GetAllForExport())
                {
                    if (system.Factory == null || !retained.Contains(system.Factory)) continue;
                    var current = GetOrCreateBucket(system.Factory, bucket.PlanetId);
                    var flags = GetHookFlags(system.GetType());
                    UpdateHookCounters(current.Add(system.RuntimeKey, system, flags), flags);
                }
            }
        }

        // Detach the old fast tables before invoking mod code, outside the bucket locks.
        foreach (var bucket in previous)
        {
            foreach (var system in bucket.GetAllForExport())
            {
                if (system.Factory != null && retained?.Contains(system.Factory) == true) continue;
                try
                {
                    system.Free();
                }
                catch (Exception ex)
                {
                    ReportSystemFailure(system.RuntimeKey, ex);
                }
            }
        }
    }

    private static CorePlanetSystem? CreateSystem(PlanetSystemDescriptor descriptor, PlanetFactory factory)
    {
        try
        {
            var system = descriptor.Factory(factory);
            if (system == null)
            {
                return null;
            }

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
                var index = pending.FindIndex(item => DspCore.PlanetSystems.Keys.Resolve(item.SystemId) == systemId);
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
        DspCore.Errors.ReportException(LocalKeyIndex.Owner(owner), ex, new ErrorDiagnosticContext(Note: owner));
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

    private sealed class SaveHandler : INewGameSystemHandler, IOptionalSaveHandler
    {
        public bool HasData => Volatile.Read(ref totalSystemCount) != 0 || !PendingByPlanet.IsEmpty;

        public void Export(BinaryWriter writer)
        {
            var records = new List<(int PlanetId, string SystemId, byte[] Data)>();
            foreach (var planetPair in BucketsByPlanet)
            {
                foreach (var system in planetPair.Value.GetAllForExport())
                {
                    var data = SaveRuntime.CaptureLifecycleRecord(LocalKeyIndex.Owner(system.RuntimeKey), system.Export);
                    if (data != null) records.Add((planetPair.Key, system.RuntimeKey, data));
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
            ClearAllState();

            var version = reader.ReadInt32();
            if (version > SaveVersion)
            {
                DspCore.Logger?.LogWarning($"DSPCore planet lifecycle save version {version} is newer than runtime version {SaveVersion}.");
            }

            var count = reader.ReadInt32();
            var stream = reader.BaseStream;
            if (count < 0 || count > SaveBlockFormat.DefaultMaximumListCount || count > (stream.Length - stream.Position) / 9)
                throw new InvalidDataException("Invalid planet system count.");
            lock (PendingSyncRoot)
            {
                for (var i = 0; i < count; i++)
                {
                    var state = new PendingSystemState(reader.ReadInt32(), LegacyModSaveReader.ReadBoundedString(reader, stream, stream.Length, 4096), SaveBlockFormat.ReadPayload(reader));
                    if (!PendingByPlanet.TryGetValue(state.PlanetId, out var pending))
                    {
                        pending = new List<PendingSystemState>();
                        PendingByPlanet[state.PlanetId] = pending;
                    }

                    pending.Add(state);
                }
            }

            foreach (var factory in LoadedFactories(GameMain.data))
            {
                EnsureFactory(factory);
            }
        }

        public void InitializeNewGame(GameData game)
        {
            var factories = new HashSet<PlanetFactory>(LoadedFactories(game));
            ClearExcept(factories);
            foreach (var factory in factories) EnsureFactory(factory);
        }

        public void IntoOtherSave()
        {
            ClearAllState();
            foreach (var factory in LoadedFactories(GameMain.data))
            {
                EnsureFactory(factory);
            }
        }
    }

    private static IEnumerable<PlanetFactory> LoadedFactories(GameData? data)
    {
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

        public PlanetSystemBucket(int planetId, PlanetFactory factory)
        {
            Factory = factory;
            PlanetId = planetId;
        }

        public PlanetFactory Factory { get; }
        public int PlanetId { get; }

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

        public CorePlanetSystem? Add(string systemId, CorePlanetSystem system, PlanetHookFlags flags)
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
                    if (!flags.HasDraw) drawSnapshot = drawList.Count == 0 ? Array.Empty<CorePlanetSystem>() : drawList.ToArray();
                    if (!flags.HasPower) powerSnapshot = powerList.Count == 0 ? Array.Empty<CorePlanetSystem>() : powerList.ToArray();
                    if (!flags.HasPre) preSnapshot = preList.Count == 0 ? Array.Empty<CorePlanetSystem>() : preList.ToArray();
                    if (!flags.HasUpdate) updateSnapshot = updateList.Count == 0 ? Array.Empty<CorePlanetSystem>() : updateList.ToArray();
                    if (!flags.HasPost) postSnapshot = postList.Count == 0 ? Array.Empty<CorePlanetSystem>() : postList.ToArray();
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

                return previous;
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
    private const int AfterFacilities = 1710;
    private const int AfterLabOutput = 1810;

    // Extend the task list before the game sizes its arrays and builds its index.
    // Both dispatchers then use the same native barriers, including on exception paths.
    [HarmonyTranspiler]
    [HarmonyPatch(typeof(ThreadManager), "SetTaskEnumType")]
    private static IEnumerable<CodeInstruction> AddFactoryPhases(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var getValues = AccessTools.Method(typeof(Enum), nameof(Enum.GetValues), new[] { typeof(Type) });
        var getName = AccessTools.Method(typeof(Enum), nameof(Enum.GetName), new[] { typeof(Type), typeof(object) });
        var values = code.Single(op => op.Calls(getValues));
        var name = code.Single(op => op.Calls(getName));
        values.operand = AccessTools.Method(typeof(PlanetLifecycleRuntimePatches), nameof(TaskValues));
        name.operand = AccessTools.Method(typeof(PlanetLifecycleRuntimePatches), nameof(TaskName));
        return code;
    }

    internal static Array TaskValues(Type type)
    {
        var values = Enum.GetValues(type);
        if (type != typeof(EGameLogicTask)) return values;
        int[] tasks = (int[])values;
        if (Array.IndexOf(tasks, AfterFacilities) >= 0 || Array.IndexOf(tasks, AfterLabOutput) >= 0)
            throw new InvalidOperationException("Factory phase numbers overlap native game tasks.");
        var result = new int[tasks.Length + 2];
        tasks.CopyTo(result, 0);
        result[tasks.Length] = AfterFacilities;
        result[tasks.Length + 1] = AfterLabOutput;
        Array.Sort(result);
        return result;
    }

    private static string? TaskName(Type type, object value) => type == typeof(EGameLogicTask) ? value switch
    {
        AfterFacilities => "DSPCoreFactoryUpdate",
        AfterLabOutput => "DSPCoreAfterLabOutput",
        _ => Enum.GetName(type, value)
    } : Enum.GetName(type, value);

    // ProcessFrame invokes each task once with ordinal -1 on the main thread. Its
    // barrier is after each task ending in zero, not after the last worker callback.
    [HarmonyPostfix]
    [HarmonyPatch(typeof(GameLogic), "OnGameLogicFrame")]
    internal static void MainThreadPhase(int iTask, int threadOrdinal, int threadCount, PlanetFactory[] ___factories,
        int ___factoryCount, PlanetFactory ___localLoadedFactory, long ___timei)
    {
        if (threadOrdinal != -1 || threadCount < 2) return;
        switch (iTask)
        {
            // Pre-production is dispatched before the construction barrier, so no
            // worker can enter facility production until all subscriptions return.
            case 1400 when PlanetLifecycleRuntime.HasPre:
                for (int i = 0; i < ___factoryCount; i++)
                    PlanetLifecycleRuntime.PreUpdate(___factories[i], ___timei, ___factories[i] == ___localLoadedFactory);
                break;
            case AfterFacilities when PlanetLifecycleRuntime.HasUpdate || EntityLifecycleRuntime.HasUpdate:
                // 1700 joins production. Workers wait at 1710 before transport.
                for (int i = 0; i < ___factoryCount; i++)
                {
                    var factory = ___factories[i];
                    bool active = factory == ___localLoadedFactory;
                    EntityLifecycleRuntime.Update(factory, ___timei, active);
                    PlanetLifecycleRuntime.Update(factory, ___timei, active);
                }
                break;
            case AfterLabOutput when PlanetLifecycleRuntime.HasPost || EntityLifecycleRuntime.HasPost:
                // 1800 joins lab output. Workers wait at 1810 before inserters.
                for (int i = 0; i < ___factoryCount; i++)
                {
                    EntityLifecycleRuntime.PostUpdate(___factories[i], ___timei);
                    PlanetLifecycleRuntime.PostUpdate(___factories[i], ___timei);
                }
                break;
        }
    }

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
