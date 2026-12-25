using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace DSPCore;

internal static class GalaxyLifecycleRuntime
{
    private const int SaveVersion = 1;
    private const string SaveKey = "DSPCore.GalaxyLifecycle";
    private static readonly object SyncRoot = new();
    private static readonly Dictionary<int, Dictionary<string, CoreStarSystem>> StarSystemsByStar = new();
    private static readonly Dictionary<string, CoreGalaxySystem> GalaxySystems = new(StringComparer.Ordinal);
    private static readonly Dictionary<int, List<PendingSystemState>> PendingStars = new();
    private static readonly List<PendingSystemState> PendingGalaxy = new();
    private static readonly ConcurrentDictionary<Type, bool> GalaxyUpdateOverrideCache = new();
    private static readonly ConcurrentDictionary<Type, bool> StarUpdateOverrideCache = new();
    private static volatile CoreGalaxySystem[] galaxyUpdateSnapshot = Array.Empty<CoreGalaxySystem>();
    private static volatile CoreStarSystem[] starUpdateSnapshot = Array.Empty<CoreStarSystem>();
    private static GalaxyData? ensuredGalaxy;
    private static GalaxyData? stateGalaxy;
    private static int ensuredGalaxyDescriptorCount = -1;
    private static int ensuredStarDescriptorCount = -1;
    private static int ensuredStarCount = -1;
    private static readonly HashSet<string> exceptionGalaxyFactories = new(StringComparer.Ordinal);
    private static readonly HashSet<(int StarId, string SystemId)> exceptionStarFactories = new();
    private static GalaxyData? failureSnapshotGalaxy;
    private static int failureGalaxyDescriptorCount = -1;
    private static int failureStarDescriptorCount = -1;
    private static int failureStarCount = -1;
    private static long stateGeneration;
    [ThreadStatic] private static GalaxyData? initializingGalaxy;

    public static void Initialize()
    {
        DspCore.Saves.Register(SaveKey, new SaveHandler(), CoreLoadOrder.Postload);
    }

    internal static bool TryGetStar<T>(StarData star, string systemId, out T system) where T : CoreStarSystem
    {
        system = null!;
        if (star == null || string.IsNullOrWhiteSpace(systemId)) return false;
        lock (SyncRoot)
        {
            if (!StarSystemsByStar.TryGetValue(star.id, out var systems) ||
                !systems.TryGetValue(DspCore.StarSystems.Keys.Resolve(systemId), out var found) || found is not T typed || !ReferenceEquals(typed.Star, star))
                return false;
            system = typed;
            return true;
        }
    }

    internal static bool TryGetGalaxy<T>(GalaxyData galaxy, string systemId, out T system) where T : CoreGalaxySystem
    {
        system = null!;
        if (galaxy == null || string.IsNullOrWhiteSpace(systemId)) return false;
        lock (SyncRoot)
        {
            if (!GalaxySystems.TryGetValue(DspCore.GalaxySystems.Keys.Resolve(systemId), out var found) || found is not T typed || !ReferenceEquals(typed.Galaxy, galaxy))
                return false;
            system = typed;
            return true;
        }
    }

    public static void EnsureGalaxy(GalaxyData galaxy)
    {
        if (galaxy == null || ReferenceEquals(initializingGalaxy, galaxy)) return;
        var previous = initializingGalaxy;
        initializingGalaxy = galaxy;
        try { EnsureSystems(galaxy); }
        finally { initializingGalaxy = previous; }
    }

