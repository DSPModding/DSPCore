using System;
using System.Collections.Generic;
using UnityEngine;

namespace DSPCore;

/// <summary>
/// 作者侧错误报告入口。
/// Author-facing error reporting entry point.
/// </summary>
public static class Errors
{
    /// <summary>
    /// 获取所有错误报告。
    /// Gets all error reports.
    /// </summary>
    public static IReadOnlyList<ErrorReport> GetReports()
    {
        return DspCore.Errors.GetReports();
    }

    /// <summary>
    /// 生成包含错误报告、作者声明和 Harmony 补丁概览的诊断文本。
    /// Builds diagnostic text containing error reports, author declarations, and a Harmony patch overview.
    /// </summary>
    public static string BuildDiagnosticText(string? focalText = null, int maxReports = 20, int maxPatchedMethods = 80)
    {
        return DspCore.Errors.BuildDiagnosticText(focalText, maxReports, maxPatchedMethods);
    }

    /// <summary>
    /// 生成带游戏对象上下文的诊断文本。
    /// Builds diagnostic text with game-object context.
    /// </summary>
    public static string BuildDiagnosticText(string? focalText, ErrorDiagnosticContext? context, int maxReports = 20, int maxPatchedMethods = 80)
    {
        return DspCore.Errors.BuildDiagnosticText(focalText, context, maxReports, maxPatchedMethods);
    }

    /// <summary>
    /// 生成诊断文本并复制到系统剪贴板。
    /// Builds diagnostic text and copies it to the system clipboard.
    /// </summary>
    public static string CopyDiagnosticText(string? focalText = null, int maxReports = 20, int maxPatchedMethods = 80)
    {
        string text = BuildDiagnosticText(focalText, maxReports, maxPatchedMethods);
        GUIUtility.systemCopyBuffer = text;
        return text;
    }

    /// <summary>
    /// 生成带游戏对象上下文的诊断文本并复制到系统剪贴板。
    /// Builds diagnostic text with game-object context and copies it to the system clipboard.
    /// </summary>
    public static string CopyDiagnosticText(string? focalText, ErrorDiagnosticContext? context, int maxReports = 20, int maxPatchedMethods = 80)
    {
        string text = BuildDiagnosticText(focalText, context, maxReports, maxPatchedMethods);
        GUIUtility.systemCopyBuffer = text;
        return text;
    }
}

/// <summary>提供已绑定模组的错误报告入口。Provides error reporting for bound mods.</summary>
public static class ModContextErrors
{
    /// <summary>以已绑定模组身份记录错误。Records an error for the bound mod.</summary>
    public static ErrorReport ReportError(this ModContext mod, string errorType, string message, string stackTrace, ErrorDiagnosticContext? context = null) =>
        DspCore.Errors.Report((mod ?? throw new ArgumentNullException(nameof(mod))).Guid, errorType, message, stackTrace, context);

    /// <summary>以已绑定模组身份记录异常。Records an exception for the bound mod.</summary>
    public static ErrorReport ReportException(this ModContext mod, Exception exception, ErrorDiagnosticContext? context = null) =>
        DspCore.Errors.ReportException((mod ?? throw new ArgumentNullException(nameof(mod))).Guid, exception, context);
}
