using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;

namespace DSPCore;

internal interface IDeliverySnapshotTransport
{
    bool Ready { get; }
    void SendInventorySnapshot();
    bool HasInventoryReceipt(ushort player, long token, int actual, int inc, int remaining);
}

// Nebula replaces the package instance when it restores a player. Never carry a receipt across that boundary.
internal sealed class DeliveryReceipts
{
    private const int Magic = 0x31524344; // DCR1
    private const int Limit = 16384;
    private static ConditionalWeakTable<StorageComponent, DeliveryReceipts> byBag = new();
    private readonly Dictionary<long, PlayerInventoryResult> pending = new();
    private readonly Dictionary<long, PlayerInventoryResult> recent = new();
    private readonly Queue<long> order = new();
    private readonly HashSet<long> applying = new();

    internal static PlayerInventoryResult Apply(StorageComponent? bag, long token, int item, int count,
        Func<PlayerInventoryResult> give)
    {
        if (bag == null) return give();
        var ledger = byBag.GetOrCreateValue(bag);
        lock (ledger)
        {
            if (ledger.pending.TryGetValue(token, out var cached) || ledger.recent.TryGetValue(token, out cached))
                return cached.RequestedCount == count && (cached.ItemId == 0 || cached.ItemId == item)
                    ? cached : new(PlayerInventoryResultStatus.Unavailable, 0, item, count, 0, 0, count);
            if ((token < 0 && ledger.pending.Count + ledger.applying.Count >= Limit) || !ledger.applying.Add(token))
                return new(PlayerInventoryResultStatus.Unavailable, 0, item, count, 0, 0, count);
        }
        try
        {
            var result = give();
            if (result.ActualCount > 0)
            {
                lock (ledger)
                {
                    if (token < 0) ledger.pending.Add(token, result);
                    else ledger.Cache(token, result);
                }
            }
            return result;
        }
        finally { lock (ledger) ledger.applying.Remove(token); }
    }

    private void Cache(long token, PlayerInventoryResult result)
    {
        if (order.Count == 256) recent.Remove(order.Dequeue());
        recent[token] = result;
        order.Enqueue(token);
    }

    internal static void Confirm(StorageComponent? bag, long token)
    {
        if (bag == null || !byBag.TryGetValue(bag, out var ledger)) return;
        lock (ledger)
        {
            if (!ledger.pending.TryGetValue(token, out var result)) return;
            ledger.pending.Remove(token);
            ledger.Cache(token, result);
        }
    }

    internal static void ClearLegacy(StorageComponent? bag)
    {
        if (bag == null || !byBag.TryGetValue(bag, out var ledger)) return;
        lock (ledger)
        {
            ledger.recent.Clear();
            ledger.order.Clear();
        }
    }

    internal static bool Matches(StorageComponent? bag, long token, int actual, int inc, int remaining)
    {
        if (bag == null || !byBag.TryGetValue(bag, out var ledger)) return false;
        lock (ledger) return ledger.pending.TryGetValue(token, out var result) && result.ActualCount == actual &&
            result.ActualInc == inc && result.RemainingCount == remaining;
    }

    internal static void Write(BinaryWriter writer, StorageComponent? bag)
    {
        if (bag == null || !byBag.TryGetValue(bag, out var ledger)) return;
        lock (ledger)
        {
            if (ledger.pending.Count == 0) return;
            writer.Write(Magic);
            writer.Write(ledger.pending.Count);
            foreach (var pair in ledger.pending)
            {
                writer.Write(pair.Key);
                writer.Write(pair.Value.ActualCount);
                writer.Write(pair.Value.ActualInc);
                writer.Write(pair.Value.RemainingCount);
            }
        }
    }

    internal static void Read(BinaryReader reader, StorageComponent bag)
    {
        var stream = reader.BaseStream;
        long start = stream.Position;
        if (stream.Length - start < 4 || reader.ReadInt32() != Magic)
        {
            stream.Position = start;
            return;
        }
        int count = reader.ReadInt32();
        if (count < 0 || count > Limit || count > (stream.Length - stream.Position) / 20)
            throw new InvalidDataException("Invalid delivery receipt count.");
        var ledger = new DeliveryReceipts();
        for (int i = 0; i < count; i++)
        {
            long token = reader.ReadInt64();
            int actual = reader.ReadInt32(), inc = reader.ReadInt32(), remaining = reader.ReadInt32();
            if (token >= 0 || actual <= 0 || inc < 0 || remaining < 0 || remaining > int.MaxValue - actual || ledger.pending.ContainsKey(token))
                throw new InvalidDataException("Invalid or duplicate inventory receipt.");
            ledger.pending.Add(token, new(remaining == 0 ? PlayerInventoryResultStatus.Succeeded : PlayerInventoryResultStatus.Partial,
                0, 0, actual + remaining, actual, inc, remaining));
        }
        byBag.Add(bag, ledger);
    }

    internal static void ResetForTests() => byBag = new();
}
