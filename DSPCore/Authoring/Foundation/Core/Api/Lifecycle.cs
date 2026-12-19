using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者侧 DSPCore 生命周期事件入口。
/// Author-facing entry point for DSPCore lifecycle events.
/// </summary>
public static class Lifecycle
{
    private static readonly object Gate = new();
    private static readonly Callbacks<Action> StartedHandlers = new();
    private static readonly Callbacks<Action> UpdateHandlers = new();
    private static readonly Callbacks<Action> DestroyedHandlers = new();
    private static readonly Callbacks<Action> NewGameHandlers = new();
    private static readonly Callbacks<Action<string>> BeforeSaveHandlers = new();
    private static readonly Callbacks<Action<string>> BeforeLoadHandlers = new();
    private static readonly Callbacks<Action> AfterLoadHandlers = new();
    private static readonly Callbacks<Action<bool>> LoadFinishedHandlers = new();
    private static readonly Callbacks<Action<string>> SaveDeletedHandlers = new();
    private static bool started;

    private sealed class Callbacks<T> where T : Delegate
    {
        private readonly List<Entry> entries = new();
        internal volatile T[] Snapshot = Array.Empty<T>();

        internal IDisposable Add(T handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            var entry = new Entry(this, handler);
            lock (Gate)
            {
                entries.Add(entry);
                Snapshot = entries.ConvertAll(e => e.Handler).ToArray();
            }
            return entry;
        }

        internal void Clear()
        {
            entries.Clear();
            Snapshot = Array.Empty<T>();
        }

        private sealed class Entry : IDisposable
        {
            private readonly Callbacks<T> owner;
            internal readonly T Handler;
            internal Entry(Callbacks<T> owner, T handler) { this.owner = owner; Handler = handler; }
            public void Dispose()
            {
                lock (Gate)
                {
                    if (owner.entries.Remove(this)) owner.Snapshot = owner.entries.ConvertAll(e => e.Handler).ToArray();
                }
            }
        }
    }

    /// <summary>
    /// 注册 DSPCore 运行时启动后的回调。
    /// Registers a callback that runs after the DSPCore runtime has started.
    /// </summary>
    /// <param name="handler">启动后回调。Post-start callback.</param>
    public static void OnStarted(Action handler) => SubscribeStarted(handler);

    /// <summary>订阅启动事件，已启动时立即执行。Subscribes to startup, invoking immediately if already started.</summary>
    public static IDisposable SubscribeStarted(Action handler)
    {
        if (handler == null) throw new ArgumentNullException(nameof(handler));
        lock (Gate)
        {
            if (!started) return StartedHandlers.Add(handler);
        }
        InvokeSafely(handler);
        return Completed.Instance;
    }

    private sealed class Completed : IDisposable
    {
        internal static readonly Completed Instance = new();
        public void Dispose() { }
    }

    /// <summary>
    /// 注册 DSPCore 每帧更新回调。
    /// Registers a callback that runs on every DSPCore update.
    /// </summary>
    /// <param name="handler">每帧回调。Update callback.</param>
    public static void OnUpdate(Action handler) => SubscribeUpdate(handler);

    /// <summary>订阅 OnUpdate，释放句柄可退订本次登记。Subscribes to OnUpdate until the registration is disposed.</summary>
    public static IDisposable SubscribeUpdate(Action handler) => UpdateHandlers.Add(handler);

    /// <summary>
    /// 注册 DSPCore 运行时销毁回调。
    /// Registers a callback that runs when the DSPCore runtime is destroyed.
    /// </summary>
    /// <param name="handler">销毁回调。Destroy callback.</param>
    public static void OnDestroyed(Action handler) => SubscribeDestroyed(handler);

    /// <summary>订阅 OnDestroyed，释放句柄可退订本次登记。Subscribes to OnDestroyed until the registration is disposed.</summary>
    public static IDisposable SubscribeDestroyed(Action handler) => DestroyedHandlers.Add(handler);

    /// <summary>
    /// 注册新游戏开始后的回调。
    /// Registers a callback that runs after a new game starts.
    /// </summary>
    /// <param name="handler">新游戏回调。New-game callback.</param>
    public static void OnNewGame(Action handler) => SubscribeNewGame(handler);

    /// <summary>订阅 OnNewGame，释放句柄可退订本次登记。Subscribes to OnNewGame until the registration is disposed.</summary>
    public static IDisposable SubscribeNewGame(Action handler) => NewGameHandlers.Add(handler);

    /// <summary>
    /// 注册保存当前游戏前的回调。
    /// Registers a callback that runs before the current game is saved.
    /// </summary>
    /// <param name="handler">保存前回调，参数是存档名。Before-save callback with the save name.</param>
    public static void OnBeforeSave(Action<string> handler) => SubscribeBeforeSave(handler);

    /// <summary>订阅 OnBeforeSave，释放句柄可退订本次登记。Subscribes to OnBeforeSave until the registration is disposed.</summary>
    public static IDisposable SubscribeBeforeSave(Action<string> handler) => BeforeSaveHandlers.Add(handler);

    /// <summary>
    /// 注册读取当前游戏前的回调。
    /// Registers a callback that runs before the current game is loaded.
    /// </summary>
    /// <param name="handler">读取前回调，参数是存档名。Before-load callback with the save name.</param>
    public static void OnBeforeLoad(Action<string> handler) => SubscribeBeforeLoad(handler);

