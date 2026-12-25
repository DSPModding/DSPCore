using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

internal sealed record TakeoverPolicy(string PluginGuid, bool Enabled = false);

internal enum TakeoverStatus
{
    Disabled,
    PluginMissing,
    Pending,
    Routed,
    Fallback,
    Partial
}

internal sealed record TakeoverDiagnostic(string PluginGuid, bool IsPresent, TakeoverStatus Status, string? Detail = null);

internal sealed class TakeoverRegistry
{
    internal static TakeoverRegistry Default { get; } = new(new[]
    {
        new TakeoverPolicy(LegacyPluginGuids.CommonApi, true),
        new TakeoverPolicy(LegacyPluginGuids.LdbTool, true),
        new TakeoverPolicy(LegacyPluginGuids.DspModSave, true),
        new TakeoverPolicy(LegacyPluginGuids.BuildBarTool, true)
    });

    private readonly Dictionary<string, TakeoverPolicy> policies = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Guid, string Capability), (string? Route, string? Failure)> results = new();

    internal void Installed(string guid, string capability)
    {
        if (!results.ContainsKey((guid, capability))) results.Add((guid, capability), (null, null));
    }

    internal void Routed(string guid, string route, string capability = "general")
    {
        results.TryGetValue((guid, capability), out var previous);
        results[(guid, capability)] = (route, previous.Failure);
    }

    internal void Fallback(string guid, string reason, string capability = "general")
    {
        results.TryGetValue((guid, capability), out var previous);
        results[(guid, capability)] = (previous.Route, reason);
    }

    internal void Reset() => results.Clear();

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

            string? detail = null;
            if (status == TakeoverStatus.Pending)
            {
                var entries = results.Where(p => p.Key.Guid == policy.PluginGuid).OrderBy(p => p.Key.Capability, StringComparer.Ordinal).ToArray();
                bool routed = entries.Any(p => p.Value.Route != null);
                bool failed = entries.Any(p => p.Value.Failure != null);
                if (routed) status = failed ? TakeoverStatus.Partial : TakeoverStatus.Routed;
                else if (failed) status = TakeoverStatus.Fallback;
                if (entries.Length > 0) detail = string.Join(" | ", entries.Select(p =>
                    p.Value.Route == null && p.Value.Failure == null ? $"{p.Key.Capability} pending" :
                    $"{p.Key.Capability} route: {p.Value.Route ?? "none"}, fallback: {p.Value.Failure ?? "none"}"));
            }
            diagnostics.Add(new TakeoverDiagnostic(policy.PluginGuid, isPresent, status, detail));
        }

        return diagnostics;
    }
}
