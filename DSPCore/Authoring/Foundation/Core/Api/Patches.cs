using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者侧条件补丁声明入口。
/// Author-facing conditional patch declaration entry point.
/// </summary>
public static class Patches
{
    /// <summary>为当前模组注册条件补丁。Registers a conditional patch for the bound mod.</summary>
    public static void Patch(this ModContext mod, string id, Action apply, string description = "",
        Func<bool>? isEnabled = null, Func<string?>? getDisabledReason = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.Patches.Register(new PatchDescriptor(id, mod.Guid, apply, description, isEnabled, getDisabledReason));
    }

    /// <summary>为当前模组注册依赖其他插件的补丁。Registers a patch that requires another plugin.</summary>
    public static void PatchForPlugin(this ModContext mod, string id, string requiredPluginGuid, Action apply,
        string description = "", string? minimumPluginVersion = null,
        Func<bool>? isEnabled = null, Func<string?>? getDisabledReason = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.Patches.Register(new PatchDescriptor(id, mod.Guid, apply, description, isEnabled, getDisabledReason,
            ModContext.RequireText(requiredPluginGuid, nameof(requiredPluginGuid)), minimumPluginVersion));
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