    private static void EnsureSystems(GalaxyData galaxy)
    {
        var galaxyDescriptors = DspCore.GalaxySystems.GetAll();
        var starDescriptors = DspCore.StarSystems.GetAll();
        var starCount = galaxy.stars?.Length ?? 0;

        if (ReferenceEquals(ensuredGalaxy, galaxy) &&
            ensuredGalaxyDescriptorCount == galaxyDescriptors.Count &&
            ensuredStarDescriptorCount == starDescriptors.Count &&
            ensuredStarCount == starCount)
        {
            return;
        }

        lock (SyncRoot)
        {
            if ((stateGalaxy != null && !ReferenceEquals(stateGalaxy, galaxy)) ||
                (ensuredGalaxy != null && !ReferenceEquals(ensuredGalaxy, galaxy)))
            {
                ClearAllUnlocked();
            }
            stateGalaxy = galaxy;

            const int MaxEnsurePasses = 16;
            for (var pass = 0; pass < MaxEnsurePasses; pass++)
            {
                galaxyDescriptors = DspCore.GalaxySystems.GetAll();
                starDescriptors = DspCore.StarSystems.GetAll();
                starCount = galaxy.stars?.Length ?? 0;

                if (ReferenceEquals(ensuredGalaxy, galaxy) &&
                    ensuredGalaxyDescriptorCount == galaxyDescriptors.Count &&
                    ensuredStarDescriptorCount == starDescriptors.Count &&
                    ensuredStarCount == starCount)
                {
                    return;
                }

                if (!ReferenceEquals(failureSnapshotGalaxy, galaxy) ||
                    failureGalaxyDescriptorCount != galaxyDescriptors.Count ||
                    failureStarDescriptorCount != starDescriptors.Count ||
                    failureStarCount != starCount)
                {
                    exceptionGalaxyFactories.Clear();
                    exceptionStarFactories.Clear();
                    failureSnapshotGalaxy = galaxy;
                    failureGalaxyDescriptorCount = galaxyDescriptors.Count;
                    failureStarDescriptorCount = starDescriptors.Count;
                    failureStarCount = starCount;
                }

                var generation = stateGeneration;
                var changed = false;
                var retryableNull = false;
                var aborted = false;
                foreach (var descriptor in galaxyDescriptors)
                {
                    if (GalaxySystems.ContainsKey(descriptor.SystemId) ||
                        exceptionGalaxyFactories.Contains(descriptor.SystemId))
                    {
                        continue;
                    }

                    var system = CreateGalaxySystem(descriptor, galaxy, out var failed);
                    if (stateGeneration != generation)
                    {
                        aborted = true;
                        break;
                    }

                    if (system == null)
                    {
                        if (failed) exceptionGalaxyFactories.Add(descriptor.SystemId);
                        else retryableNull = true;
                        continue;
                    }

                    GalaxySystems[descriptor.SystemId] = system;
                    changed = true;
                    ImportOrInitializeGalaxyUnlocked(descriptor.SystemId, system);
                    if (stateGeneration != generation)
                    {
                        aborted = true;
                        break;
                    }

                    SafeCallInit(descriptor.SystemId, system.Init);
                    if (stateGeneration != generation)
                    {
                        aborted = true;
                        break;
                    }
                }

                if (!aborted && galaxy.stars != null)
                {
                    for (var i = 0; i < galaxy.stars.Length; i++)
                    {
                        changed |= EnsureStarUnlocked(galaxy.stars[i], starDescriptors, ref retryableNull, generation, ref aborted);
                        if (aborted) break;
                    }
                }

                if (aborted)
                {
                    return;
                }

                if (changed)
                {
                    RebuildSnapshotsUnlocked();
                }

                if (retryableNull)
                {
                    return;
                }

                if (!ReferenceEquals(DspCore.GalaxySystems.GetAll(), galaxyDescriptors) ||
                    !ReferenceEquals(DspCore.StarSystems.GetAll(), starDescriptors) ||
                    (galaxy.stars?.Length ?? 0) != starCount)
                {
                    continue;
                }

                ensuredGalaxy = galaxy;
                ensuredGalaxyDescriptorCount = galaxyDescriptors.Count;
                ensuredStarDescriptorCount = starDescriptors.Count;
                ensuredStarCount = starCount;
                stateGeneration++;
                return;
            }
        }
    }

    public static void Update(GalaxyData galaxy, long time)
    {
        SimulationEvents.Raise(SimulationEvents.GalaxyTick, galaxy, time);
        if (SimulationEvents.StarTick.Snapshot.Length != 0 && galaxy.stars != null)
            foreach (var star in galaxy.stars)
                if (star != null) SimulationEvents.Raise(SimulationEvents.StarTick, star, time);
        if (DspCore.GalaxySystems.GetAll().Count == 0 && DspCore.StarSystems.GetAll().Count == 0) return;
        EnsureGalaxy(galaxy);

        var galaxies = galaxyUpdateSnapshot;
        for (var i = 0; i < galaxies.Length; i++)
        {
            var system = galaxies[i];
            try
            {
                system.Update(time);
            }
            catch (Exception ex)
            {
                ReportFailure(system.RuntimeKey, ex);
            }
        }

        var stars = starUpdateSnapshot;
        for (var i = 0; i < stars.Length; i++)
        {
            var system = stars[i];
            try
            {
                system.Update(time);
            }
            catch (Exception ex)
            {
                ReportFailure(system.RuntimeKey, ex);
            }
        }
    }

