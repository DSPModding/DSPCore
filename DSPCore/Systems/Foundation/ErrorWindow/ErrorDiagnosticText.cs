#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace DSPCore;

internal static class ErrorDiagnosticText
{
    public static string Build(string focalText, int maxReports, int maxPatchedMethods, ErrorDiagnosticContext context = null)
    {
        maxReports = Math.Max(1, maxReports);
        maxPatchedMethods = Math.Max(0, maxPatchedMethods);

        var reports = DspCore.Errors.GetReports()
            .Reverse()
            .Take(maxReports)
            .Reverse()
            .ToArray();

        var builder = new StringBuilder(8192);
        builder.AppendLine("DSPCore Diagnostic Snapshot");
        builder.AppendLine("GeneratedUtc: " + DateTime.UtcNow.ToString("O"));
        builder.AppendLine("DSPCoreVersion: " + DspCore.Version);
        builder.AppendLine("LoadedPlugins: " + Chainloader.PluginInfos.Count.ToString());
        builder.AppendLine("Reports: " + DspCore.Errors.GetReports().Count.ToString());
        builder.AppendLine();

        AppendFocalText(builder, focalText);
        AppendGameContext(builder, context);
        AppendCandidatePlugins(builder, focalText, reports);
        AppendReports(builder, reports);
        AppendDeclarations(builder);
        AppendConflicts(builder);
        AppendSimulationModifiers(builder);
        AppendLegacyTakeover(builder);
        AppendHarmonyPatchMap(builder, maxPatchedMethods);
        return builder.ToString();
    }

    private static void AppendConflicts(StringBuilder builder)
    {
        builder.AppendLine("== Conflict Governance ==");
        var domains = Diagnostics.GetExclusiveDomainConflicts();
        var mutations = Diagnostics.GetVanillaMutationConflicts();
        var patches = Diagnostics.GetHarmonyPatchCollisions();
        builder.AppendLine($"Exclusive domains ({domains.Count})");
        foreach (var pair in domains)
            builder.AppendLine($"- {pair.DomainId} | {pair.First.Describe()} | {pair.Second.Describe()}");
        builder.AppendLine($"Vanilla field writes ({mutations.Count})");
        foreach (var write in mutations)
            builder.AppendLine($"- {write.ProtoKind} {write.ProtoId}.{write.FieldName} | {write.FirstModGuid} ({write.FirstPhase}) -> {write.SecondModGuid} ({write.SecondPhase})");
        builder.AppendLine($"Harmony patch collisions ({patches.Count})");
        foreach (var patch in patches)
            builder.AppendLine($"- {patch.TargetMethod} | {string.Join(", ", patch.Owners)} | bool prefix={patch.HasBoolPrefix}, transpilers={patch.TranspilerCount}, ordered={patch.IsOrdered}");
        builder.AppendLine();
    }

    private static void AppendSimulationModifiers(StringBuilder builder)
    {
        builder.AppendLine("== Stack and Proliferator Modifiers ==");
        foreach (var line in DspCore.Stacks.Describe()) builder.AppendLine("- " + line);
        foreach (var line in DspCore.Proliferators.Describe()) builder.AppendLine("- " + line);
        builder.AppendLine();
    }

    private static void AppendLegacyTakeover(StringBuilder builder)
    {
        builder.AppendLine("== Legacy Plugin Takeover & Coexistence ==");
        foreach (var diagnostic in TakeoverRegistry.Default.GetDiagnostics(Chainloader.PluginInfos.Keys))
        {
            builder.AppendLine($"- {diagnostic.PluginGuid} | present: {diagnostic.IsPresent} | status: {diagnostic.Status}");
        }

        foreach (var line in LegacyCoexistenceRuntime.DescribeCoexistenceState())
        {
            builder.AppendLine("- " + line);
        }

        builder.AppendLine();
    }

    private static void AppendGameContext(StringBuilder builder, ErrorDiagnosticContext context)
    {
        builder.AppendLine("== Game Context ==");
        try
        {
            builder.AppendLine("- GameMain.isRunning: " + GameMain.isRunning);
            builder.AppendLine("- GameMain.isPaused: " + GameMain.isPaused);
            builder.AppendLine("- Loaded factories: " + (GameMain.data?.factoryCount.ToString() ?? "<no game data>"));
            var localPlanet = GameMain.localPlanet;
            if (localPlanet == null)
            {
                builder.AppendLine("- Local planet: none");
            }
            else
            {
                builder.Append("- Local planet: ");
                builder.Append(localPlanet.id.ToString());
                AppendOptionalName(builder, localPlanet);
                builder.Append(" | factory loaded: ");
                builder.AppendLine((localPlanet.factory != null).ToString());
            }
        }
        catch (Exception ex)
        {
            builder.AppendLine("- unavailable: " + ex.GetType().Name + ": " + ex.Message);
        }

        if (context != null)
        {
            builder.AppendLine("Provided context:");
            AppendContextValue(builder, "Note", context.Note);
            AppendContextValue(builder, "PlanetId", context.PlanetId);
            AppendContextValue(builder, "PlanetName", context.PlanetName);
            AppendContextValue(builder, "EntityId", context.EntityId);
            AppendContextValue(builder, "ProtoId", context.ProtoId);
            AppendContextValue(builder, "ModelIndex", context.ModelIndex);
            AppendContextValue(builder, "FactoryEntityCursor", context.FactoryEntityCursor);
        }

        builder.AppendLine();
    }

