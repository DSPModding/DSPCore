# SaveBlocks

本场景用于使用标签化分块格式保存可演进字段，并让字段改名、列表增删和单块损坏不会拖垮整份存档。

## 适用时机

- 模组存档字段未来可能增删或改名。
- 希望旧存档遇到新字段、新版本遇到未知字段时仍能跳过处理。
- 需要在一个具名块内保存列表，并让单个元素损坏只跳过该元素。

## 关键参数

- `SaveField.Read(name, import, aliases...)`：`name` 是当前持久化名称；`aliases` 是载荷相同的历史名称。当前名称优先，别名按声明顺序优先。
- `SaveBlockFormat.ReadBlocks(reader, SaveField...)`：返回 `SaveRecoveryStatus`，取值 `Complete`、`Partial` 或 `Failed`。
- `WriteList(items, (writer, item) => ...)` / `ReadList(...)`：集合数量后跟每个元素的 `Item` 块；`ReadList` 的 `maximumCount` 默认 1000000。
- `writer.WriteBlocks((tag, write), ...)` 和 `reader.ReadBlocks((tag, read), ...)` 用元组声明不需要别名的字段。

## 运行时前提

启动时调用 `SaveBlocksExample.Register(mod)`。示例通过 `mod.Save.Register` 注册写入、读取和重置回调。所有块使用 `Int32 数量 + String tag + Int32 载荷长度 + 载荷字节` 布局，与 FE3.x 字节兼容。可寻址流写入时原位回填长度。

Call `SaveBlocksExample.Register(mod)` at startup. It registers export, import and reset callbacks with `mod.Save.Register`. Tuple writes and `SaveField` reads use the same FE3.x-compatible block layout.

## 行为要点

- 当前名称和别名同时出现时只应用当前名称对应的块；同一标签重复出现只应用一次。
- 字段回调按声明顺序执行，不按文件里的块顺序执行。
- 未知块按自身长度跳过；缺失字段保持调用方当前值。
- 单个字段载荷损坏或回调抛普通异常时只隔离该字段，其他字段继续读取；状态为 `Partial` 或 `Failed`。
- 示例约定负计数表示不兼容的格式，抛 `SaveImportRejectedException` 中止读档。`CoreLoadOrder.Preload` 让这项校验在原版导入前执行，`options.IntoOtherSave` 在拒绝后清理部分状态。
- 列表每个元素有独立长度边界，单个元素失败不影响后续元素；元素数量超过 `maximumCount` 时抛出 `InvalidDataException`。

## 常见误用

- 不要复用同一个名称或别名表示不同语义。
- 不要在 `import` 回调中假设所有旧字段一定存在。
- 不要把别名当作类型迁移工具；载荷类型或布局变化时应使用新名称并由业务决定转换。
- 不要依赖列表元素数量做预分配；读取端会按实际元素逐个恢复。

代码示例见 `SaveBlocksExample.cs`。
