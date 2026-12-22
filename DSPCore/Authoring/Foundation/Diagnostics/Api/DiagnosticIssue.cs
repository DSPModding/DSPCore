namespace DSPCore;

/// <summary>
/// 描述一个作者声明诊断项。
/// Describes an author declaration diagnostic issue.
/// </summary>
internal sealed record DiagnosticIssue
{
    internal DiagnosticIssue(DiagnosticSeverity Severity,
        string OwnerModGuid,
        string Code,
        string Message,
        string? Subject = null)
    {
        this.Severity = Severity;
        this.OwnerModGuid = OwnerModGuid;
        this.Code = Code;
        this.Message = Message;
        this.Subject = Subject;
    }

    /// <summary>严重级别。Severity.</summary>
    public DiagnosticSeverity Severity { get; }

    /// <summary>所属模组 GUID。Owner mod GUID.</summary>
    public string OwnerModGuid { get; }

    /// <summary>稳定诊断代码。Stable diagnostic code.</summary>
    public string Code { get; }

    /// <summary>诊断消息。Diagnostic message.</summary>
    public string Message { get; }

    /// <summary>相关声明对象。Related declaration subject.</summary>
    public string? Subject { get; }
}
