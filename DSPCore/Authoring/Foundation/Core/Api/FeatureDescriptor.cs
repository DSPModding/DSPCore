using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 描述一个 DSPCore 功能块。
/// Describes a DSPCore feature block.
/// </summary>
/// <param name="Id">功能块 ID。Feature block id.</param>
/// <param name="DisplayName">显示名称。Display name.</param>
/// <param name="Priority">初始化优先级，数值越小越早。Initialization priority; lower values run earlier.</param>
/// <param name="Initialize">初始化回调；为 null 时只声明元数据。Initialization callback; null declares metadata only.</param>
/// <param name="Dependencies">依赖的功能块 ID；null、空白和自身条目会被忽略。Dependent feature block ids; null, whitespace, and self entries are ignored.</param>
public sealed record FeatureDescriptor(
    string Id,
    string DisplayName,
    int Priority,
    Action? Initialize,
    IReadOnlyList<string>? Dependencies = null);
