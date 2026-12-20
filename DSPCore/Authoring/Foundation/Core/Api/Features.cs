using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者侧功能块声明入口。
/// Author-facing feature block declaration entry point.
/// </summary>
public static class Features
{
    /// <summary>
    /// 注册一个功能块。
    /// Registers a feature block.
    /// </summary>
    /// <param name="id">功能块 ID。Feature block id.</param>
    /// <param name="displayName">显示名称。Display name.</param>
    /// <param name="initialize">初始化回调；为 null 时只声明元数据。Initialization callback; null declares metadata only.</param>
    /// <param name="priority">初始化优先级，数值越小越早。Initialization priority; lower values run earlier.</param>
    /// <param name="dependencies">依赖的功能块 ID；null、空白和自身条目会被忽略。Dependent feature block ids; null, whitespace, and self entries are ignored.</param>
    public static void Register(
        string id,
        string displayName,
        Action? initialize,
        int priority = 0,
        IReadOnlyList<string>? dependencies = null)
    {
        Register(new FeatureDescriptor(id, displayName, priority, initialize, dependencies));
    }

    /// <summary>
    /// 注册一个功能块。
    /// Registers a feature block.
    /// </summary>
    public static void Register(FeatureDescriptor descriptor)
    {
        DspCore.Features.Register(descriptor);
    }

    /// <summary>
    /// 尝试按 ID 获取功能块。
    /// Tries to get a feature block by id.
    /// </summary>
    public static bool TryGet(string id, out FeatureDescriptor descriptor)
    {
        return DspCore.Features.TryGet(id, out descriptor);
    }

    /// <summary>
    /// 获取所有功能块，按依赖拓扑、优先级和 ID 排序。
    /// Gets all feature blocks ordered by dependency topology, priority, and id.
    /// </summary>
    public static IReadOnlyList<FeatureDescriptor> GetAll()
    {
        return DspCore.Features.GetAll();
    }

    /// <summary>用本地 ID 注册功能块并返回完整 ID。Registers a feature by local ID and returns its full ID.</summary>
    public static string RegisterFeature(this ModContext mod, string id, string displayName, Action? initialize,
        int priority = 0, IReadOnlyList<string>? dependencies = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A local feature ID is required.", nameof(id));
        var fullId = mod.Guid + "." + id;
        Register(fullId, displayName, initialize, priority, dependencies);
        return fullId;
    }
}
