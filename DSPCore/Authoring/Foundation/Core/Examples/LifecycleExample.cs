using System;
using DSPCore;

namespace ExampleMod;

// 窗口打开时创建，关闭时释放。Create on window open and dispose on close.
internal sealed class LifecycleExample : IDisposable
{
    private readonly IDisposable[] subscriptions;
    private bool loading;

    internal LifecycleExample(Action update, Action rebuild)
    {
        subscriptions = new[]
        {
            Lifecycle.OnBeforeLoad(_ => loading = true),
            Lifecycle.OnAfterLoad(rebuild),
            Lifecycle.OnLoadFinished(_ => loading = false),
            Lifecycle.OnUpdate(() =>
            {
                if (!loading) update();
            })
        };
    }

    public void Dispose()
    {
        foreach (var subscription in subscriptions) subscription.Dispose();
    }
}
