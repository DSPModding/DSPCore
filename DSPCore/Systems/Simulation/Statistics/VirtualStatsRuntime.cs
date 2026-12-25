using System;
using System.Collections.Generic;
using System.IO;

namespace DSPCore;

internal sealed class VirtualStatsRuntime : IOptionalSaveHandler
{
    internal sealed class Entry
    {
        internal readonly VirtualStatSourceDescriptor Source;
        internal readonly int Id;
        internal int Slot;
        internal FactoryProductionStat Production;
        internal AstroTrafficStat? Traffic;
        internal bool Released { get; private set; }

        internal Entry(VirtualStatSourceDescriptor source, int id, int slot)
        {
            Source = source;
            Id = id;
            Slot = slot;
            Production = new FactoryProductionStat();
            Production.Init();
            if (!source.IncludeTraffic) return;
            Traffic = new AstroTrafficStat();
            Traffic.Init();
        }

        internal void Bind(GameStatData stats, int slot)
        {
            Slot = slot;
            stats.production.factoryStatPool[slot] = Production;
            stats.traffic.factoryTrafficPool[slot] = Traffic!;
        }

        internal void Free()
        {
            Released = true;
            Production.Free();
            Traffic?.Free();
        }

        internal void Refresh()
        {
            if (Source.GetReferenceSpeed == null && Source.GetConsumeReferenceSpeed == null && Source.GetStorageCount == null) return;
            if (Source.ItemIds is { } items)
                for (int i = 0; i < items.Count; i++)
                    if ((uint)items[i] < Production.productIndices.Length && items[i] > 0 && Production.productIndices[items[i]] == 0)
                        Production.AddStorageCount(items[i], 0);
            for (int i = 1; i < Production.productCursor; i++)
            {
                var stat = Production.productPool[i];
                if (Source.GetReferenceSpeed != null)
                {
                    var speed = Source.GetReferenceSpeed(stat.itemId);
                    if (Released) return;
                    stat.refProductSpeed = SanitizeReferenceSpeed(speed);
                }
                if (Source.GetConsumeReferenceSpeed != null)
                {
                    var speed = Source.GetConsumeReferenceSpeed(stat.itemId);
                    if (Released) return;
                    stat.refConsumeSpeed = SanitizeReferenceSpeed(speed);
                }
                if (Source.GetStorageCount == null) continue;
                var count = Source.GetStorageCount(stat.itemId);
                if (Released) return;
                stat.storageCount = Math.Max(0L, count);
                stat.detailedStorageCounts[0] = stat.storageCount;
            }
        }
    }

    // Invalid provider rates must not reach the vanilla statistics panel.
    internal static float SanitizeReferenceSpeed(double speed)
    {
        if (double.IsNaN(speed) || double.IsInfinity(speed) || speed <= 0) return 0f;
        float value = (float)speed;
        return float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;
    }

    internal static readonly List<VirtualStatSourceDescriptor> Sources = new();
    private static readonly HashSet<string> keys = new(StringComparer.Ordinal);
    // Keep local lookups allocation-free and separate owners even when their GUIDs share a colon-delimited prefix.
    private static readonly Dictionary<(string Owner, string LocalKey), string> scopedKeys = new();
    private static readonly Dictionary<string, byte[]> pendingImport = new(StringComparer.Ordinal);
    private const int MaxKeyBytes = 4096;
    private const int MaxHistoryBytes = 64 * 1024 * 1024;
    private const int MaxSources = 65536;
    private static readonly object sourceGate = new();
    private static readonly Queue<(string Key, VirtualStatSourceDescriptor? Source)> changes = new();
    private static int tickDepth;
    internal static readonly Dictionary<string, Entry> ByKey = new(StringComparer.Ordinal);
    internal static readonly Dictionary<int, Entry> ById = new();
    internal static readonly List<Entry> Active = new();
    private static Entry[]? callbackEntries;
    internal static Entry[] CallbackEntries => callbackEntries ??= Active.ToArray();
    internal static GameStatData? Owner { get; private set; }
    internal static int Start { get; private set; }
    internal static int Revision { get; private set; }
    public bool HasData => Active.Count != 0 || pendingImport.Count != 0;

