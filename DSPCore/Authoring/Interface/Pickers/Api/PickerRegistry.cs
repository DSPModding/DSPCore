using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 管理待打开的选择器请求和过滤扩展。
/// Manages queued picker requests and filter extensions.
/// </summary>
public sealed class PickerRegistry
{
    private readonly object syncRoot = new();
    private readonly List<PickerRequest> requests = new();

    /// <summary>
    /// 将一个选择器请求加入待打开队列，真实 UI 弹出由运行时适配层完成。
    /// Enqueues a picker request; the runtime adapter opens the real UI.
    /// </summary>
    /// <param name="request">选择器请求。Picker request.</param>
    public void Enqueue(PickerRequest request)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        lock (syncRoot)
        {
            requests.Add(request);
        }
    }

    /// <summary>
    /// 获取所有选择器请求。
    /// Gets all picker requests.
    /// </summary>
    /// <returns>选择器请求快照。Snapshot of picker requests.</returns>
    public IReadOnlyList<PickerRequest> GetAll()
    {
        lock (syncRoot)
        {
            return requests.ToArray();
        }
    }

    internal bool HasPending
    {
        get
        {
            lock (syncRoot)
            {
                return requests.Count > 0;
            }
        }
    }

    internal IReadOnlyList<PickerRequest> ConsumeAll()
    {
        lock (syncRoot)
        {
            if (requests.Count == 0)
            {
                return Array.Empty<PickerRequest>();
            }

            var snapshot = requests.ToArray();
            requests.Clear();
            return snapshot;
        }
    }
}