    private static bool EnsureStarUnlocked(StarData? star, IReadOnlyCollection<StarSystemDescriptor> descriptors,
        ref bool retryableNull, long generation, ref bool aborted)
    {
        if (star == null)
        {
            if (descriptors.Count > 0) retryableNull = true;
            return false;
        }

        if (!StarSystemsByStar.TryGetValue(star.id, out var bySystem))
        {
            bySystem = new Dictionary<string, CoreStarSystem>(StringComparer.Ordinal);
            StarSystemsByStar[star.id] = bySystem;
        }

        var changed = false;
        foreach (var descriptor in descriptors)
        {
            var failureKey = (star.id, descriptor.SystemId);
            if (bySystem.ContainsKey(descriptor.SystemId) || exceptionStarFactories.Contains(failureKey))
            {
                continue;
            }

            var system = CreateStarSystem(descriptor, star, out var failed);
            if (stateGeneration != generation)
            {
                aborted = true;
                return false;
            }

            if (system == null)
            {
                if (failed) exceptionStarFactories.Add(failureKey);
                else retryableNull = true;
                continue;
            }

            bySystem[descriptor.SystemId] = system;
            changed = true;
            ImportOrInitializeStarUnlocked(star.id, descriptor.SystemId, system);
            if (stateGeneration != generation)
            {
                aborted = true;
                return false;
            }

            SafeCallInit(descriptor.SystemId, system.Init);
            if (stateGeneration != generation)
            {
                aborted = true;
                return false;
            }
        }

        return changed;
    }

    private static void RebuildSnapshotsUnlocked()
    {
        var galaxies = new List<CoreGalaxySystem>();
        foreach (var system in GalaxySystems.Values)
        {
            if (OverridesGalaxyUpdate(system.GetType()))
            {
                galaxies.Add(system);
            }
        }

        var stars = new List<CoreStarSystem>();
        foreach (var starSystems in StarSystemsByStar.Values)
        {
            foreach (var system in starSystems.Values)
            {
                if (OverridesStarUpdate(system.GetType()))
                {
                    stars.Add(system);
                }
            }
        }

        galaxyUpdateSnapshot = galaxies.Count == 0 ? Array.Empty<CoreGalaxySystem>() : galaxies.ToArray();
        starUpdateSnapshot = stars.Count == 0 ? Array.Empty<CoreStarSystem>() : stars.ToArray();
    }

