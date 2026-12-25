using System;

namespace DSPCore;

internal sealed record PatchDescriptor
{
    private readonly (string Guid, string? MinimumVersion)[] plugins;
    private readonly (Func<bool> Test, Func<string?>? Reason)[] conditions;

    internal PatchDescriptor(string id, string ownerModGuid, Action apply, PatchOptions options)
    {
        Id = id;
        OwnerModGuid = ownerModGuid;
        Apply = apply;
        Description = options.Description?.Trim() ?? string.Empty;
        plugins = options.Plugins.ToArray();
        conditions = options.Conditions.ToArray();
    }

    internal PatchDescriptor(string Id, string OwnerModGuid, Action Apply, string Description,
        Func<bool>? IsEnabled = null, Func<string?>? GetDisabledReason = null)
    {
        this.Id = Id;
        this.OwnerModGuid = OwnerModGuid;
        this.Apply = Apply;
        this.Description = Description;
        plugins = [];
        conditions = IsEnabled == null ? [] : [(IsEnabled, GetDisabledReason)];
    }

    public string Id { get; }
    public string OwnerModGuid { get; }
    public Action Apply { get; }
    public string Description { get; }

    internal string? GetDisabledReason()
    {
        // A predicate can use a dependency's API, so check every plugin before invoking author code.
        foreach (var plugin in plugins)
        {
            var reason = PatchConditions.GetPluginRequirementReason(plugin.Guid, plugin.MinimumVersion);
            if (reason.Length != 0) return reason;
        }
        foreach (var condition in conditions)
            if (!condition.Test()) return condition.Reason?.Invoke() ?? "condition returned false";
        return null;
    }
}
