using System;

namespace DSPCore;

/// <summary>
/// 在读档预检或导入回调中抛出此异常，拒绝本次游戏读档而非仅跳过损坏的字段或块。
/// Throw this during preflight or import to reject the game load instead of skipping a damaged field or block.
/// </summary>
public sealed class SaveImportRejectedException : Exception
{
    /// <summary>
    /// 指定拒绝读档的原因。
    /// Specifies why the load was rejected.
    /// </summary>
    public SaveImportRejectedException(string message) : base(message) { }

    /// <summary>
    /// 指定拒绝读档的原因并保留原始异常。
    /// Specifies why the load was rejected and preserves the original exception.
    /// </summary>
    public SaveImportRejectedException(string message, Exception innerException) : base(message, innerException) { }

    // Auto-save property setters and reflected legacy handlers wrap callback exceptions.
    internal static SaveImportRejectedException? Find(Exception? error)
    {
        for (; error != null; error = error.InnerException)
        {
            if (error is SaveImportRejectedException rejection) return rejection;
        }
        return null;
    }
}
