using System;
using System.Collections.Generic;

namespace DSPCore;

// Delay build-bar clicks and reentrant opens until the next UI update.
internal sealed class PickerRegistry
{
    private readonly Queue<Action> pending = new();

    internal void Enqueue(Action open) => pending.Enqueue(open);

    internal Action[] ConsumeAll()
    {
        if (pending.Count == 0) return Array.Empty<Action>();
        var snapshot = pending.ToArray();
        pending.Clear();
        return snapshot;
    }
}
