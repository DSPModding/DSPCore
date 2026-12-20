# Cross-Mod Interop Scenario / 跨模组零引用互操作示例

## 适用时机 / When to Use

当两个大型模组需要联动（例如注册外部配方、触发自定义事件或查询扩展数值），但又不希望互相添加 DLL 硬依赖时，使用 `Interop`。

## 关键参数 / Key Parameters

- 提供方用 `mod.InteropId("register-recipe")` 和 `mod.InteropId("recipe-added")` 生成命令 ID 和主题。消费方按提供方的完整 ID 调用和订阅，查询自己的物品只写 `quantum-core`。
- 负载类型：零引用场景推荐使用基础类型、值元组（如 `(int inputItemId, int outputItemId, float rate)`）或标准集合。

## 常见误用 / Common Mistakes

- 不要在未判断 `TryInvoke` 返回值的情况下假设目标模组一定已安装。
- 在窗口或组件销毁时记得 `Dispose()` 由 `Subscribe` 返回的句柄，避免悬挂订阅。

The provider uses `mod.InteropId` to qualify local command and topic names. The consumer uses the provider’s full IDs. Keep the handle returned by `mod.Subscribe` and dispose it in `OnDestroy`. A failed `TryInvoke` means the caller cannot rely on the command result.
