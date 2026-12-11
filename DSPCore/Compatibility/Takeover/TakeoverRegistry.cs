using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

internal sealed record TakeoverPolicy(string PluginGuid, bool Enabled = false);

internal enum TakeoverStatus
{
    Disabled,
    PluginMissing,
    Pending
}

internal sealed record TakeoverDiagnostic(string PluginGuid, bool IsPresent, TakeoverStatus Status);

internal sealed class TakeoverRegistry
{
    internal static TakeoverRegistry Default { get; } = new(new[]
    {
        new TakeoverPolicy(LegacyPluginGuids.CommonApi),
        new TakeoverPolicy(LegacyPluginGuids.LdbTool),
        new TakeoverPolicy(LegacyPluginGuids.DspModSave),
        new TakeoverPolicy(LegacyPluginGuids.BuildBarTool)
    });

    private readonly Dictionary<string, TakeoverPolicy> policies = new(StringComparer.Ordinal);

    internal TakeoverRegistry(IEnumerable<TakeoverPolicy> policies)
    {
        foreach (var policy in policies)
        {
            if (string.IsNullOrWhiteSpace(policy.PluginGuid))
            {
                throw new ArgumentException("Takeover policies require a plugin GUID.", nameof(policies));
            }

            this.policies.Add(policy.PluginGuid, policy);
        }
    }

    internal IReadOnlyList<TakeoverDiagnostic> GetDiagnostics(IEnumerable<string> presentPluginGuids)
    {
        var presentPlugins = new HashSet<string>(presentPluginGuids, StringComparer.Ordinal);
        var diagnostics = new List<TakeoverDiagnostic>(policies.Count);
        foreach (var policy in policies.Values.OrderBy(policy => policy.PluginGuid, StringComparer.Ordinal))
        {
            var isPresent = presentPlugins.Contains(policy.PluginGuid);
            var status = TakeoverStatus.Disabled;
            if (policy.Enabled)
            {
                status = isPresent ? TakeoverStatus.Pending : TakeoverStatus.PluginMissing;
            }

            diagnostics.Add(new TakeoverDiagnostic(policy.PluginGuid, isPresent, status));
        }

        return diagnostics;
    }
}
