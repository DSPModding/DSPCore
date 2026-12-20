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
    /// 注册一个模块。
    /// Registers a module.
    /// </summary>
    /// <param name="id">模块 ID。Module id.</param>
    /// <param name="displayName">显示名称。Display name.</param>
    /// <param name="initialize">初始化回调；为 null 时只声明元数据。Initialization callback; null declares metadata only.</param>
    /// <param name="dependencies">模块依赖 ID；null、空白和自身条目会被忽略。Module dependency ids; null, whitespace, and self entries are ignored.</param>
    public static void Register(
        string id,
        string displayName,
        Action? initialize,
        IReadOnlyList<string>? dependencies = null)
    {
        Register(new ModuleDescriptor(id, displayName, initialize, dependencies));
    }

    /// <summary>
    /// 注册一个模块描述。
    /// Registers a module descriptor.
    /// </summary>
    public static void Register(ModuleDescriptor descriptor)
    {
        DspCore.Modules.Register(descriptor);
    }

    /// <summary>
    /// 尝试按模块 ID 获取模块描述。
    /// Tries to get a module descriptor by module id.
    /// </summary>
    public static bool TryGet(string id, out ModuleDescriptor descriptor)
    {
        return DspCore.Modules.TryGet(id, out descriptor);
    }

    /// <summary>
    /// 获取所有已注册模块，按依赖拓扑和 ID 排序。
    /// Gets all registered modules ordered by dependency topology and id.
    /// </summary>
    public static IReadOnlyCollection<ModuleDescriptor> GetAll()
    {
        return DspCore.Modules.GetAll();
    }

    /// <summary>用本地 ID 注册模块并返回完整 ID。Registers a module by local ID and returns its full ID.</summary>
    public static string RegisterModule(this ModContext mod, string id, string displayName, Action? initialize,
        IReadOnlyList<string>? dependencies = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A local module ID is required.", nameof(id));
        var fullId = mod.Guid + "." + id;
        Register(fullId, displayName, initialize, dependencies);
        return fullId;
    }
}
