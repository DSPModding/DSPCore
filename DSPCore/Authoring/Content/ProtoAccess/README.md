# 原型访问

ProtoAccess 承接“在第二层/第三层获取和修改他人注册数据”的作者能力。

`data.Items`、`data.Recipes`、`data.Techs` 和 `data.Tutorials` 返回快照。每次读取都合并 LDB 和当前及此前阶段已登记的对象，按 ID 升序排列，同一编号只出现一次。集合成员固定，原型对象仍可共享修改。

## 这个模块带来什么便利

- `ProtoPhaseContext` 会暴露当前阶段可见的 Proto 查询入口。
- 常见查询可以直接用 `data.GetItem(...)`、`data.GetRecipe(...)`、`data.GetTech(...)` 和 `data.GetTutorial(...)`。
- 用 `data.CanMutate` 判断阶段，用 `data.GetModel(...)` 和 `data.GetSignal(...)` 查询模型和信号。
- 返回的是当前阶段使用的 Proto 对象引用；在 `ModifyProtos` 和 `FinalizeProtos` 里修改字段，会在 DSPCore 写入 LDB 或重建派生缓存前生效。

## 功能：在 ModifyProtos / FinalizeProtos 中调整数据

```csharp
mod.ModifyProtos(data =>
{
    var page = TabSlot.Vanilla(1);
    data.GetItem(1001).SetGridIndex(page, 1, 5);
    if (data.TryGetRecipe("other.mod:alloy", out var recipe))
        recipe.SetGridIndex(page, 1, 6);
});
```

`Get*` 会优先返回 DSPCore 注册表里当前阶段可见的对象，再回退到当前 LDB 对象。它适合跨模组调整前面阶段已经声明的物品、配方、科技或教程。

## 边界

- `CreateProtos` 阶段仍以声明新 Proto 为主；跨模组修改应放在 `ModifyProtos` 或 `FinalizeProtos`。
- 只有当前 `ModifyProtos` 或 `FinalizeProtos` 回调传入的上下文才返回 `CanMutate == true`。`CreateProtos`、`OnProtosLoaded` 和已过期上下文均返回 false。框架无法拦截直接写入原生字段。
- `Items` / `Recipes` / `Techs` / `Tutorials` 会把当前 LDB 和可见注册项按 ID 合并；重复注册不能替换已有编号。
- 查询原版物品用 `data.GetItem(1001)`，模组物品可传本地稳定键或跨模组限定键。必需引用缺失时，`Get*` 抛出 `InvalidOperationException`。允许缺失时使用 `TryGet*`。

## 示例

- `Examples/ProtoAccess.md`
- `Examples/ProtoAccessExample.cs`
