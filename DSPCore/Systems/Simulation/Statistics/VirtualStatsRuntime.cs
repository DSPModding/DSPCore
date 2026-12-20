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
    private static ProtoIdRemapTable? pendingRemap;
    internal static readonly Dictionary<string, Entry> ByKey = new(StringComparer.Ordinal);
    internal static readonly Dictionary<int, Entry> ById = new();
    internal static readonly List<Entry> Active = new();
    private static Entry[]? callbackEntries;
    internal static Entry[] CallbackEntries => callbackEntries ??= Active.ToArray();
    internal static GameStatData? Owner { get; private set; }
    internal static int Start { get; private set; }
    internal static int Revision { get; private set; }
    public bool HasData => Active.Count != 0;

    // Dynamic sources can first appear after the postload handler list has already been captured.
    internal static void Initialize() => DspCore.Saves.Register("DSPCore.VirtualStats", new VirtualStatsRuntime());

    internal static bool IsRegistered(string key) => !string.IsNullOrEmpty(key) && keys.Contains(key);

    private static (string Owner, string LocalKey) Scope(VirtualStatSourceDescriptor source) =>
        (source.OwnerModGuid, source.SourceKey.Substring(source.OwnerModGuid.Length + 1));

    internal static string ResolveSourceKey(string owner, string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return string.Empty;
        key = key.Trim();
        if (key.Length > owner.Length && key[owner.Length] == ':' && key.StartsWith(owner, StringComparison.Ordinal))
            key = key.Substring(owner.Length + 1);
        return scopedKeys.TryGetValue((owner, key), out var qualified) ? qualified : string.Empty;
    }

    internal static bool Unregister(string key)
    {
        if (string.IsNullOrEmpty(key) || !keys.Remove(key)) return false;
        int index = Sources.FindIndex(source => source.SourceKey == key);
        scopedKeys.Remove(Scope(Sources[index]));
        Sources.RemoveAt(index);
        ForgetPending(key);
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
        return true;
    }

    internal static void Register(VirtualStatSourceDescriptor source)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (source.StarIndex < 0 || string.IsNullOrWhiteSpace(source.OwnerModGuid) || string.IsNullOrWhiteSpace(source.SourceKey)
            || !source.SourceKey.StartsWith(source.OwnerModGuid + ":", StringComparison.Ordinal) || source.SourceKey.EndsWith(":", StringComparison.Ordinal)
            || !keys.Add(source.SourceKey)) throw new ArgumentException("Invalid or duplicate virtual source key or star index.", nameof(source));
        var scope = Scope(source);
        try
        {
            scopedKeys.Add(scope, source.SourceKey);
            if (Owner != null) Append(Owner, source);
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
            // A late registration may run after the normal import remapping scope has closed.
            var previous = ProtoIdLoadContext.Current;
            try
            {
                ProtoIdLoadContext.Current = pendingRemap;
                Restore(entry, bytes);
            }
            catch (Exception ex)
            {
                // One provider's corrupt history must not block its peers or keep poisoning retries.
                DspCore.Errors.ReportException(source.OwnerModGuid, ex);
            }
            finally
            {
                ProtoIdLoadContext.Current = previous;
                ForgetPending(source.SourceKey);
            }
        }
        ByKey.Add(source.SourceKey, entry);
        ById.Add(id, entry);
        int slot = Start + Active.Count;
        Active.Add(entry);
        callbackEntries = null;
        if (stats.production.factoryStatPool.Length <= slot)
        {
            int length = Start + Math.Max(Active.Count, (slot - Start) * 2);
            Array.Resize(ref stats.production.factoryStatPool, length);
            Array.Resize(ref stats.traffic.factoryTrafficPool, length);
        }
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
        ClearPending();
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
        writer.Write(1);
        writer.Write(Active.Count);
        foreach (var entry in Active)
        {
            writer.Write(entry.Source.SourceKey);
            using var stream = new MemoryStream();
            using var block = new BinaryWriter(stream);
            entry.Production.Export(stream, block);
            block.Write(entry.Traffic != null);
            entry.Traffic?.Export(stream, block);
            writer.Write((int)stream.Length);
            writer.Write(stream.GetBuffer(), 0, (int)stream.Length);
        }
    }

    public void Import(BinaryReader reader)
    {
        ClearPending();
        if (reader.ReadInt32() != 1) throw new InvalidDataException("Virtual stats version");
        int count = reader.ReadInt32();
        if (count < 0) throw new InvalidDataException();
        for (int i = 0; i < count; i++)
        {
            var key = reader.ReadString();
            int length = reader.ReadInt32();
            if (length < 0 || length > reader.BaseStream.Length - reader.BaseStream.Position) throw new InvalidDataException();
            var bytes = reader.ReadBytes(length);
            if (!ByKey.TryGetValue(key, out var entry))
            {
                pendingImport[key] = bytes;
                pendingRemap = ProtoIdLoadContext.Current;
                continue;
            }
            try
            {
                Restore(entry, bytes);
            }
            catch (Exception ex)
            {
                // One provider's corrupt history must not discard or block its peers.
                DspCore.Errors.ReportException(entry.Source.OwnerModGuid, ex);
            }
            entry.Bind(Owner!, entry.Slot);
        }
        Revision++;
    }

    private static void Restore(Entry entry, byte[] bytes)
    {
        using var stream = new MemoryStream(bytes, false);
        using var block = new BinaryReader(stream);
        var production = new FactoryProductionStat();
        production.InitRegister();
        production.Import(stream, block);
        AstroTrafficStat? traffic = null;
        if (block.ReadBoolean() && entry.Source.IncludeTraffic)
        {
            traffic = new AstroTrafficStat();
            traffic.InitRegister();
            traffic.Import(stream, block);
        }
        entry.Production.Free();
        entry.Production = production;
        if (traffic == null) return;
        entry.Traffic?.Free();
        entry.Traffic = traffic;
    }

    private static void ForgetPending(string key)
    {
        if (pendingImport.Remove(key) && pendingImport.Count == 0) pendingRemap = null;
    }

    private static void ClearPending()
    {
        pendingImport.Clear();
        pendingRemap = null;
    }

    public void IntoOtherSave() => ClearPending();
}
