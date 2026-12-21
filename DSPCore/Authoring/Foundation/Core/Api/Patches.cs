using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者侧条件补丁声明入口。
/// Author-facing conditional patch declaration entry point.
/// </summary>
public static class Patches
{
    /// <summary>注册补丁，可声明插件依赖和启用条件。Registers a patch with optional plugin and activation requirements.</summary>
    public static void Patch(this ModContext mod, string id, Action apply, Action<PatchOptions>? configure = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (apply == null) throw new ArgumentNullException(nameof(apply));
        id = ModContext.RequireText(id, nameof(id));
        var options = new PatchOptions();
        configure?.Invoke(options);
        DspCore.Patches.Register(new PatchDescriptor(id, mod.Guid, apply, options.Description, options.IsEnabled,
            options.GetDisabledReason, options.PluginGuid, options.MinimumVersion));
    }

    /// <summary>
    /// 获取所有补丁描述。
    /// Gets all patch descriptors.
    /// </summary>
    /// <returns>补丁描述快照。Snapshot of patch descriptors.</returns>
    public static IReadOnlyList<PatchDescriptor> GetAll()
    {
        return DspCore.Patches.GetAll();
    }
}

/// <summary>在提交补丁前设置说明和条件。Configures a patch before registration.</summary>
public sealed class PatchOptions
{
    internal PatchOptions() { }
    internal string Description { get; private set; } = string.Empty;
    internal Func<bool>? IsEnabled { get; private set; }
    internal Func<string?>? GetDisabledReason { get; private set; }
    internal string? PluginGuid { get; private set; }
    internal string? MinimumVersion { get; private set; }

    /// <summary>设置诊断说明。Sets the diagnostic description.</summary>
    public PatchOptions Describe(string description)
    {
        Description = ModContext.RequireText(description, nameof(description));
        return this;
    }

    /// <summary>要求已加载目标插件，可指定最低版本。Requires a loaded plugin and optionally a minimum version.</summary>
    public PatchOptions RequirePlugin(string pluginGuid, string? minimumVersion = null)
    {
        PluginGuid = ModContext.RequireText(pluginGuid, nameof(pluginGuid));
        MinimumVersion = minimumVersion;
        return this;
    }

    /// <summary>设置应用条件及跳过原因。Sets the activation condition and optional reason for skipping.</summary>
    public PatchOptions When(Func<bool> condition, Func<string?>? disabledReason = null)
    {
        IsEnabled = condition ?? throw new ArgumentNullException(nameof(condition));
        GetDisabledReason = disabledReason;
        return this;
    }
}
