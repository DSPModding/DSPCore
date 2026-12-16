using System;

namespace DSPCore;

internal static class PowerNodeCapacity
{
    internal static void Grow(ref int[] buffer, int count)
    {
        // The original method initializes a missing buffer and clears all scratch entries.
        var capacity = buffer?.Length ?? 2048;
        if (count > capacity) buffer = new int[Math.Max(count, capacity * 2)];
    }
}
