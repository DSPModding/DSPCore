using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Text;

namespace DSPCore;

internal static class ProfilerRegistry
{
    private static readonly Dictionary<string, Entry> ById = new(StringComparer.Ordinal);
    internal static volatile Entry[] Rows = Array.Empty<Entry>();
    private static int generation;

    internal static ProfilerSampleHandle Register(string id, string owner, string name, string? parentId)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Profiler entries require an ID, owner and display name.");
        lock (ById)
        {
            if (ById.TryGetValue(id, out var existing))
            {
                if (existing.Owner != owner || existing.Name != name || existing.ParentId != parentId)
                    throw new InvalidOperationException($"Profiler entry {id} already belongs to {existing.Owner}.");
                return new ProfilerSampleHandle(existing);
            }
            var rows = new List<Entry>(Rows);
            int index = rows.Count, depth = 0;
            if (parentId != null)
            {
                if (!ById.TryGetValue(parentId, out var parent)) throw new ArgumentException($"Unknown profiler parent {parentId}.", nameof(parentId));
                depth = parent.Depth + 1;
                index = rows.IndexOf(parent) + 1;
                while (index < rows.Count && rows[index].Depth >= depth) index++;
            }
            var entry = new Entry(owner, name, parentId, depth);
            rows.Insert(index, entry);
            ById.Add(id, entry);
            Rows = rows.ToArray();
            return new ProfilerSampleHandle(entry);
        }
    }

    internal static void Slide(long frame)
    {
        double weight = 1.0 / Math.Max(1L, frame);
        foreach (var entry in Rows)
        {
            var seconds = (double)Interlocked.Exchange(ref entry.Ticks, 0) / Stopwatch.Frequency;
            entry.Average += (seconds - entry.Average) * weight;
        }
    }

    internal static void Reset()
    {
        Interlocked.Increment(ref generation);
        foreach (var entry in Rows)
        {
            Interlocked.Exchange(ref entry.Ticks, 0);
            entry.Average = 0;
        }
    }

    internal static void AppendRows(StringBuilder label, StringBuilder time, StringBuilder share, double total)
    {
        foreach (var row in Rows)
        {
            label.AppendLine(row.Label);
            AppendNumber(time, row.Average * 1000, 3);
            time.AppendLine(" ms");
            AppendNumber(share, total > 0 ? 100 * row.Average / total : 0, 2);
            share.AppendLine("%");
        }
    }

    // The game's .NET Framework StringBuilder boxes numbers passed through AppendFormat.
    private static void AppendNumber(StringBuilder text, double value, int decimals)
    {
        long units = (long)Math.Round(value * (decimals == 3 ? 1000 : 100));
        long divisor = decimals == 3 ? 1000 : 100;
        while (units / divisor >= 10) divisor *= 10;
        while (divisor > 0)
        {
            text.Append((char)('0' + units / divisor % 10));
            if (divisor == (decimals == 3 ? 1000 : 100)) text.Append('.');
            divisor /= 10;
        }
    }

    internal sealed class Entry(string owner, string name, string? parentId, int depth)
    {
        internal readonly string Owner = owner;
        internal readonly string Name = name;
        internal readonly string? ParentId = parentId;
        internal readonly int Depth = depth;
        internal readonly string Label = new string(' ', depth * 2) + name;
        internal long Ticks;
        internal double Average;

        // A sample belongs to the calling thread. Reuse a bounded per-thread stack across all handles.
        [ThreadStatic] private static SampleStack stack;
        private const int Capacity = 64;
        private static int nextId;
        private readonly int id = Interlocked.Increment(ref nextId);

        private unsafe struct SampleStack
        {
            internal int Generation, Depth;
            internal fixed long Start[Capacity];
            internal fixed int Id[Capacity];
        }

        internal unsafe void Begin()
        {
            if (stack.Generation != generation)
            {
                stack.Depth = 0;
                stack.Generation = generation;
            }
            int index = stack.Depth++;
            if (index >= Capacity) return;
            stack.Id[index] = id;
            stack.Start[index] = Stopwatch.GetTimestamp();
        }

        internal unsafe void End()
        {
            if (stack.Depth <= 0 || stack.Generation != generation) return;
            int index = stack.Depth - 1;
            if (index >= Capacity) { stack.Depth--; return; }
            if (stack.Id[index] != id) return;
            stack.Depth = index;
            Interlocked.Add(ref Ticks, Stopwatch.GetTimestamp() - stack.Start[index]);
        }
    }
}
