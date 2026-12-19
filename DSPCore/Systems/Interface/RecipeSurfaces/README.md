# 多产物配方界面适配

`MultiProductRuntime` 让原版装配器窗口、复制器窗口和配方提示条直接显示结果数量大于 2 的配方。模组照常注册 `RecipeProto` 的 `Results` 和 `ResultCounts`，不需要为自己的多产物配方编写 UI 补丁。

运行时只扩展原版界面的产物槽位和容器尺寸，不修改配方数据、生产模拟、存档或网络同步。

## 覆盖的界面

| 界面 | 扩展内容 |
|---|---|
| `UIAssemblerWindow` | 第 3 个及之后的产物图标、数量文本、主进度条、额外产物进度条、物品 Tooltip 和点击取出；按产物数量调整 `productGroup`、`speedGroup` 和 `servingGroup` |
| `UIReplicatorWindow` | 产物树中第 3 个及之后的产物图标、数量文本和 Tooltip；重排前两个产物图标与数量文本，并按产物数量扩展 `treeMainBox` |
| `UIRecipeEntry` | 配方提示条中超过原版 7 个图标上限的产物和原料图标、数量文本以及箭头位置 |

## 调用后 DSPCore 会怎么处理

- 配方结果数量为 1 或 2 时保持原版布局，不创建扩展槽位。
- 结果数量大于 2 时，按需克隆原版槽位模板并填充每个产物的图标、数量、Tooltip 和进度。
- 复制器扩展槽位克隆原版按钮时，若原版数量文本位于按钮模板下，会直接复用克隆按钮内的数量文本，不再在原按钮下重复克隆一份。
- 装配器扩展槽位继承原版进度条比例：主进度取 `time / timeSpend`，额外进度取 `extraTime / extraTimeSpend`，都限制在 0 到 1。
- 装配器扩展槽位只有存在已生产物品时才可点击；点击时先检查手持物品，手持非空会弹出原版“不能手动放入物品”提示并中止。
- 点击取出会调用原版 `Player.TryAddItemToPackage(itemId, count, 0, false, 0, false)`。原版会把背包装不下的部分转入配送栏或手中，返回值只表示背包实际收到的数量，因此槽位库存整叠清零，返回值只用于决定是否调用 `UIItemup.Up`。
- 切换到结果数量为 1 或 2 的配方、清空配方、切换装配器或关闭窗口后，扩展槽位会隐藏，装配器和复制器的容器尺寸及主槽位位置恢复为原版布局。
- 配方提示条图标总数超过原版 7 个上限时，按需复制图标和数量文本模板并扩展数组；回到较小配方时隐藏多余图标。
- 稳态刷新对图标、Tooltip、数量文本、可点击状态和进度值做脏比对，数值未变化时不重新赋值、不生成新字符串、不创建闭包。

## 不负责什么

- 不注册或改写 `RecipeProto`、`RecipeExecuteData` 或建筑配方槽位；多产物配方仍由模组通过 Proto 注册流程提供。
- 不改变装配器或复制器的生产、取出以外的库存结算、存档格式和联机同步。
- 不接管原版 `UIAssemblerWindow`、`UIReplicatorWindow`、`UIRecipeEntry` 之外的第三方自建界面；完全重建的第三方配方窗口需要单独适配。
- 不扩展原版背包、配送栏或手中物品的容量；这些仍由原版 `TryAddItemToPackage` 处理。

## 补丁目标

运行时通过 `MultiProductRuntimePatches` 装配以下 Harmony 后置补丁：

- `UIAssemblerWindow._OnUpdate`、`UIAssemblerWindow._OnDestroy`
- `UIReplicatorWindow.OnSelectedRecipeChange`、`UIReplicatorWindow._OnDestroy`
- `UIRecipeEntry.SetRecipe`

纯布局与取出算法在 `MultiProductLayout` 中，由 `tests/DSPCore.LogicTests/MultiProductTests.cs` 直接验证。
