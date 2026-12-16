# PickerSelection

本场景用于在模组自己的窗口里点击按钮后选择物品或配方，并让选择器跟随窗口生命周期。

## 适用时机

- 你的按钮已经持有 `ModContext`，希望一次写完锚定、初始分页、过滤和回调。
- 你需要选择器跟随父窗口关闭或切页自动结束，而不是留下悬挂弹窗。

## 关键参数

- `Anchor(button)`：定位弹窗并识别归属窗口的控件。
- `InitialTab(tabId)`：打开时的初始分页，取自已注册分页 ID。
- `Filter(pred)`：候选过滤谓词，网格刷新和结果兜底都会使用。
- `OnSelected(cb)`：选择回调，取消、关闭或异常时收到 `null`。

## 运行时前提

调用发生在主线程 UI 回调中；`InitialTab` 需要对应分页已通过 `Tabs` 或 `ModContext.AddTab` 注册，未注册时按默认分页打开。同类选择器只保留一个会话，后打开的选择器会顶替前一个。

## 常见误用

- 不要把 `InitialTab` 当作分页注册入口；它只解析已注册槽位。
- 不要假设回调一定收到非空对象。
- 不要在父窗口已销毁后继续复用同一个 `PickerSelection` 实例；每次点击重新调用 `PickItem()` 或 `PickRecipe()`。

代码示例见 `PickerSelectionExample.cs`。