    // Enclose the entire parallel partition, including traffic. Individual worker exits are not a barrier.
    internal static void BeginTick()
    {
        lock (sourceGate) tickDepth++;
    }

    internal static void EndTick()
    {
        lock (sourceGate)
        {
            if (tickDepth == 0 || --tickDepth != 0) return;
            while (changes.Count != 0)
            {
                var change = changes.Dequeue();
                if (change.Source == null) RemoveActive(change.Key);
                else if (Owner != null) Append(Owner, change.Source);
            }
        }
    }

    internal static VirtualStatSourceDescriptor[] Snapshot()
    {
        lock (sourceGate) return Sources.ToArray();
    }

    // Dynamic sources can first appear after the postload handler list has already been captured.
    internal static void Initialize() => DspCore.Saves.Register("DSPCore.VirtualStats", new VirtualStatsRuntime());

    internal static bool IsRegistered(string key)
    {
        lock (sourceGate) return !string.IsNullOrEmpty(key) && keys.Contains(key);
    }

    private static (string Owner, string LocalKey) Scope(VirtualStatSourceDescriptor source) =>
        (source.OwnerModGuid, source.SourceKey.Substring(source.OwnerModGuid.Length + 1));

    internal static string ResolveSourceKey(string owner, string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return string.Empty;
        key = key.Trim();
        if (key.Length > owner.Length && key[owner.Length] == ':' && key.StartsWith(owner, StringComparison.Ordinal))
            key = key.Substring(owner.Length + 1);
        lock (sourceGate) return scopedKeys.TryGetValue((owner, key), out var qualified) ? qualified : string.Empty;
    }

    internal static bool Unregister(string key)
    {
        lock (sourceGate)
        {
            if (string.IsNullOrEmpty(key) || !keys.Remove(key)) return false;
            int index = Sources.FindIndex(source => source.SourceKey == key);
            scopedKeys.Remove(Scope(Sources[index]));
            Sources.RemoveAt(index);
            if (tickDepth != 0) changes.Enqueue((key, null));
            else RemoveActive(key);
            return true;
        }
    }

    private static void RemoveActive(string key)
    {
        pendingImport.Remove(key);
        if (ByKey.TryGetValue(key, out var entry))
        {
            var stats = Owner!;
            int first = entry.Slot - Start;
            ByKey.Remove(key);
            ById.Remove(entry.Id);
            Active.RemoveAt(first);
            callbackEntries = null;
            for (int i = first; i < Active.Count; i++) Active[i].Bind(stats, Start + i);
            stats.production.factoryStatPool[Start + Active.Count] = null!;
            stats.traffic.factoryTrafficPool[Start + Active.Count] = null!;
            entry.Free();
        }
        Revision++;
    }

    internal static void Register(VirtualStatSourceDescriptor source)
    {
        lock (sourceGate) RegisterCore(source);
    }

