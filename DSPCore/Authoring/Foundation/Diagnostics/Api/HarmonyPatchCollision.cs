using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 描述一个 Harmony 目标方法上的跨模组补丁冲突审计结果。
/// Describes a cross-mod patch collision audit result for one Harmony target method.
/// </summary>
internal sealed class HarmonyPatchCollision
{
    internal HarmonyPatchCollision(
        string targetMethod,
        string[] owners,
        bool hasBoolPrefix,
        int transpilerCount,
        bool isOrdered)
    {
        TargetMethod = targetMethod;
        Owners = Array.AsReadOnly(owners);
        HasBoolPrefix = hasBoolPrefix;
        TranspilerCount = transpilerCount;
        IsOrdered = isOrdered;
    }

    /// <summary>稳定的目标方法名，包含参数类型列表。Stable target method name including the parameter type list.</summary>
    public string TargetMethod { get; }

    /// <summary>参与冲突的补丁所有者，按序排列。Patch owners involved in the collision, sorted ordinally.</summary>
    public IReadOnlyList<string> Owners { get; }

    /// <summary>目标方法上是否存在返回 bool 的前缀补丁。Whether the target method has a prefix patch returning bool.</summary>
    public bool HasBoolPrefix { get; }

    /// <summary>目标方法上的转译器补丁总数。Total number of transpiler patches on the target method.</summary>
    public int TranspilerCount { get; }

    /// <summary>每一对冲突所有者之间是否存在显式 before/after 顺序边。Whether every conflicting owner pair declares an explicit before/after edge.</summary>
    public bool IsOrdered { get; }
}
