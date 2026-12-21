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
    private readonly Dictionary<string, (string? Route, string? Failure)> results = new(StringComparer.Ordinal);

    internal void Routed(string guid, string route)
    {
        results.TryGetValue(guid, out var previous);
        results[guid] = (route, previous.Failure);
    }

    internal void Fallback(string guid, string reason)
    {
        results.TryGetValue(guid, out var previous);
        results[guid] = (previous.Route, reason);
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
            if (status == TakeoverStatus.Pending && results.TryGetValue(policy.PluginGuid, out var result))
            {
                status = result.Route == null ? TakeoverStatus.Fallback :
                    result.Failure == null ? TakeoverStatus.Routed : TakeoverStatus.Partial;
                detail = $"route: {result.Route ?? "none"} | fallback: {result.Failure ?? "none"}";
            }
            diagnostics.Add(new TakeoverDiagnostic(policy.PluginGuid, isPresent, status, detail));
        }

        return diagnostics;
    }
}
