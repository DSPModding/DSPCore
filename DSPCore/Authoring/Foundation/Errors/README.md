# 错误诊断

Errors 模块收集结构化错误报告，并增强原版致命错误窗口的复制/关闭能力。它让模组作者把自己的异常按归属记录下来，也让 DSPCore 运行时把捕获到的问题集中留痕。

## 这个模块带来什么便利

- 你可以用统一入口记录异常，不需要每个模块自己维护错误列表。
- 错误报告包含归属模组 GUID、错误类型、消息、堆栈和可选星球/实体上下文，便于后续诊断 UI 或日志工具读取。
- Unity error / exception / assert 日志会被捕获成报告。
- `Errors.BuildDiagnosticText(...)` 会生成可复制诊断文本，包含当前游戏状态、调用方传入的星球/实体上下文、最近错误、文本命中的候选插件、DSPCore 作者声明和 Harmony patch map 概览。
- 原版 fatal window 会增加 Copy（中文界面为“复制”）和 Close（中文界面为“关闭”）按钮；按钮文字按当前界面语言写入，重开窗口时复用已有按钮并刷新文字，不重复克隆、叠加回调或重新订阅 `Localizer`。Copy 会复制增强诊断文本，Close 会关闭窗口。

## 功能：上报模组异常

```csharp
try
{
    DoWork();
}
catch (Exception ex)
{
    Errors.ReportException("com.example.my-mod", ex);
}
```

如果错误发生时已经有明确的星球工厂或实体 ID，可以在上报异常时直接带上上下文：

```csharp
Errors.ReportException(
    "com.example.my-mod",
    ex,
    ErrorDiagnosticContext.ForEntity(factory, entityId, "copy parameter failed"));
```

也可以直接构造 `ErrorReport` 并调用 `Errors.Report(report)`，或使用 `Errors.Report(ownerModGuid, errorType, message, stackTrace, context)` 参数短入口。

## 功能：生成或复制诊断文本

```csharp
string text = Errors.BuildDiagnosticText("current error text");
Errors.CopyDiagnosticText("current error text");
```

诊断文本会包含当前错误文本、当前游戏状态、最近错误报告、命中文本的候选插件、已注册 feature/module/patch 声明，以及 Harmony 已 patch 方法和 owner 概览。候选插件只是基于 GUID / 名称文本命中，不能等同于根因判断。

`Legacy Plugin Takeover` 段会列出每个目标 GUID、BepInEx 是否识别到该插件，以及接管策略的状态。`Disabled` 表示策略关闭，`PluginMissing` 表示策略已启用且目标缺失，`Pending` 表示策略已启用且目标已被识别，等待接管实现。

如果只想在复制诊断文本时附加当前上下文，也可以把上下文传给诊断文本入口：

```csharp
var context = ErrorDiagnosticContext.ForEntity(factory, entityId, "copy parameter failed");
string text = Errors.BuildDiagnosticText(ex.ToString(), context);
Errors.CopyDiagnosticText(ex.ToString(), context);
```

这会把 `PlanetId`、`PlanetName`、`EntityId`、`ProtoId`、`ModelIndex` 和工厂实体游标写进这次复制出来的诊断文本。DSPCore 只记录调用方提供的事实，不自动判断这些对象就是根因。

## 调用后 DSPCore 会怎么处理

- `Report(...)` 会把报告追加到内存列表；参数短入口会先创建 `ErrorReport`。传入 null 报告会抛出 `ArgumentNullException`，不会写入空报告。
- `ReportException(...)` 会用异常类型、消息、堆栈和可选上下文创建 `ErrorReport` 并追加；传入 null 异常会抛出 `ArgumentNullException`。
- `GetReports()` 返回当前报告快照。
- `BuildDiagnosticText(...)` 返回诊断文本；最近错误报告会展示报告自带的上下文；传入 `ErrorDiagnosticContext` 时还会追加本次复制的明确星球/实体上下文；`CopyDiagnosticText(...)` 会同时写入系统剪贴板并返回同一份文本。
- Unity 日志线程收到 error / exception / assert 时，DSPCore 会以 `UnityLog` 归属记录报告。
- `UIFatalErrorTip` 显示错误或 assertion failed 时，DSPCore 会记录 `DSPCore.FatalWindow` 报告，并确保窗口有 Copy / Close 按钮；按钮从原版 Reset 按钮克隆后清空旧监听、`UIButton` 事件、`eventReceiver`、`data` 和 `Localizer`，再绑定各自的 Copy / Close 回调（原版 Reset 回调本身为空，副本不继承它）。按钮文字按 `Localization.isZHCN` 选择中文或英文；重开窗口时复用已有按钮、刷新文字并重新清理，不会重复创建、叠加回调或重新订阅 `Localizer`。Copy 使用 `BuildDiagnosticText(...)` 生成增强文本。

## 这个模块不负责什么

- 不自动判断“哪个模组是根因”；候选插件只表示错误文本命中了插件 GUID 或名称。
- 不扫描全图寻找可疑实体、星球或工厂；实体上下文必须由调用方明确传入。
- 不自动上传日志或发送外部网络请求。
- 不替你的业务逻辑恢复状态；它只记录错误并改善玩家复制错误的流程。

## 示例

见 `Examples/ErrorDiagnosticsExample.cs`。
