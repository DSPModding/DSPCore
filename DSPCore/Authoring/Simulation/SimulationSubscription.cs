using System;
using System.Threading;

namespace DSPCore;

internal sealed class SimulationSubscription(Action? unsubscribe) : IDisposable
{
    public void Dispose() => Interlocked.Exchange(ref unsubscribe, null)?.Invoke();
}