    /// <summary>订阅 OnBeforeLoad，释放句柄可退订本次登记。Subscribes to OnBeforeLoad until the registration is disposed.</summary>
    public static IDisposable SubscribeBeforeLoad(Action<string> handler) => BeforeLoadHandlers.Add(handler);

    /// <summary>
    /// 注册读取当前游戏后的回调。
    /// Registers a callback that runs after the current game has loaded.
    /// </summary>
    /// <param name="handler">读取后回调。After-load callback.</param>
    public static void OnAfterLoad(Action handler) => SubscribeAfterLoad(handler);

    /// <summary>订阅 OnAfterLoad，释放句柄可退订本次登记。Subscribes to OnAfterLoad until the registration is disposed.</summary>
    public static IDisposable SubscribeAfterLoad(Action handler) => AfterLoadHandlers.Add(handler);

    /// <summary>
    /// 注册读档收尾回调，每次发出 OnBeforeLoad 后调用一次，参数表示是否成功。
    /// Registers a callback that runs once after each OnBeforeLoad and receives the load outcome.
    /// </summary>
    public static void OnLoadFinished(Action<bool> handler) => SubscribeLoadFinished(handler);

    /// <summary>订阅 OnLoadFinished，释放句柄可退订本次登记。Subscribes to OnLoadFinished until the registration is disposed.</summary>
    public static IDisposable SubscribeLoadFinished(Action<bool> handler) => LoadFinishedHandlers.Add(handler);

    /// <summary>
    /// 注册删除存档后的回调。
    /// Registers a callback that runs after a save is deleted.
    /// </summary>
    /// <param name="handler">删除后回调，参数是存档名。After-delete callback with the save name.</param>
    public static void OnSaveDeleted(Action<string> handler) => SubscribeSaveDeleted(handler);

    /// <summary>订阅 OnSaveDeleted，释放句柄可退订本次登记。Subscribes to OnSaveDeleted until the registration is disposed.</summary>
    public static IDisposable SubscribeSaveDeleted(Action<string> handler) => SaveDeletedHandlers.Add(handler);

    internal static void RaiseStarted()
    {
        Action[] snapshot;
        lock (Gate)
        {
            started = true;
            snapshot = StartedHandlers.Snapshot;
            StartedHandlers.Clear();
        }
        foreach (var handler in snapshot) InvokeSafely(handler);
    }

    internal static void RaiseUpdate()
    {
        var handlers = UpdateHandlers.Snapshot;
        for (var i = 0; i < handlers.Length; i++)
        {
            InvokeSafely(handlers[i]);
        }
    }

    internal static void RaiseDestroyed()
    {
        Action[] snapshot;
        lock (Gate)
        {
            snapshot = DestroyedHandlers.Snapshot;
            StartedHandlers.Clear();
            UpdateHandlers.Clear();
            DestroyedHandlers.Clear();
            NewGameHandlers.Clear();
            BeforeSaveHandlers.Clear();
            BeforeLoadHandlers.Clear();
            AfterLoadHandlers.Clear();
            LoadFinishedHandlers.Clear();
            SaveDeletedHandlers.Clear();
            started = false;
        }
        foreach (var handler in snapshot) InvokeSafely(handler);
    }

    internal static void RaiseNewGame()
    {
        InvokeAll(NewGameHandlers);
    }

    internal static void RaiseBeforeSave(string saveName)
    {
        InvokeAll(BeforeSaveHandlers, saveName);
    }

    internal static void RaiseBeforeLoad(string saveName)
    {
        SaveImportRejectedException? rejection = null;
        foreach (var handler in BeforeLoadHandlers.Snapshot)
        {
            var error = InvokeSafely(() => ProtoIdRemapPlanner.Inspect(null, handler, saveName));
            rejection ??= SaveImportRejectedException.Find(error);
        }
        if (rejection != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(rejection).Throw();
    }

    internal static void RaiseAfterLoad()
    {
        InvokeAll(AfterLoadHandlers);
    }

    internal static void RaiseLoadFinished(bool success)
    {
        InvokeAll(LoadFinishedHandlers, success);
    }

    internal static void RaiseSaveDeleted(string saveName)
    {
        InvokeAll(SaveDeletedHandlers, saveName);
    }

    private static void InvokeAll(Callbacks<Action> handlers)
    {
        var snapshot = handlers.Snapshot;
        for (var i = 0; i < snapshot.Length; i++)
        {
            InvokeSafely(snapshot[i]);
        }
    }

    private static void InvokeAll<T>(Callbacks<Action<T>> handlers, T value)
    {
        var snapshot = handlers.Snapshot;
        for (var i = 0; i < snapshot.Length; i++)
        {
            InvokeSafely(snapshot[i], value);
        }
    }

    private static Exception? InvokeSafely(Action handler)
    {
        try
        {
            handler();
            return null;
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException("DSPCore.Lifecycle", ex);
            DspCore.Logger?.LogError($"DSPCore lifecycle handler failed: {ex}");
            return ex;
        }
    }

    private static void InvokeSafely<T>(Action<T> handler, T value)
    {
        try
        {
            handler(value);
        }
        catch (Exception ex)
        {
            DspCore.Errors.ReportException("DSPCore.Lifecycle", ex);
            DspCore.Logger?.LogError($"DSPCore lifecycle handler failed: {ex}");
        }
    }
}