    private static void AppendOptionalName(StringBuilder builder, object source)
    {
        var name = ReadStringMember(source, "displayName") ?? ReadStringMember(source, "name");
        if (!string.IsNullOrWhiteSpace(name))
        {
            builder.Append(" | ");
            builder.Append(name);
        }
    }

    private static void AppendContextValue(StringBuilder builder, string name, object value)
    {
        if (value == null)
        {
            return;
        }

        builder.Append("- ");
        builder.Append(name);
        builder.Append(": ");
        builder.AppendLine(value.ToString());
    }

    private static string ReadStringMember(object source, string name)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var type = source.GetType();
        return type.GetField(name, flags)?.GetValue(source)?.ToString() ??
            type.GetProperty(name, flags)?.GetValue(source, null)?.ToString();
    }

    private static void AppendFocalText(StringBuilder builder, string focalText)
    {
        if (string.IsNullOrWhiteSpace(focalText))
        {
            return;
        }

        builder.AppendLine("== Focal Error Text ==");
        builder.AppendLine(focalText.Trim());
        builder.AppendLine();
    }

    private static void AppendCandidatePlugins(StringBuilder builder, string focalText, IReadOnlyList<ErrorReport> reports)
    {
        var haystack = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(focalText))
        {
            haystack.AppendLine(focalText);
        }

        foreach (var report in reports)
        {
            haystack.AppendLine(report.OwnerModGuid);
            haystack.AppendLine(report.ErrorType);
            haystack.AppendLine(report.Message);
            haystack.AppendLine(report.StackTrace);
        }

        string text = haystack.ToString();
        var candidates = Chainloader.PluginInfos.Values
            .Where(plugin => ContainsToken(text, plugin.Metadata.GUID) || ContainsToken(text, plugin.Metadata.Name))
            .OrderBy(plugin => plugin.Metadata.GUID, StringComparer.Ordinal)
            .ToArray();

        builder.AppendLine("== Candidate Plugins By Text Hit ==");
        if (candidates.Length == 0)
        {
            builder.AppendLine("- none");
            builder.AppendLine();
            return;
        }

        foreach (var plugin in candidates)
        {
            builder.Append("- ");
            builder.Append(plugin.Metadata.GUID);
            builder.Append(" | ");
            builder.Append(plugin.Metadata.Name);
            builder.Append(" | ");
            builder.AppendLine(plugin.Metadata.Version.ToString());
        }

        builder.AppendLine();
    }

    private static bool ContainsToken(string haystack, string token)
    {
        return !string.IsNullOrWhiteSpace(token)
            && haystack.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static void AppendReports(StringBuilder builder, IReadOnlyList<ErrorReport> reports)
    {
        builder.AppendLine("== Recent Error Reports ==");
        if (reports.Count == 0)
        {
            builder.AppendLine("- none");
            builder.AppendLine();
            return;
        }

        foreach (var report in reports)
        {
            builder.Append("- ");
            builder.Append(report.OwnerModGuid);
            builder.Append(" | ");
            builder.Append(report.ErrorType);
            builder.Append(" | ");
            builder.AppendLine(FirstLine(report.Message));
            AppendReportContext(builder, report.Context);
        }

        builder.AppendLine();
    }

    private static void AppendReportContext(StringBuilder builder, ErrorDiagnosticContext context)
    {
        if (context == null)
        {
            return;
        }

        var values = new List<string>();
        AddContextValue(values, "Note", context.Note);
        AddContextValue(values, "PlanetId", context.PlanetId);
        AddContextValue(values, "PlanetName", context.PlanetName);
        AddContextValue(values, "EntityId", context.EntityId);
        AddContextValue(values, "ProtoId", context.ProtoId);
        AddContextValue(values, "ModelIndex", context.ModelIndex);
        AddContextValue(values, "FactoryEntityCursor", context.FactoryEntityCursor);
        if (values.Count == 0)
        {
            return;
        }

        builder.Append("  context: ");
        builder.AppendLine(string.Join(" | ", values));
    }

    private static void AddContextValue(List<string> values, string name, object value)
    {
        if (value == null)
        {
            return;
        }

        values.Add(name + "=" + value);
    }

    private static void AppendDeclarations(StringBuilder builder)
    {
        builder.AppendLine("== DSPCore Declarations ==");
        builder.AppendLine("Features:");
        foreach (var feature in DspCore.Features.GetAll())
        {
            builder.Append("- ");
            builder.Append(feature.Id);
            builder.Append(" | priority ");
            builder.Append(feature.Priority.ToString());
            builder.Append(" | ");
            builder.AppendLine(feature.DisplayName);
        }

        builder.AppendLine("Modules:");
        foreach (var module in DspCore.Modules.GetAll().OrderBy(item => item.Id, StringComparer.Ordinal))
        {
            builder.Append("- ");
            builder.Append(module.Id);
            builder.Append(" | ");
            builder.AppendLine(module.DisplayName);
        }

        builder.AppendLine("Declared patches:");
        var patches = DspCore.Patches.GetAll();
        if (patches.Count == 0)
        {
            builder.AppendLine("- none");
        }
        else
        {
            foreach (var patch in patches.OrderBy(item => item.OwnerModGuid, StringComparer.Ordinal).ThenBy(item => item.Id, StringComparer.Ordinal))
            {
                builder.Append("- ");
                builder.Append(patch.OwnerModGuid);
                builder.Append(" | ");
                builder.Append(patch.Id);
                builder.Append(" | ");
                builder.AppendLine(patch.Description);
            }
        }

        builder.AppendLine("Interop:");
        var commands = DspCore.Interop.GetCommands();
        var services = DspCore.Interop.GetServices();
        if (commands.Count == 0 && services.Count == 0)
        {
            builder.AppendLine("- none");
        }
        else
        {
            foreach (var service in services)
            {
                builder.AppendLine($"- service: {service.ServiceId} | {service.OwnerModGuid}");
            }

            foreach (var command in commands)
            {
                builder.AppendLine($"- command: {command.CommandId} | {command.OwnerModGuid}");
            }
        }

        builder.AppendLine("Diagnostics:");
        var diagnostics = DspCore.Diagnostics.GetIssues();
        if (diagnostics.Count == 0)
        {
            builder.AppendLine("- none");
        }
        else
        {
            foreach (var issue in diagnostics.OrderByDescending(item => item.Severity).ThenBy(item => item.Code, StringComparer.Ordinal))
            {
                builder.Append("- ");
                builder.Append(issue.Severity);
                builder.Append(" | ");
                builder.Append(issue.OwnerModGuid);
                builder.Append(" | ");
                builder.Append(issue.Code);
                builder.Append(" | ");
                builder.Append(issue.Message);
                if (!string.IsNullOrWhiteSpace(issue.Subject))
                {
                    builder.Append(" | ");
                    builder.Append(issue.Subject);
                }

                builder.AppendLine();
            }
        }

        builder.AppendLine();
    }

    private static void AppendHarmonyPatchMap(StringBuilder builder, int maxPatchedMethods)
    {
        builder.AppendLine("== Harmony Patch Map ==");
        MethodBase[] methods;
        try
        {
            methods = Harmony.GetAllPatchedMethods()
                .OrderBy(FormatMethod, StringComparer.Ordinal)
                .Take(maxPatchedMethods)
                .ToArray();
        }
        catch (Exception ex)
        {
            builder.AppendLine("- unavailable: " + ex.GetType().Name + ": " + ex.Message);
            builder.AppendLine();
            return;
        }

        if (methods.Length == 0)
        {
            builder.AppendLine("- none");
            builder.AppendLine();
            return;
        }

        foreach (var method in methods)
        {
            var owners = GetPatchOwners(method);
            builder.Append("- ");
            builder.Append(FormatMethod(method));
            builder.Append(" <- ");
            builder.AppendLine(owners.Length == 0 ? "unknown" : string.Join(", ", owners));
        }

        builder.AppendLine();
    }

    private static string[] GetPatchOwners(MethodBase method)
    {
        try
        {
            var info = Harmony.GetPatchInfo(method);
            return info?.Owners?.OrderBy(owner => owner, StringComparer.Ordinal).ToArray() ?? Array.Empty<string>();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static string FormatMethod(MethodBase method)
    {
        return (method.DeclaringType?.FullName ?? "<unknown>") + "." + method.Name;
    }

    private static string FirstLine(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        int index = value.IndexOfAny(new[] { '\r', '\n' });
        return index >= 0 ? value.Substring(0, index) : value;
    }
}