    private static bool OverridesGalaxyUpdate(Type type)
    {
        return GalaxyUpdateOverrideCache.GetOrAdd(type, static candidate =>
        {
            var method = candidate.GetMethod(nameof(CoreGalaxySystem.Update), BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(long) }, null);
            return method != null && method.DeclaringType != typeof(CoreGalaxySystem);
        });
    }

    private static bool OverridesStarUpdate(Type type)
    {
        return StarUpdateOverrideCache.GetOrAdd(type, static candidate =>
        {
            var method = candidate.GetMethod(nameof(CoreStarSystem.Update), BindingFlags.Instance | BindingFlags.Public, null, new[] { typeof(long) }, null);
            return method != null && method.DeclaringType != typeof(CoreStarSystem);
        });
    }

    private static CoreStarSystem? CreateStarSystem(StarSystemDescriptor descriptor, StarData star, out bool failed)
    {
        failed = false;
        try
        {
            var system = descriptor.Factory(star);
            if (system == null)
            {
                return null;
            }

            system.InitializeContext(descriptor.SystemId, star);
            return system;
        }
        catch (Exception ex)
        {
            failed = true;
            DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            return null;
        }
    }

    private static CoreGalaxySystem? CreateGalaxySystem(GalaxySystemDescriptor descriptor, GalaxyData galaxy, out bool failed)
    {
        failed = false;
        try
        {
            var system = descriptor.Factory(galaxy);
            if (system == null)
            {
                return null;
            }

            system.InitializeContext(descriptor.SystemId, galaxy);
            return system;
        }
        catch (Exception ex)
        {
            failed = true;
            DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            return null;
        }
    }

    private static void ImportOrInitializeStarUnlocked(int starId, string systemId, CoreStarSystem system)
    {
        if (PendingStars.TryGetValue(starId, out var pending))
        {
            var index = pending.FindIndex(item => DspCore.StarSystems.Keys.Resolve(item.SystemId) == systemId);
            if (index >= 0)
            {
                var state = pending[index];
                pending.RemoveAt(index);
                if (pending.Count == 0)
                {
                    PendingStars.Remove(starId);
                }

                try
                {
                    using var stream = new MemoryStream(state.Data);
                    using var reader = new BinaryReader(stream);
                    system.Import(reader);
                }
                catch (Exception ex)
                {
                    ReportFailure(systemId, ex);
                }

                return;
            }
        }

        SafeCallInit(systemId, system.IntoOtherSave);
    }

    private static void ImportOrInitializeGalaxyUnlocked(string systemId, CoreGalaxySystem system)
    {
        var index = PendingGalaxy.FindIndex(item => DspCore.GalaxySystems.Keys.Resolve(item.SystemId) == systemId);
        if (index >= 0)
        {
            var state = PendingGalaxy[index];
            PendingGalaxy.RemoveAt(index);
            try
            {
                using var stream = new MemoryStream(state.Data);
                using var reader = new BinaryReader(stream);
                system.Import(reader);
            }
            catch (Exception ex)
            {
                ReportFailure(systemId, ex);
            }

            return;
        }

        SafeCallInit(systemId, system.IntoOtherSave);
    }

    private static void SafeCallInit(string owner, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            ReportFailure(owner, ex);
        }
    }

    private static void ReportFailure(string owner, Exception ex)
    {
        DspCore.Errors.ReportException(LocalKeyIndex.Owner(owner), ex, new ErrorDiagnosticContext(Note: owner));
        DspCore.Logger?.LogError($"DSPCore galaxy lifecycle callback failed for {owner}: {ex}");
    }

    private static void ClearAllUnlocked()
    {
        stateGeneration++;
        StarSystemsByStar.Clear();
        GalaxySystems.Clear();
        PendingStars.Clear();
        PendingGalaxy.Clear();
        galaxyUpdateSnapshot = Array.Empty<CoreGalaxySystem>();
        starUpdateSnapshot = Array.Empty<CoreStarSystem>();
        ensuredGalaxy = null;
        stateGalaxy = null;
        ensuredGalaxyDescriptorCount = -1;
        ensuredStarDescriptorCount = -1;
        ensuredStarCount = -1;
        exceptionGalaxyFactories.Clear();
        exceptionStarFactories.Clear();
        failureSnapshotGalaxy = null;
        failureGalaxyDescriptorCount = -1;
        failureStarDescriptorCount = -1;
        failureStarCount = -1;
    }

    internal static void ClearAllState()
    {
        lock (SyncRoot)
        {
            ClearAllUnlocked();
        }
    }

    private sealed class SaveHandler : INewGameSystemHandler, IOptionalSaveHandler
    {
        public bool HasData
        {
            get
            {
                lock (SyncRoot)
                {
                    if (GalaxySystems.Count != 0 || PendingGalaxy.Count != 0 || PendingStars.Count != 0) return true;
                    // EnsureGalaxy also creates empty buckets for stars with no systems.
                    foreach (var systems in StarSystemsByStar.Values)
                        if (systems.Count != 0) return true;
                    return false;
                }
            }
        }

        public void Export(BinaryWriter writer)
        {
            List<(int OwnerId, string SystemId, byte[] Data)> galaxyRecords;
            List<(int OwnerId, string SystemId, byte[] Data)> starRecords;
            lock (SyncRoot)
            {
                galaxyRecords = new List<(int, string, byte[])>(GalaxySystems.Count + PendingGalaxy.Count);
                foreach (var system in GalaxySystems.Values)
                {
                    var data = SaveRuntime.CaptureLifecycleRecord(LocalKeyIndex.Owner(system.RuntimeKey), system.Export);
                    if (data != null) galaxyRecords.Add((0, system.RuntimeKey, data));
                }

                foreach (var pending in PendingGalaxy)
                {
                    galaxyRecords.Add((pending.OwnerId, pending.SystemId, pending.Data));
                }

                starRecords = new List<(int, string, byte[])>();
                foreach (var star in StarSystemsByStar)
                {
                    foreach (var system in star.Value.Values)
                    {
                        var data = SaveRuntime.CaptureLifecycleRecord(LocalKeyIndex.Owner(system.RuntimeKey), system.Export);
                        if (data != null) starRecords.Add((star.Key, system.RuntimeKey, data));
                    }
                }

                foreach (var pendingList in PendingStars.Values)
                {
                    foreach (var pending in pendingList)
                    {
                        starRecords.Add((pending.OwnerId, pending.SystemId, pending.Data));
                    }
                }
            }

            writer.Write(SaveVersion);
            writer.Write(galaxyRecords.Count);
            foreach (var record in galaxyRecords)
            {
                WriteRecord(writer, record.OwnerId, record.SystemId, record.Data);
            }

            writer.Write(starRecords.Count);
            foreach (var record in starRecords)
            {
                WriteRecord(writer, record.OwnerId, record.SystemId, record.Data);
            }
        }

        public void Import(BinaryReader reader)
        {
            lock (SyncRoot)
            {
                var version = reader.ReadInt32();
                if (version > SaveVersion)
                {
                    DspCore.Logger?.LogWarning($"DSPCore galaxy lifecycle save version {version} is newer than runtime version {SaveVersion}.");
                }

                var galaxyRecords = new List<PendingSystemState>();
                var galaxyCount = reader.ReadInt32();
                if (galaxyCount < 0 || (reader.BaseStream.CanSeek && galaxyCount > (reader.BaseStream.Length - reader.BaseStream.Position - 4) / 9))
                {
                    throw new InvalidDataException("Invalid galaxy system record count.");
                }
                for (var i = 0; i < galaxyCount; i++)
                {
                    galaxyRecords.Add(ReadSystem(reader));
                }

                var starRecords = new List<PendingSystemState>();
                var starCount = reader.ReadInt32();
                if (starCount < 0 || (reader.BaseStream.CanSeek && starCount > (reader.BaseStream.Length - reader.BaseStream.Position) / 9))
                {
                    throw new InvalidDataException("Invalid star system record count.");
                }
                for (var i = 0; i < starCount; i++)
                {
                    starRecords.Add(ReadSystem(reader));
                }

                ClearAllUnlocked();
                PendingGalaxy.AddRange(galaxyRecords);
                foreach (var state in starRecords)
                {
                    if (!PendingStars.TryGetValue(state.OwnerId, out var pending))
                    {
                        pending = new List<PendingSystemState>();
                        PendingStars[state.OwnerId] = pending;
                    }

                    pending.Add(state);
                }
            }

            if (GameMain.data?.galaxy != null)
            {
                EnsureGalaxy(GameMain.data.galaxy);
            }
        }

        public void InitializeNewGame(GameData game) => InitializeGalaxy(game.galaxy);

        public void IntoOtherSave() => InitializeGalaxy(GameMain.data?.galaxy);

        private static void InitializeGalaxy(GalaxyData? galaxy)
        {
            if (galaxy != null && ReferenceEquals(galaxy, ensuredGalaxy)) return;
            ClearAllState();
            if (galaxy != null) EnsureGalaxy(galaxy);
        }

        private static void WriteRecord(BinaryWriter writer, int ownerId, string systemId, byte[] data)
        {
            writer.Write(ownerId);
            writer.Write(systemId);
            writer.Write(data.Length);
            writer.Write(data);
        }

        private static PendingSystemState ReadSystem(BinaryReader reader)
        {
            return new PendingSystemState(reader.ReadInt32(), reader.ReadString(), SaveBlockFormat.ReadPayload(reader));
        }
    }

    private sealed record PendingSystemState(int OwnerId, string SystemId, byte[] Data);
}

internal static class GalaxyLifecycleRuntimePatches
{
    [HarmonyPostfix]
    [HarmonyPatch(typeof(SpaceSector), nameof(SpaceSector.GameTick))]
    private static void SpaceSectorGameTick(SpaceSector __instance, long time)
    {
        if (__instance.galaxy == null)
        {
            return;
        }

        GalaxyLifecycleRuntime.Update(__instance.galaxy, time);
    }
}
