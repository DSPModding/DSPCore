# ProtoPhases

本场景用于注册 DSPCore 的四个原型数据阶段的回调，并在回调内添加或调整 Proto。

## 适用时机

- 模组需要添加或调整 `ItemProto`、`RecipeProto`、`TechProto`、`TutorialProto` 等数据。
- 物品、配方、科技或指引之间存在依赖顺序，需要像 Factorio 一样区分基础声明、依赖更新和最终修正。
- 作者希望把“这个阶段要做什么”集中写在阶段回调里，而不是给每个 Proto 单独手填 phase。

## 关键参数

- `mod`：首次绑定返回的 `ModContext`，阶段回调和声明沿用其归属。
- `.After("other.mod")` 与 `.Before("last.mod")` 分别指定同阶段中要排在其后或其前的模组 GUID，重复调用可追加。
- `configure`：阶段回调，DSPCore 在对应阶段执行并传入 `ProtoPhaseContext`。
- `.Priority(10)`：同一阶段内的执行顺序，数值越小越早；相同 priority 保持注册顺序。
- `ProtoPhaseContext`：当前阶段上下文，提供 `RegisterItem`、`RegisterRecipe`、`RegisterTech` 和 `RegisterTutorial`；类型化注册会返回原 proto，便于链式继续配置。
- `.Purpose("调整配方")` 和 `purpose` 分别说明回调或原型的登记用途。

## 运行时前提

启动时登记所需的回调。在 `CreateProtos` 中一起声明物品、配方和指引，在 `ModifyProtos` 或 `FinalizeProtos` 中调整已初始化的配方，在 `OnProtosLoaded` 中只读查询最终类别。

Declare prepared items, recipes and tutorials together in `CreateProtos`. Edit initialized recipes in `ModifyProtos` or `FinalizeProtos` and read final categories in `OnProtosLoaded`.

建造栏、图标、本地化和游戏枚举扩展属于独立作者能力，应由 Proto 工作流在合适位置调用。

## 常见误用

- 不要把所有更新都塞进 `FinalizeProtos`。
- 不要在已经进入某个阶段后再注册同阶段回调；阶段回调应在启动阶段声明完毕。
- 不要在 ProtoRegistration 中承担 BuildBar 或 Icons 的职责。

代码示例见 `ProtoPhasesExample.cs`。