    private static void RegisterCore(VirtualStatSourceDescriptor source)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (source.StarIndex < 0 || string.IsNullOrWhiteSpace(source.OwnerModGuid) || string.IsNullOrWhiteSpace(source.SourceKey)
            || !source.SourceKey.StartsWith(source.OwnerModGuid + ":", StringComparison.Ordinal) || source.SourceKey.EndsWith(":", StringComparison.Ordinal)
            || System.Text.Encoding.UTF8.GetByteCount(source.SourceKey) > MaxKeyBytes || Sources.Count >= MaxSources
            || !keys.Add(source.SourceKey)) throw new ArgumentException("Invalid or duplicate virtual source key or star index.", nameof(source));
        var scope = Scope(source);
        try
        {
            scopedKeys.Add(scope, source.SourceKey);
            if (Owner != null && tickDepth != 0) changes.Enqueue((source.SourceKey, source));
            else if (Owner != null) Append(Owner, source);
            Sources.Add(source);
        }
        catch
        {
            scopedKeys.Remove(scope);
            keys.Remove(source.SourceKey);
            throw;
        }
    }

    // Removing the last source clears its slot but leaves the expanded array allocated.
    internal static int ExportLength(AstroTrafficStat[] pool) =>
        ReferenceEquals(pool, Owner?.traffic.factoryTrafficPool) ? Start : pool.Length;

    internal static void Attach(GameStatData stats)
    {
        if (ReferenceEquals(Owner, stats)) return;
        if (Owner != null) Detach(Owner);
        Owner = stats;
        Start = stats.gameData.factories!.Length;
        foreach (var source in Sources) Append(stats, source);
    }

    private static void Append(GameStatData stats, VirtualStatSourceDescriptor source)
    {
        if (source.StarIndex >= stats.gameData.galaxy!.starCount) return;
        int id = AstroId(source.SourceKey);
        while (ById.ContainsKey(id) || id % 100 == 0) id++;
        var entry = new Entry(source, id, Start + Active.Count);
        if (pendingImport.TryGetValue(source.SourceKey, out var bytes))
        {
            pendingImport.Remove(source.SourceKey);
            TryRestore(entry, bytes, remap: null);
        }
        ByKey.Add(source.SourceKey, entry);
        ById.Add(id, entry);
        int slot = Start + Active.Count;
        Active.Add(entry);
        callbackEntries = null;
        int length = Start + Math.Max(Active.Count, (slot - Start) * 2);
        if (stats.production.factoryStatPool.Length <= slot) Array.Resize(ref stats.production.factoryStatPool, length);
        if (stats.traffic.factoryTrafficPool.Length <= slot) Array.Resize(ref stats.traffic.factoryTrafficPool, length);
        entry.Bind(stats, slot);
        Revision++;
    }

    // Keep IDs stable across changes in registration order and outside vanilla planet, star and hive ranges.
    private static int AstroId(string key)
    {
        uint hash = 2166136261;
        foreach (char c in key) hash = unchecked((hash ^ c) * 16777619);
        return 1000000001 + (int)(hash % 900000000);
    }

    internal static void Detach(GameStatData stats)
    {
        if (!ReferenceEquals(Owner, stats)) return;
        pendingImport.Clear();
        changes.Clear();
        for (int i = 0; i < Active.Count; i++)
        {
            Active[i].Free();
            stats.production.factoryStatPool[Start + i] = null!;
            stats.traffic.factoryTrafficPool[Start + i] = null!;
        }
        ById.Clear();
        ByKey.Clear();
        Active.Clear();
        callbackEntries = null;
        Owner = null;
        Revision++;
    }

    internal static int Physical(int index)
    {
        if (Active.Count == 0) return index;
        int offset = index - Owner!.gameData.factoryCount;
        return (uint)offset < Active.Count ? Start + offset : index;
    }

    internal static void Refresh()
    {
        foreach (var entry in CallbackEntries)
        {
            if (entry.Released) continue;
            try { entry.Refresh(); }
            catch (Exception ex) { DspCore.Errors.ReportException(entry.Source.OwnerModGuid, ex); }
        }
    }

    public void Export(BinaryWriter writer)
    {
        if (!HasData) return;
        int count = Active.Count + pendingImport.Count;
        if (count > MaxSources) throw new InvalidDataException("Too many virtual statistics sources.");
        writer.Write(1);
        writer.Write(count);
        foreach (var entry in Active)
        {
            writer.Write(entry.Source.SourceKey);
            var bytes = Serialize(entry.Production, entry.Traffic);
            writer.Write(bytes.Length);
            writer.Write(bytes);
        }
        foreach (var pair in pendingImport)
        {
            writer.Write(pair.Key);
            writer.Write(pair.Value.Length);
            writer.Write(pair.Value);
        }
    }

    private static byte[] Serialize(FactoryProductionStat production, AstroTrafficStat? traffic)
    {
        using var stream = new MemoryStream();
        using var block = new BinaryWriter(stream);
        production.Export(stream, block);
        block.Write(traffic != null);
        traffic?.Export(stream, block);
        if (stream.Length > MaxHistoryBytes) throw new InvalidDataException("Virtual statistics history exceeds the size limit.");
        return stream.ToArray();
    }

    public void Import(BinaryReader reader)
    {
        var stream = reader.BaseStream;
        if (reader.ReadInt32() != 1) throw new InvalidDataException("Virtual stats version");
        int count = reader.ReadInt32();
        if ((uint)count > MaxSources || count > (stream.Length - stream.Position) / 8) throw new InvalidDataException();
        var incoming = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            string key = LegacyModSaveReader.ReadBoundedString(reader, stream, stream.Length, MaxKeyBytes);
            if (key.IndexOf(':') <= 0 || key.EndsWith(":", StringComparison.Ordinal) || incoming.ContainsKey(key))
                throw new InvalidDataException("Invalid or duplicate virtual statistics key.");
            int length = reader.ReadInt32();
            if (length <= 0 || length > MaxHistoryBytes || length > stream.Length - stream.Position) throw new InvalidDataException();
            var bytes = reader.ReadBytes(length);
            if (bytes.Length != length) throw new InvalidDataException();
            incoming.Add(key, bytes);
        }
        if (stream.Position != stream.Length) throw new InvalidDataException("Unexpected virtual statistics data.");

        // Do not replace a live slot or a previous pending history until the entire envelope is valid.
        pendingImport.Clear();
        foreach (var pair in incoming)
        {
            if (ByKey.TryGetValue(pair.Key, out var entry))
            {
                TryRestore(entry, pair.Value, ProtoIdLoadContext.Current);
                entry.Bind(Owner!, entry.Slot);
            }
            else if (ProtoIdLoadContext.Current == null) pendingImport.Add(pair.Key, pair.Value);
            else
            {
                // Re-export may precede registration. Normalize the IDs while this save's map is active.
                try
                {
                    var (production, traffic) = ReadHistory(pair.Value, true);
                    try { pendingImport.Add(pair.Key, Serialize(production, traffic)); }
                    finally { production.Free(); traffic?.Free(); }
                }
                catch (Exception ex) { DspCore.Errors.ReportException(pair.Key, ex); }
            }
        }
        Revision++;
    }

    private static void TryRestore(Entry entry, byte[] bytes, ProtoIdRemapTable? remap)
    {
        var previous = ProtoIdLoadContext.Current;
        try
        {
            ProtoIdLoadContext.Current = remap;
            var (production, traffic) = ReadHistory(bytes, entry.Source.IncludeTraffic);
            entry.Production.Free();
            entry.Production = production;
            if (traffic == null) return;
            entry.Traffic?.Free();
            entry.Traffic = traffic;
        }
        catch (Exception ex) { DspCore.Errors.ReportException(entry.Source.OwnerModGuid, ex); }
        finally { ProtoIdLoadContext.Current = previous; }
    }

    private static (FactoryProductionStat, AstroTrafficStat?) ReadHistory(byte[] bytes, bool includeTraffic)
    {
        using var stream = new MemoryStream(bytes, false);
        using var block = new BinaryReader(stream);
        var production = new FactoryProductionStat();
        AstroTrafficStat? traffic = null;
        try
        {
            production.InitRegister();
            production.Import(stream, block);
            byte flag = block.ReadByte();
            if (flag > 1) throw new InvalidDataException("Invalid virtual traffic flag.");
            if (flag == 1 && includeTraffic)
            {
                traffic = new AstroTrafficStat();
                traffic.InitRegister();
                traffic.Import(stream, block);
            }
            if ((flag == 0 || includeTraffic) && stream.Position != stream.Length) throw new InvalidDataException();
            return (production, traffic);
        }
        catch
        {
            production.Free();
            traffic?.Free();
            throw;
        }
    }

    public void IntoOtherSave() => pendingImport.Clear();
}
