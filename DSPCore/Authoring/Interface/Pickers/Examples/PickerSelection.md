# PickerSelection

本场景用于在模组自己的窗口里点击按钮后选择物品、配方或信号，并让选择器跟随窗口生命周期。

## 适用时机

- 你的按钮已经持有 `ModContext`，希望一次写完锚定、初始分页、过滤和回调。
- 你需要选择器跟随父窗口关闭或切页自动结束，而不是留下悬挂弹窗。

## 关键参数

- `Anchor(button)`：定位弹窗并识别归属窗口的控件。
- `Position(position)` 固定位置并保留锚点的归属检查。
- `ShowLocked()` 允许显示未解锁的物品或配方。
- `InitialTab(tabId)`：打开时的初始分页，取自已注册分页 ID。
- `Filter(pred)`：候选过滤谓词，网格刷新和结果兜底都会使用。
- `OnSelected(cb)`：选择回调，取消、关闭或异常时收到 `null`。

## 运行时前提

在主线程 UI 回调中调用。字符串分页名优先查本模组注册表，查不到时尝试全局唯一匹配，再回退到默认页。数字只接受原版页 1 和 2。已有同类选择器打开时，新请求收到空结果。物品示例显式允许拖动和显示未解锁项，仍按 ID 过滤。保存返回的句柄，在取消按钮中调用 `handle.Cancel()`。

Call from a UI callback. The item example opens a registered tab, allows dragging and includes locked items while keeping its ID filter. Store the returned handle and call `handle.Cancel()` from a cancel button. A busy picker returns null to the new caller. The recipe example uses vanilla page 2 with default unlock rules. The signal example returns an encoded integer ID and ignores cancellation.

## 常见误用

- 不要把 `InitialTab` 当作分页注册入口；它只解析已注册槽位。
- 不要假设回调一定收到非空对象。
- 不要在父窗口已销毁后继续复用同一个 `PickerSelection` 实例；每次点击重新调用 `PickItem()`、`PickRecipe()` 或 `PickSignal()`。

代码示例见 `PickerSelectionExample.cs`。
