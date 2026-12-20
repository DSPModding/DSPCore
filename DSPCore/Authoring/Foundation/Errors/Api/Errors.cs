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
    /// 记录一个错误报告。
    /// Records an error report.
    /// </summary>
    public static void Report(ErrorReport report)
    {
        DspCore.Errors.Report(report);
    }

    /// <summary>
    /// 创建并记录一个错误报告。
    /// Creates and records an error report.
    /// </summary>
    /// <param name="ownerModGuid">报告方模组 GUID。Reporting mod GUID.</param>
    /// <param name="errorType">错误类型。Error type.</param>
    /// <param name="message">错误消息。Error message.</param>
    /// <param name="stackTrace">堆栈信息。Stack trace.</param>
    /// <param name="context">可选诊断上下文。Optional diagnostic context.</param>
    /// <returns>创建的错误报告。Created error report.</returns>
    public static ErrorReport Report(string ownerModGuid, string errorType, string message, string stackTrace, ErrorDiagnosticContext? context = null)
    {
        return DspCore.Errors.Report(ownerModGuid, errorType, message, stackTrace, context);
    }

    /// <summary>
    /// 从异常创建并记录错误报告。
    /// Creates and records an error report from an exception.
    /// </summary>
    public static ErrorReport ReportException(string ownerModGuid, Exception exception)
    {
        return DspCore.Errors.ReportException(ownerModGuid, exception);
    }

    /// <summary>
    /// 从异常和诊断上下文创建并记录错误报告。
    /// Creates and records an error report from an exception and diagnostic context.
    /// </summary>
    /// <param name="ownerModGuid">报告方模组 GUID。Reporting mod GUID.</param>
    /// <param name="exception">异常对象。Exception object.</param>
    /// <param name="context">可选诊断上下文。Optional diagnostic context.</param>
    /// <returns>创建的错误报告。Created error report.</returns>
    public static ErrorReport ReportException(string ownerModGuid, Exception exception, ErrorDiagnosticContext? context)
    {
        return DspCore.Errors.ReportException(ownerModGuid, exception, context);
    }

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
        Errors.Report((mod ?? throw new ArgumentNullException(nameof(mod))).Guid, errorType, message, stackTrace, context);

    /// <summary>以已绑定模组身份记录异常。Records an exception for the bound mod.</summary>
    public static ErrorReport ReportException(this ModContext mod, Exception exception, ErrorDiagnosticContext? context = null) =>
        Errors.ReportException((mod ?? throw new ArgumentNullException(nameof(mod))).Guid, exception, context);
}
