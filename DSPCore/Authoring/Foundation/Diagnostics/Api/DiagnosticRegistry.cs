using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 收集作者声明诊断项并运行内置声明检查。
/// Collects author declaration diagnostics and runs built-in declaration checks.
/// </summary>
internal sealed class DiagnosticRegistry
{
    private readonly object syncRoot = new();
    private readonly List<(ExclusiveDomainClaim Claim, bool Exclusive)> declarations = new();
    private readonly List<VanillaMutationConflict> mutations = new();
    internal readonly System.Runtime.CompilerServices.ConditionalWeakTable<BepInEx.BaseUnityPlugin, ModContext> PluginContexts = new();
    private readonly Dictionary<string, System.Reflection.Assembly> bindings = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> inconsistent = new(StringComparer.OrdinalIgnoreCase);

    internal void Bind(string owner, ModKind kind, System.Reflection.Assembly assembly, params string[] domains)
    {
        if (string.IsNullOrWhiteSpace(owner)) throw new ArgumentException("A mod GUID is required.", nameof(owner));
        if (kind is not (ModKind.Standard or ModKind.VanillaOverhaul)) throw new ArgumentOutOfRangeException(nameof(kind));
        if (domains == null) throw new ArgumentNullException(nameof(domains));
        foreach (string domain in domains)
            if (string.IsNullOrWhiteSpace(domain) || domain.Trim().StartsWith("resource:", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("An exclusive domain must be nonempty and cannot use the resource prefix.", nameof(domains));
        owner = owner.Trim();
        lock (syncRoot)
        {
            if (bindings.TryGetValue(owner, out var existing) && existing != assembly)
            {
                inconsistent.Add(owner);
                throw new InvalidOperationException($"Conflicting DSPCore bindings for {owner}.");
            }
            bindings[owner] = assembly;
            foreach (string domain in domains) ClaimExclusiveDomain(owner, domain);
            if (kind == ModKind.VanillaOverhaul) ClaimExclusiveDomain(owner, ExclusiveDomains.VanillaOverhaul);
        }
    }

    internal ModKind GetKind(string owner)
    {
        lock (syncRoot)
            return declarations.Any(d => d.Exclusive && IdComparer.Equals(d.Claim.DomainId, ExclusiveDomains.VanillaOverhaul) &&
                IdComparer.Equals(d.Claim.OwnerModGuid, owner)) ? ModKind.VanillaOverhaul : ModKind.Standard;
    }

    internal System.Reflection.Assembly GetBoundAssembly(string owner)
    {
        lock (syncRoot)
            return bindings.TryGetValue(owner, out var entry) ? entry
                : throw new InvalidOperationException($"No DSPCore binding for {owner}.");
    }

    internal bool HasBinding(string owner, System.Reflection.Assembly? assembly)
    {
        lock (syncRoot) return bindings.TryGetValue(owner, out var entry) && entry == assembly;
    }

    internal string[] InconsistentBindings()
    {
        lock (syncRoot) return inconsistent.ToArray();
    }

    internal bool ClaimResource(string owner, string resource, string? name = null)
    {
        string domain = "resource:" + resource;
        lock (syncRoot)
        {
            ClaimExclusiveDomain(owner, domain, name);
            return !declarations.Any(d => d.Exclusive && IdComparer.Equals(domain, d.Claim.DomainId) && !IdComparer.Equals(owner.Trim(), d.Claim.OwnerModGuid));
        }
    }
    private IReadOnlyList<HarmonyPatchCollision> collisions = Array.Empty<HarmonyPatchCollision>();
    private static readonly StringComparer IdComparer = StringComparer.OrdinalIgnoreCase;

    /// <summary>登记独占域，重复声明会合并兼容列表并采用新的非空原因。Claims a domain, merging compatibility and updating the reason when supplied.</summary>
    public void ClaimExclusiveDomain(string ownerModGuid, string domainId, string? reason = null, params string[] compatibleModGuids) =>
        UpdateDomain(ownerModGuid, domainId, reason, compatibleModGuids, exclusive: true);

    /// <summary>为指定域追加兼容模组，保留现有独占状态。Adds compatible mods without changing the domain's claim status.</summary>
    public void DeclareDomainCompatibleWith(string ownerModGuid, string domainId, params string[] compatibleModGuids) =>
        UpdateDomain(ownerModGuid, domainId, null, compatibleModGuids, exclusive: false);

    private void UpdateDomain(string ownerModGuid, string domainId, string? reason, string[] compatibleModGuids, bool exclusive)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid)) throw new ArgumentException("A mod GUID is required.", nameof(ownerModGuid));
        if (string.IsNullOrWhiteSpace(domainId)) throw new ArgumentException("A domain ID is required.", nameof(domainId));
        string owner = ownerModGuid.Trim(), domain = domainId.Trim();
        lock (syncRoot)
        {
            int index = declarations.FindIndex(d => IdComparer.Equals(d.Claim.DomainId, domain) && IdComparer.Equals(d.Claim.OwnerModGuid, owner));
            var previous = index < 0 ? null : declarations[index].Claim;
            var compatible = (previous?.CompatibleModGuids ?? Array.Empty<string>())
                .Concat(compatibleModGuids ?? Array.Empty<string>()).Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id.Trim()).Where(id => !IdComparer.Equals(id, owner)).Distinct(IdComparer).ToArray();
            var claim = new ExclusiveDomainClaim(previous?.DomainId ?? domain, previous?.OwnerModGuid ?? owner,
                string.IsNullOrWhiteSpace(reason) ? previous?.Reason : reason!.Trim(), Array.AsReadOnly(compatible));
            if (index < 0) declarations.Add((claim, exclusive));
            else declarations[index] = (claim, exclusive || declarations[index].Exclusive);
        }
    }

    /// <summary>获取独占域声明快照。Gets a snapshot of exclusive domain claims.</summary>
    public IReadOnlyList<ExclusiveDomainClaim> GetExclusiveDomainClaims()
    {
        lock (syncRoot)
        {
            return declarations.Where(d => d.Exclusive).Select(d => d.Claim).ToArray();
        }
    }

    /// <summary>列出同域内双方都未声明兼容的模组对。Lists pairs in the same domain where neither mod declared compatibility.</summary>
    public IReadOnlyList<ExclusiveDomainConflict> GetExclusiveDomainConflicts()
    {
        var result = new List<ExclusiveDomainConflict>();
        foreach (var group in GetExclusiveDomainClaims().GroupBy(c => c.DomainId, IdComparer))
        {
            var members = group.ToArray();
            for (int i = 0; i < members.Length; i++)
            for (int j = i + 1; j < members.Length; j++)
            {
                var first = members[i];
                var second = members[j];
                if (IdComparer.Equals(group.Key, ExclusiveDomains.VanillaOverhaul) || group.Key.StartsWith("resource:", StringComparison.OrdinalIgnoreCase) ||
                    (!first.CompatibleModGuids.Contains(second.OwnerModGuid, IdComparer) &&
                     !second.CompatibleModGuids.Contains(first.OwnerModGuid, IdComparer)))
                    result.Add(new ExclusiveDomainConflict(first, second));
            }
        }
        return result;
    }

    /// <summary>获取加载期间的原版字段写入冲突。Gets vanilla field write conflicts observed during loading.</summary>
    public IReadOnlyList<VanillaMutationConflict> GetVanillaMutationConflicts()
    {
        lock (syncRoot)
        {
            return mutations.ToArray();
        }
    }

    internal void RecordVanillaMutation(VanillaMutationConflict conflict)
    {
        lock (syncRoot)
        {
            mutations.Add(conflict);
        }

        Error(conflict.SecondModGuid, "proto.vanilla.writeConflict",
            $"{conflict.FirstModGuid} ({conflict.FirstPhase}) and {conflict.SecondModGuid} ({conflict.SecondPhase}) changed the same vanilla field.",
            $"{conflict.ProtoKind} {conflict.ProtoId}.{conflict.FieldName}");
    }
    /// <summary>获取加载后扫描到的 Harmony 补丁冲突。Gets Harmony patch collisions found after loading.</summary>
    public IReadOnlyList<HarmonyPatchCollision> GetHarmonyPatchCollisions()
    {
        lock (syncRoot)
        {
            return collisions;
        }
    }

    internal void SetHarmonyPatchCollisions(IReadOnlyList<HarmonyPatchCollision> results)
    {
        var snapshot = Array.AsReadOnly(results.ToArray());
        lock (syncRoot)
        {
            collisions = snapshot;
        }
    }

    private readonly List<DiagnosticIssue> manualIssues = new();
    private IReadOnlyList<DiagnosticIssue> builtInIssues = Array.Empty<DiagnosticIssue>();
    private IReadOnlyList<DiagnosticIssue> proliferatorIssues = Array.Empty<DiagnosticIssue>();
    [ThreadStatic] private static DiagnosticRegistry? activeBuiltInRegistry;
    [ThreadStatic] private static List<DiagnosticIssue>? currentBuiltInIssues;

    /// <summary>
    /// 记录一个诊断项。
    /// Records a diagnostic issue.
    /// </summary>
    /// <param name="issue">诊断项。Diagnostic issue.</param>
    public void Report(DiagnosticIssue issue)
    {
        if (issue == null)
        {
            throw new ArgumentNullException(nameof(issue));
        }

        if (ReferenceEquals(activeBuiltInRegistry, this) && currentBuiltInIssues != null)
        {
            currentBuiltInIssues.Add(issue);
            return;
        }

        lock (syncRoot)
        {
            manualIssues.Add(issue);
        }
    }

    /// <summary>
    /// 记录一个信息诊断项。
    /// Records an informational diagnostic issue.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="code">稳定诊断代码。Stable diagnostic code.</param>
    /// <param name="message">诊断消息。Diagnostic message.</param>
    /// <param name="subject">相关声明对象。Related declaration subject.</param>
    public void Info(string ownerModGuid, string code, string message, string? subject = null)
    {
        Report(new DiagnosticIssue(DiagnosticSeverity.Info, ownerModGuid, code, message, subject));
    }

    /// <summary>
    /// 记录一个警告诊断项。
    /// Records a warning diagnostic issue.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="code">稳定诊断代码。Stable diagnostic code.</param>
    /// <param name="message">诊断消息。Diagnostic message.</param>
    /// <param name="subject">相关声明对象。Related declaration subject.</param>
    public void Warn(string ownerModGuid, string code, string message, string? subject = null)
    {
        Report(new DiagnosticIssue(DiagnosticSeverity.Warning, ownerModGuid, code, message, subject));
    }

    /// <summary>
    /// 记录一个错误诊断项。
    /// Records an error diagnostic issue.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="code">稳定诊断代码。Stable diagnostic code.</param>
    /// <param name="message">诊断消息。Diagnostic message.</param>
    /// <param name="subject">相关声明对象。Related declaration subject.</param>
    public void Error(string ownerModGuid, string code, string message, string? subject = null)
    {
        Report(new DiagnosticIssue(DiagnosticSeverity.Error, ownerModGuid, code, message, subject));
    }

    /// <summary>
    /// 运行内置作者声明检查。
    /// Runs built-in author declaration checks.
    /// </summary>
    /// <returns>诊断项快照。Diagnostic issue snapshot.</returns>
    public IReadOnlyList<DiagnosticIssue> RunBuiltInChecks()
    {
        var nextBuiltInIssues = new List<DiagnosticIssue>();
        var previousIssues = currentBuiltInIssues;
        var previousRegistry = activeBuiltInRegistry;
        currentBuiltInIssues = nextBuiltInIssues;
        activeBuiltInRegistry = this;
        try
        {
            foreach (var pair in GetExclusiveDomainConflicts())
                Error(pair.First.OwnerModGuid, "mod.conflict.exclusiveDomain",
                    $"{pair.First.Describe()} and {pair.Second.Describe()} claim the same exclusive domain.", pair.DomainId);
            IReadOnlyList<HarmonyPatchCollision> collisionSnapshot;
            lock (syncRoot)
            {
                collisionSnapshot = collisions;
            }
            foreach (var collision in collisionSnapshot)
                Info(DSPCorePlugin.PluginGuid, "harmony.patch.collision", string.Join(", ", collision.Owners), collision.TargetMethod);
            CheckProtoIds();
            CheckGridIndexes();
            CheckTabs();
            CheckOptions();
            CheckLocalizations();
        }
        finally
        {
            currentBuiltInIssues = previousIssues;
            activeBuiltInRegistry = previousRegistry;
        }

        lock (syncRoot)
        {
            builtInIssues = nextBuiltInIssues.ToArray();
        }
        return GetIssues();
    }

    /// <summary>
    /// 获取已记录的诊断项。
    /// Gets recorded diagnostic issues.
    /// </summary>
    /// <returns>诊断项快照。Diagnostic issue snapshot.</returns>
    public IReadOnlyList<DiagnosticIssue> GetIssues()
    {
        lock (syncRoot)
        {
            return manualIssues.Concat(builtInIssues).Concat(proliferatorIssues).ToArray();
        }
    }

    internal void SetProliferatorIssues(IReadOnlyList<DiagnosticIssue> issues)
    {
        var snapshot = issues == null ? Array.Empty<DiagnosticIssue>() : issues.ToArray();
        lock (syncRoot)
        {
            proliferatorIssues = Array.AsReadOnly(snapshot);
        }
    }

    private void CheckProtoIds()
    {
        var registrations = DspCore.ProtoRegistration.GetAll();
        foreach (var entry in registrations)
        {
            var id = ReadInt(entry.Proto, "ID") ?? 0;
            if (id <= 0 && entry.StableId == null)
            {
                Error(entry.OwnerModGuid, "proto.id.missing", "Registered proto has no positive ID.", DescribeProto(entry));
            }
        }

        foreach (var group in registrations
            .Select(item => new { Entry = item, Id = ReadInt(item.Proto, "ID") ?? 0 })
            .Where(item => item.Id > 0 && item.Entry.StableId == null)
            .GroupBy(item => item.Entry.Kind.ToString() + ":" + item.Id, StringComparer.Ordinal))
        {
            var items = group.ToArray();
            if (items.Length <= 1)
            {
                continue;
            }

            var first = items[0].Entry;
            Error(
                first.OwnerModGuid,
                "proto.id.duplicate",
                "Multiple registered protos use the same kind and ID: " + group.Key + ".",
                string.Join(", ", items.Select(item => DescribeProto(item.Entry)).ToArray()));
        }
    }

    private void CheckGridIndexes()
    {
        var entries = DspCore.ProtoRegistration.GetAll()
            .Select(item => new { Entry = item, GridIndex = ReadInt(item.Proto, "GridIndex") ?? 0 })
            .Where(item => (item.Entry.Kind == ProtoKind.Item || item.Entry.Kind == ProtoKind.Recipe) && item.GridIndex > 0)
            .ToArray();

        foreach (var group in entries.GroupBy(item => item.Entry.Kind.ToString() + ":" + item.GridIndex.ToString(), StringComparer.Ordinal))
        {
            var items = group.ToArray();
            if (items.Length <= 1)
            {
                continue;
            }

            var first = items[0].Entry;
            Warn(
                first.OwnerModGuid,
                "proto.gridIndex.duplicate",
                "Multiple registered protos use the same GridIndex: " + group.Key + ". Runtime may apply fallback placement.",
                string.Join(", ", items.Select(item => DescribeProto(item.Entry)).ToArray()));
        }

        var customTabs = new HashSet<int>(DspCore.Tabs.GetRegistrations().Select(registration => registration.Slot.Value));
        foreach (var item in entries)
        {
            var tabValue = item.GridIndex / 1000;
            if (tabValue >= TabSlot.FirstCustomValue && !customTabs.Contains(tabValue))
            {
                Warn(
                    item.Entry.OwnerModGuid,
                    "proto.gridIndex.tabMissing",
                    "Registered proto uses a custom GridIndex tab without a matching DSPCore tab declaration.",
                    DescribeProto(item.Entry) + " GridIndex=" + item.GridIndex.ToString());
            }
        }
    }

    private void CheckTabs()
    {
        foreach (var tab in DspCore.Tabs.GetAll())
        {
            if (string.IsNullOrWhiteSpace(tab.IconId))
            {
                Warn(tab.OwnerModGuid, "tab.icon.missing", "Registered tab has no icon id.", tab.Id);
                continue;
            }

            if (!DspCore.Icons.TryGet(tab.IconId, out _))
            {
                Warn(tab.OwnerModGuid, "tab.icon.unknown", "Registered tab references an icon id that is not registered.", tab.Id + " -> " + tab.IconId);
            }
        }
    }

    private void CheckOptions()
    {
        var pageIds = new HashSet<string>(DspCore.Options.GetPages().Select(page => page.PageId), StringComparer.Ordinal);
        foreach (var option in DspCore.Options.GetAll())
        {
            if (option.PageId is not string pageId || string.IsNullOrWhiteSpace(pageId))
            {
                continue;
            }

            if (!pageIds.Contains(pageId))
            {
                Warn(
                    DSPCorePlugin.PluginGuid,
                    "option.page.unknown",
                    "Registered option references a page id that is not registered.",
                    option.Section + "/" + option.Key + " -> " + pageId);
            }
        }
    }

    private void CheckLocalizations()
    {
        var all = DspCore.Resources.GetLocalizations();
        var modLanguages = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
        foreach (var entry in all)
        {
            var id = LocalizationLanguages.ResolveId(entry.Language);
            if (id <= 0) continue;
            if (!modLanguages.TryGetValue(entry.OwnerModGuid, out var set))
            {
                set = new HashSet<int>();
                modLanguages[entry.OwnerModGuid] = set;
            }

            set.Add(id);
        }

        foreach (var group in all.GroupBy(item => item.OwnerModGuid + ":" + item.Key, StringComparer.Ordinal))
        {
            var entries = group.ToArray();
            var owner = entries[0].OwnerModGuid;
            if (!modLanguages.TryGetValue(owner, out var expectedIds) || expectedIds.Count <= 1)
            {
                continue;
            }

            var presentIds = new HashSet<int>();
            foreach (var item in entries)
            {
                var id = LocalizationLanguages.ResolveId(item.Language);
                if (id > 0) presentIds.Add(id);
            }

            if (presentIds.Count >= expectedIds.Count)
            {
                continue;
            }

            var missing = new List<string>();
            foreach (var expectedId in expectedIds)
            {
                if (!presentIds.Contains(expectedId))
                {
                    missing.Add(LocalizationLanguages.TryGetCanonicalCode(expectedId, out var code) ? code : expectedId.ToString());
                }
            }

            missing.Sort(StringComparer.OrdinalIgnoreCase);
            Warn(
                owner,
                "localization.language.incomplete",
                "Localization key is missing one or more languages declared by the same mod.",
                entries[0].Key + " missing=" + string.Join(",", missing.ToArray()));
        }
    }

    private static int? ReadInt(object source, string name)
    {
        var type = source.GetType();
        var field = type.GetField(name);
        if (field?.GetValue(source) is int fieldValue)
        {
            return fieldValue;
        }

        var property = type.GetProperty(name);
        return property?.GetValue(source, null) is int propertyValue ? propertyValue : null;
    }

    private static string DescribeProto(ProtoRegistrationEntry entry)
    {
        var id = ReadInt(entry.Proto, "ID") ?? 0;
        return entry.Kind + ":" + id.ToString() + " owner=" + entry.OwnerModGuid + " phase=" + entry.Phase;
    }
}
