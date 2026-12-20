using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者侧模块声明入口。
/// Author-facing module declaration entry point.
/// </summary>
public static class Modules
{
    /// <summary>
    /// 尝试按模块 ID 获取模块描述。
    /// Tries to get a module descriptor by module id.
    /// </summary>
    public static bool TryGet(string id, out ModuleDescriptor descriptor)
    {
        return DspCore.Modules.TryGet(id, out descriptor);
    }

    /// <summary>
    /// 获取所有已注册模块，按依赖拓扑、优先级和 ID 排序。
    /// Gets all registered modules ordered by dependency topology, priority, and ID.
    /// </summary>
    public static IReadOnlyCollection<ModuleDescriptor> GetAll()
    {
        return DspCore.Modules.GetAll();
    }

    /// <summary>用本地 ID 注册模块并返回完整 ID。Registers a module by local ID and returns its full ID.</summary>
    public static string RegisterModule(this ModContext mod, string id, string displayNameKey, Action? initialize,
        int priority = 0, IReadOnlyList<string>? dependencies = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A local module ID is required.", nameof(id));
        var fullId = mod.Guid + "." + id;
        DspCore.Modules.Register(new ModuleDescriptor(fullId, displayNameKey, initialize, priority, dependencies));
        return fullId;
    }
}
