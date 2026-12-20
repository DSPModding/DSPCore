# Interop（跨模组互操作与事件总线）

`Interop` 为戴森球计划中的大型模组提供**无需互相引用 DLL** 的安全交互能力，包括服务发布与发现、命名命令（RPC）以及主题事件总线。

## 解决什么问题

- **消除脆弱反射代码**：大型模组联动时不再需要手写 `AccessTools.TypeByName` + `MethodInfo.Invoke` 去硬碰对方内部类。
- **避免硬 DLL 版本锁死**：A 模组与 B 模组不需要互相添加 `.dll` 硬引用，只要约定命令 ID、事件主题名以及基础类型/元组负载即可交互。
- **单点异常隔离**：某个事件订阅者抛异常时，DSPCore 会捕获并写入 `Errors` 诊断报告，不会中断发布者或其他健康订阅者的执行。

`TryInvoke` 在执行前核对命令声明的返回类型。无返回值重载只能调用 `Action`；有返回值时，调用方指定的类型必须能接收声明的结果。签名不匹配时返回 `false`，不会执行命令。

## 公开 API

### 1. 命名命令（零 DLL 引用 RPC）

- `Interop.RegisterCommand<TArg, TResult>(commandId, ownerModGuid, handler, description)`：注册带参数与返回值的命令。
- `Interop.RegisterCommand<TArg>(commandId, ownerModGuid, handler, description)`：注册带参数无返回值的命令。
- `Interop.RegisterCommand(commandId, ownerModGuid, handler, description)`：注册无参数命令。
- `Interop.HasCommand(commandId)`：查询命令是否存在。
- `Interop.TryInvoke<TArg, TResult>(commandId, arg, out result)` / `TryInvoke<TArg>(...)` / `TryInvoke(...)`：安全调用命令；目标模组未安装或签名不匹配时返回 `false`，不抛异常。

通过 `ModContext`（`var mod = DspCore.Bind(this, ModKind.Standard);`）可直接调用 `mod.RegisterCommand(...)`，无需重复传 `ownerModGuid`。

### 2. 主题事件总线（Pub / Sub）

- `Interop.Subscribe<TPayload>(topic, ownerModGuid, handler)` / `Subscribe(topic, ownerModGuid, handler)`：订阅事件并返回 `IDisposable` 取消订阅句柄。
- `Interop.Publish<TPayload>(topic, payload)` / `Publish(topic)`：发布事件并返回成功送达的订阅者数量。

### 3. 服务发布与发现（共享契约场景）

- `Interop.PublishService<TService>(ownerModGuid, service, serviceId)`：发布接口或共享服务实例。
- `Interop.TryGetService<TService>(out service, serviceId)`：按类型或可选 `serviceId` 检索服务。

## 默认值、冲突与边界

- **推荐命名规范**：`commandId` 与 `topic` 建议使用 `"{modGuid}:{action}"` 格式，避免不同模组重名。
- **重复注册行为**：同一个 `commandId` 或 `serviceId` 重复注册时会覆盖旧条目；同一 `topic` 支持多个独立订阅者按注册顺序接收。
- `Publish` 按发布时的订阅快照分发。重复订阅同一回调时，每个句柄只取消自己的那一次订阅，重复释放同一句柄安全。
- `TryInvoke<TArg, TResult>` 遇到无返回值的命令会直接返回 `false`，跳过命令执行。服务和命令可在 `Errors.BuildDiagnosticText(...)` 的 `Interop` 段查看。
- **不支持边界**：不自动跨网络同步（联机同步请使用 `Multiplayer`），也不负责把不兼容的私有自定义类自动做结构映射；零引用场景请使用基础类型、`ValueTuple` 或 `IDictionary<string, object>` 作为负载。

## 示例

- [CrossModInterop.md](Examples/CrossModInterop.md)
- [CrossModInteropExample.cs](Examples/CrossModInteropExample.cs)
