using System;
using System.Threading.Tasks;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void LifecycleSubscriptions()
    {
        int events = 0;
        foreach (var method in typeof(Lifecycle).GetMethods())
        {
            False(method.Name.StartsWith("Subscribe", StringComparison.Ordinal), "no duplicate registration path");
            if (!method.Name.StartsWith("On", StringComparison.Ordinal)) continue;
            Equal(typeof(IDisposable), method.ReturnType, "removable subscription for " + method.Name);
            events++;
        }
        Equal(9, events, "all lifecycle events covered");
        int calls = 0;
        Action handler = () => calls++;
        var first = Lifecycle.OnUpdate(handler);
        using var second = Lifecycle.OnUpdate(handler);
        Parallel.Invoke(first.Dispose, first.Dispose);
        Lifecycle.RaiseUpdate();
        Equal(1, calls, "concurrent disposal removes only one registration");
        second.Dispose();
        IDisposable? self = null;
        self = Lifecycle.OnUpdate(() => { self!.Dispose(); Lifecycle.OnUpdate(handler); });
        Lifecycle.RaiseUpdate();
        Equal(1, calls, "a callback registered during dispatch waits for the next frame");
        Lifecycle.RaiseUpdate();
        Equal(2, calls, "the original subscription was removed");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10000; i++) Lifecycle.RaiseUpdate();
        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before, "steady update dispatch");
        Lifecycle.RaiseDestroyed();
        Lifecycle.RaiseUpdate();
        Equal(10002, calls, "destroy removes old update handlers");
    }
}
