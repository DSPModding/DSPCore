using System;
using System.Threading.Tasks;

namespace DSPCore.LogicTests;

internal static partial class Program
{
    private static void LifecycleSubscriptions()
    {
        foreach (var method in typeof(Lifecycle).GetMethods())
            if (method.Name.StartsWith("On", StringComparison.Ordinal))
                Equal(typeof(void), method.ReturnType, "keep the existing binary signature for " + method.Name);

        var subscribe = typeof(Lifecycle).GetMethod("SubscribeUpdate");
        True(subscribe != null, "a scoped update subscription is available");
        var add = (Func<Action, IDisposable>)subscribe!.CreateDelegate(typeof(Func<Action, IDisposable>));
        int calls = 0;
        Action handler = () => calls++;
        var first = add(handler);
        using var second = add(handler);
        Parallel.Invoke(first.Dispose, first.Dispose);
        Lifecycle.RaiseUpdate();
        Equal(1, calls, "concurrent disposal removes only one registration");
        second.Dispose();
        IDisposable? self = null;
        self = add(() => { self!.Dispose(); Lifecycle.OnUpdate(handler); });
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
