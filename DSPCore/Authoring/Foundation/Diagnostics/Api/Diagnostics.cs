using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者声明诊断能力的短入口。
/// Short entry point for author declaration diagnostics.
/// </summary>
public static class Diagnostics
{
    /// <summary>声明原版整体重制，与其他整体重制互斥。Declares a total conversion that conflicts with every other total conversion.</summary>
    public static ModContext AsVanillaOverhaul(this ModContext mod)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.Diagnostics.ClaimExclusiveDomain(mod.Guid, ExclusiveDomains.VanillaOverhaul);
        return mod;
    }

    /// <summary>声明一个独占域，可附加玩家可读原因。Claims an exclusive domain with an optional reason for players.</summary>
    public static ModContext Exclusive(this ModContext mod, ExclusiveDomain domain, string? reason = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (domain == null) throw new ArgumentNullException(nameof(domain));
        DspCore.Diagnostics.ClaimExclusiveDomain(mod.Guid, domain.Id, reason);
        return mod;
    }

    /// <summary>声明指定域的兼容模组，仍检查具体资源冲突。Allows a partner in one domain while retaining resource conflict checks.</summary>
    public static ModContext CompatibleWith(this ModContext mod, ExclusiveDomain domain, string partnerGuid)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (domain == null) throw new ArgumentNullException(nameof(domain));
        DspCore.Diagnostics.DeclareDomainCompatibleWith(mod.Guid, domain.Id, ModContext.RequireText(partnerGuid, nameof(partnerGuid)));
        return mod;
    }

    /// <summary>以已绑定模组身份报告信息。Reports information under the bound mod.</summary>
    public static void Info(this ModContext mod, string code, string message, string? subject = null) =>
        DspCore.Diagnostics.Info((mod ?? throw new ArgumentNullException(nameof(mod))).Guid, code, message, subject);

    /// <summary>以已绑定模组身份报告警告。Reports a warning under the bound mod.</summary>
    public static void Warn(this ModContext mod, string code, string message, string? subject = null) =>
        DspCore.Diagnostics.Warn((mod ?? throw new ArgumentNullException(nameof(mod))).Guid, code, message, subject);

    /// <summary>以已绑定模组身份报告错误。Reports an error under the bound mod.</summary>
    public static void Error(this ModContext mod, string code, string message, string? subject = null) =>
        DspCore.Diagnostics.Error((mod ?? throw new ArgumentNullException(nameof(mod))).Guid, code, message, subject);

    /// <summary>获取独占域声明快照。Gets a snapshot of exclusive domain claims.</summary>
    public static IReadOnlyList<ExclusiveDomainClaim> GetExclusiveDomainClaims() => DspCore.Diagnostics.GetExclusiveDomainClaims();

    /// <summary>获取未解决的独占域冲突。Gets unresolved exclusive domain conflicts.</summary>
    public static IReadOnlyList<ExclusiveDomainConflict> GetExclusiveDomainConflicts() => DspCore.Diagnostics.GetExclusiveDomainConflicts();

    /// <summary>获取原版字段写入冲突。Gets vanilla field write conflicts.</summary>
    public static IReadOnlyList<VanillaMutationConflict> GetVanillaMutationConflicts() => DspCore.Diagnostics.GetVanillaMutationConflicts();

    /// <summary>获取加载后发现的 Harmony 补丁冲突。Gets Harmony patch collisions detected after loading.</summary>
    public static IReadOnlyList<HarmonyPatchCollision> GetHarmonyPatchCollisions() => DspCore.Diagnostics.GetHarmonyPatchCollisions();

    /// <summary>为当前模组登记 CPU 计时项，父项须先注册。Registers a CPU sample for this mod under an optional previously registered parent.</summary>
    public static ProfilerSampleHandle RegisterProfilerEntry(this ModContext mod, string id, string displayName, string? parentId = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (parentId != null && parentId.IndexOf(':') < 0)
            parentId = ModContext.QualifySimulationKey(mod.Guid, parentId);
        return ProfilerRegistry.Register(ModContext.QualifySimulationKey(mod.Guid, id), mod.Guid,
            ModContext.RequireText(displayName, nameof(displayName)), parentId);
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
