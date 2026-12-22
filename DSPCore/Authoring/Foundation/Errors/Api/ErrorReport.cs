namespace DSPCore;

/// <summary>
/// 描述一个 DSPCore 错误报告。
/// Describes a DSPCore error report.
/// </summary>
internal sealed record ErrorReport
{
    internal ErrorReport(string OwnerModGuid,
        string ErrorType,
        string Message,
        string StackTrace,
        ErrorDiagnosticContext? Context = null)
    {
        this.OwnerModGuid = OwnerModGuid;
        this.ErrorType = ErrorType;
        this.Message = Message;
        this.StackTrace = StackTrace;
        this.Context = Context;
    }

    /// <summary>报告方模组 GUID。Reporting mod GUID.</summary>
    public string OwnerModGuid { get; }

    /// <summary>错误类型。Error type.</summary>
    public string ErrorType { get; }

    /// <summary>错误消息。Error message.</summary>
    public string Message { get; }

    /// <summary>堆栈信息。Stack trace.</summary>
    public string StackTrace { get; }

    /// <summary>可选诊断上下文。Optional diagnostic context.</summary>
    public ErrorDiagnosticContext? Context { get; }
}
