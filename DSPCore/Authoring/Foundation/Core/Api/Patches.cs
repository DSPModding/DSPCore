using System;
using System.Collections.Generic;

namespace DSPCore;

public static partial class ModExtensions
{
    /// <summary>注册补丁，可声明插件依赖和启用条件。Registers a patch with optional plugin and activation requirements.</summary>
    public static void Patch(this ModContext mod, string id, Action apply, Action<PatchOptions>? configure = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (apply == null) throw new ArgumentNullException(nameof(apply));
        id = ModContext.RequireText(id, nameof(id));
        var options = new PatchOptions();
        configure?.Invoke(options);
        DspCore.Patches.Register(new PatchDescriptor(id, mod.Guid, apply, options));
    }
}

internal static class Patches
{
    /// <summary>
    /// 获取所有补丁描述。
    /// Gets all patch descriptors.
    /// </summary>
    /// <returns>补丁描述快照。Snapshot of patch descriptors.</returns>
    internal static IReadOnlyList<PatchDescriptor> GetAll()
    {
        return DspCore.Patches.GetAll();
    }
}

/// <summary>在提交补丁前设置说明和条件。Configures a patch before registration.</summary>
public sealed class PatchOptions
{
    internal PatchOptions() { }
    internal readonly List<(string Guid, string? MinimumVersion)> Plugins = new();
    internal readonly List<(Func<bool> Test, Func<string?>? Reason)> Conditions = new();

    /// <summary>补丁的诊断说明。Describes the patch in diagnostics.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>追加插件依赖及可选最低版本，所有依赖都须满足。Adds a plugin and optional minimum version to the list of required dependencies.</summary>
    public PatchOptions RequirePlugin(string pluginGuid, string? minimumVersion = null)
    {
        Plugins.Add((ModContext.RequireText(pluginGuid, nameof(pluginGuid)), minimumVersion));
        return this;
    }

    /// <summary>追加启用条件，按声明顺序检查到首个不满足的条件。Adds a condition checked in declaration order up to the first failure.</summary>
    public PatchOptions When(Func<bool> condition, Func<string?>? disabledReason = null)
    {
        Conditions.Add((condition ?? throw new ArgumentNullException(nameof(condition)), disabledReason));
        return this;
    }
}
