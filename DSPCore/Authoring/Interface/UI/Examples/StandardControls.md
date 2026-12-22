# 配方预览控件 / Recipe preview controls

[示例](StandardControlsExample.cs)适合在自定义窗口内编辑预览名称和倍率。先注册 `Preview.Name`、`Preview.Apply`、`Preview.Confirm`、`Preview.Saved` 的翻译。原版 UI 和原型加载完成后，在创建窗口内容时调用一次 `Build`，传入物品、配方、独立信号和模组自己的保存回调。

物品槽的 `inc: 24` 表示整组 12 个物品共有 24 点增产。左键确认当前值，右键恢复倍率，Shift 加左键回顶。编辑期间切换语言保留输入。动态增删行后，用最后一行底边加留白更新 `SetContentHeight`。重复打开窗口时复用控件，避免重复订阅。

要记住默认名称，可单独创建设置行。初始化时用 `mod.OptionsSection("Preview").BindString("name", "")` 取得选项，创建设置页时传给 `BuildNameSetting`。输入框左上角为 (8, 5)，行中线为 20。提交编辑或从外部更改选项都会刷新预览。取消编辑不会写回选项。窗口释放或输入框销毁时自动解绑。

另起一行调用 `BuildDisplayRow`。用两个整数选项分别保存模式下标（0 或 1）和倍率（1、2、5、10），登记 `Preview.Single` 与 `Preview.Batch` 翻译。下拉框与滑条共享所在窗口的生命周期。

Use the [example](StandardControlsExample.cs) to edit a preview name and multiplier in a custom window. Register translations for `Preview.Name`, `Preview.Apply`, `Preview.Confirm` and `Preview.Saved`. Once the vanilla UI and protos are ready, call `Build` once when creating the window contents. Pass an item, a recipe, a standalone signal and your mod's save callback.

`inc: 24` represents 24 total spray points across 12 items. Left-click the item to confirm, right-click to reset the multiplier or Shift-click to scroll to the top. Changing the language preserves live edits. After adding or removing rows, pass the last row's bottom edge plus padding to `SetContentHeight`. Reuse controls on reopen to avoid duplicate subscriptions.

To remember a default name, bind `mod.OptionsSection("Preview").BindString("name", "")` at startup. Pass the option to `BuildNameSetting` when creating a separate settings row. The field starts at (8, 5), centered at y = 20. Submissions and external option changes refresh the preview. Cancelling leaves the option untouched. Freeing the window or destroying the field releases the binding.

Call `BuildDisplayRow` in a separate row with integer options for the mode index (0 or 1) and multiplier (1, 2, 5 or 10). Register `Preview.Single` and `Preview.Batch` translations. Both controls release their subscriptions when the window is freed.
