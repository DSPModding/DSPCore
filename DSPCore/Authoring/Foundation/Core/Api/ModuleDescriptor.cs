using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 描述一个 DSPCore 模块。
/// Describes a DSPCore module.
/// </summary>
/// <param name="Id">模块 ID。Module id.</param>
/// <param name="DisplayNameKey">显示名称键。Display name key.</param>
/// <param name="Initialize">初始化回调；为 null 时只声明元数据。Initialization callback; null declares metadata only.</param>
/// <param name="Priority">就绪模块中数值较小的先初始化。Lower values run first among ready modules.</param>
/// <param name="Dependencies">模块依赖 ID；null、空白和自身条目会被忽略。Module dependency ids; null, whitespace, and self entries are ignored.</param>
public sealed record ModuleDescriptor(
    string Id,
    string DisplayNameKey,
    Action? Initialize,
    int Priority = 0,
    IReadOnlyList<string>? Dependencies = null);
