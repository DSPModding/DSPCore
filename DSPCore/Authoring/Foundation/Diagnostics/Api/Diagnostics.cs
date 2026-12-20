using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者声明诊断能力的短入口。
/// Short entry point for author declaration diagnostics.
/// </summary>
public static class Diagnostics
{
    /// <summary>以已绑定模组身份报告信息。Reports information under the bound mod.</summary>
    public static void Info(this ModContext mod, string code, string message, string? subject = null) =>
        Info((mod ?? throw new System.ArgumentNullException(nameof(mod))).Guid, code, message, subject);

    /// <summary>以已绑定模组身份报告警告。Reports a warning under the bound mod.</summary>
    public static void Warn(this ModContext mod, string code, string message, string? subject = null) =>
        Warn((mod ?? throw new System.ArgumentNullException(nameof(mod))).Guid, code, message, subject);

    /// <summary>以已绑定模组身份报告错误。Reports an error under the bound mod.</summary>
    public static void Error(this ModContext mod, string code, string message, string? subject = null) =>
        Error((mod ?? throw new System.ArgumentNullException(nameof(mod))).Guid, code, message, subject);

    /// <summary>声明独占域和兼容模组。Claims an exclusive domain and lists compatible mods.</summary>
    public static void ClaimExclusiveDomain(string ownerModGuid, string domainId, string? reason = null, params string[] compatibleModGuids) =>
        DspCore.Diagnostics.ClaimExclusiveDomain(ownerModGuid, domainId, reason, compatibleModGuids);

    /// <summary>为指定独占域追加兼容模组。Adds compatible mods to a domain claim.</summary>
    public static void DeclareDomainCompatibleWith(string ownerModGuid, string domainId, params string[] compatibleModGuids) =>
        DspCore.Diagnostics.DeclareDomainCompatibleWith(ownerModGuid, domainId, compatibleModGuids);

    /// <summary>获取独占域声明快照。Gets a snapshot of exclusive domain claims.</summary>
    public static IReadOnlyList<ExclusiveDomainClaim> GetExclusiveDomainClaims() => DspCore.Diagnostics.GetExclusiveDomainClaims();

    /// <summary>获取未解决的独占域冲突。Gets unresolved exclusive domain conflicts.</summary>
    public static IReadOnlyList<ExclusiveDomainConflict> GetExclusiveDomainConflicts() => DspCore.Diagnostics.GetExclusiveDomainConflicts();

    /// <summary>获取原版字段写入冲突。Gets vanilla field write conflicts.</summary>
    public static IReadOnlyList<VanillaMutationConflict> GetVanillaMutationConflicts() => DspCore.Diagnostics.GetVanillaMutationConflicts();

    /// <summary>获取加载后发现的 Harmony 补丁冲突。Gets Harmony patch collisions detected after loading.</summary>
    public static IReadOnlyList<HarmonyPatchCollision> GetHarmonyPatchCollisions() => DspCore.Diagnostics.GetHarmonyPatchCollisions();

    /// <summary>注册 CPU 性能面板中的计时项，父项须先注册。Registers a CPU panel sample under an optional previously registered parent.</summary>
    public static ProfilerSampleHandle RegisterProfilerEntry(string id, string ownerModGuid, string displayName, string? parentId = null) =>
        ProfilerRegistry.Register(id, ownerModGuid, displayName, parentId);

    /// <summary>
    /// 记录一个诊断项。
    /// Records a diagnostic issue.
    /// </summary>
    /// <param name="issue">诊断项。Diagnostic issue.</param>
    public static void Report(DiagnosticIssue issue)
    {
        DspCore.Diagnostics.Report(issue);
    }

    /// <summary>
    /// 记录一个信息诊断项。
    /// Records an informational diagnostic issue.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="code">稳定诊断代码。Stable diagnostic code.</param>
    /// <param name="message">诊断消息。Diagnostic message.</param>
    /// <param name="subject">相关声明对象。Related declaration subject.</param>
    public static void Info(string ownerModGuid, string code, string message, string? subject = null)
    {
        DspCore.Diagnostics.Info(ownerModGuid, code, message, subject);
    }

    /// <summary>
    /// 记录一个警告诊断项。
    /// Records a warning diagnostic issue.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="code">稳定诊断代码。Stable diagnostic code.</param>
    /// <param name="message">诊断消息。Diagnostic message.</param>
    /// <param name="subject">相关声明对象。Related declaration subject.</param>
    public static void Warn(string ownerModGuid, string code, string message, string? subject = null)
    {
        DspCore.Diagnostics.Warn(ownerModGuid, code, message, subject);
    }

    /// <summary>
    /// 记录一个错误诊断项。
    /// Records an error diagnostic issue.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="code">稳定诊断代码。Stable diagnostic code.</param>
    /// <param name="message">诊断消息。Diagnostic message.</param>
    /// <param name="subject">相关声明对象。Related declaration subject.</param>
    public static void Error(string ownerModGuid, string code, string message, string? subject = null)
    {
        DspCore.Diagnostics.Error(ownerModGuid, code, message, subject);
    }

    /// <summary>
    /// 运行 DSPCore 内置作者声明检查。
    /// Runs DSPCore built-in author declaration checks.
    /// </summary>
    /// <returns>诊断项快照。Diagnostic issue snapshot.</returns>
    public static IReadOnlyList<DiagnosticIssue> RunBuiltInChecks()
    {
        return DspCore.Diagnostics.RunBuiltInChecks();
    }

    /// <summary>
    /// 获取已记录的诊断项。
    /// Gets recorded diagnostic issues.
    /// </summary>
    /// <returns>诊断项快照。Diagnostic issue snapshot.</returns>
    public static IReadOnlyList<DiagnosticIssue> GetIssues()
    {
        return DspCore.Diagnostics.GetIssues();
    }
}
