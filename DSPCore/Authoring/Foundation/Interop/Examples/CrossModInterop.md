# Cross-Mod Interop Scenario / 跨模组零引用互操作示例

## 适用时机 / When to Use

当两个大型模组需要联动（例如注册外部配方、触发自定义事件或查询扩展数值），但又不希望互相添加 DLL 硬依赖时，使用 `Interop`。

## 关键参数 / Key Parameters

- `commandId` / `topic`：建议使用 `"{ownerModGuid}:{name}"` 格式。
- 负载类型：零引用场景推荐使用基础类型、值元组（如 `(int inputItemId, int outputItemId, float rate)`）或标准集合。

## 常见误用 / Common Mistakes

- 不要在未判断 `TryInvoke` 返回值的情况下假设目标模组一定已安装。
- 在窗口或组件销毁时记得 `Dispose()` 由 `Subscribe` 返回的句柄，避免悬挂订阅。
