# 研究结果图文弹窗示例

这个示例展示如何用 `UiResearchResultDialog` 直接复用原版研究结果窗口，弹出模组自己的图文提示。

## 适用场景

- 模组需要弹出一段带标题、结论和图标的提示，例如事件警告、阶段奖励、等级解锁。
- 希望沿用原版研究结果窗口的展开延迟、淡入和关闭交互，而不是另建一个窗口。
- 需要按物品原型显示一排物品图标，或者只显示一张大图。

## 关键点

- `UiResearchResultDialog.Show(heading, conclusion, items, windowTitle)` 显示正文标题、结论和可选物品图标行；`windowTitle` 为空时保留当前窗口标题。
- `UiResearchResultDialog.ShowSprite(windowTitle, sprite, conclusion)` 显示窗口标题、图标区中央的大图和可选结论。
- 文本参数会先按 DSPCore 已注册的本地化查找，找不到时按原样显示；传本地化键或已翻译文本都可以。
- 弹窗关闭后，窗口标题会自动恢复为打开前的原版标题，后续原版科技解锁提示不受影响。
- 返回值表示是否成功显示；游戏界面未就绪时返回 `false`，不会抛异常。

## 常见误用

- 不要为了弹出提示去 patch `UIResearchResultWindow.SetTechId` 或用负数科技 ID 调用 `SetTechId`。
- 不要把弹窗当持久窗口使用；它是原版研究结果窗口，会按原版流程自动淡出关闭。
- 不要依赖弹窗关闭回调；需要在关闭后继续处理时，由模组自己的流程另行触发。
