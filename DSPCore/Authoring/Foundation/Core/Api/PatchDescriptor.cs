using System;

namespace DSPCore;

/// <summary>
/// 描述一个可由 DSPCore 管理的补丁。
/// Describes a patch managed by DSPCore.
/// </summary>
internal sealed record PatchDescriptor
{
    internal PatchDescriptor(string Id,
        string OwnerModGuid,
        Action Apply,
        string Description,
        Func<bool>? IsEnabled = null,
        Func<string?>? GetDisabledReason = null,
        string? RequiredPluginGuid = null,
        string? MinimumPluginVersion = null)
    {
        this.Id = Id;
        this.OwnerModGuid = OwnerModGuid;
        this.Apply = Apply;
        this.Description = Description;
        this.IsEnabled = IsEnabled;
        this.GetDisabledReason = GetDisabledReason;
        this.RequiredPluginGuid = RequiredPluginGuid;
        this.MinimumPluginVersion = MinimumPluginVersion;
    }

    /// <summary>补丁 ID。Patch id.</summary>
    public string Id { get; }

    /// <summary>声明该补丁的模组 GUID。GUID of the mod that declares the patch.</summary>
    public string OwnerModGuid { get; }

    /// <summary>应用补丁的回调。Callback that applies the patch.</summary>
    public Action Apply { get; }

    /// <summary>补丁说明。Patch description.</summary>
    public string Description { get; }

    /// <summary>可选启用条件。Optional enable condition.</summary>
    public Func<bool>? IsEnabled { get; }

    /// <summary>可选禁用原因。Optional disabled reason.</summary>
    public Func<string?>? GetDisabledReason { get; }

    /// <summary>可选必需插件 GUID。Optional required plugin GUID.</summary>
    public string? RequiredPluginGuid { get; }

    /// <summary>可选最低插件版本。Optional minimum plugin version.</summary>
    public string? MinimumPluginVersion { get; }
}
