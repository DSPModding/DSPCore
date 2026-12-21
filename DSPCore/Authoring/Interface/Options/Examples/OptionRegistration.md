# Option Registration Example

在绑定模组后，调用 `mod.OptionsSection(...)` 取得设置分区，再使用`Bind*` 方法注册配置项；全部返回可链式配置的 `OptionEntry<T>`。已有整数和枚举配置可单独使用 `BindExisting(rows, ...)`、`BindExisting(mode)` 托管。显示名、提示、排序、条件和设置页可见性通过句柄的 `.DisplayName(...)`、`.Tooltip(...)`、`.Order(...)`、`.EnabledWhen(...)`、`.ShowInSettings()` 等流式方法配置，不需要为普通元数据手造 `OptionUi`；批量场景仍可传入 `OptionUi`。清空界面提示不会显示文件说明。

After binding the mod, call `mod.OptionsSection(...)` to get a settings section and use the `Bind*` methods to register options; every method returns a fluent `OptionEntry<T>`. Existing integer and enum entries can be hosted separately with `BindExisting(rows, ...)` and `BindExisting(mode)`. Configure display names, tooltips, ordering, conditions, and settings-page visibility through handle methods such as `.DisplayName(...)`, `.Tooltip(...)`, `.Order(...)`, `.EnabledWhen(...)`, and `.ShowInSettings()`; ordinary metadata no longer requires hand-building `OptionUi`, while `OptionUi` remains available for batch scenarios. Clearing the UI tooltip leaves the file comment private.

`section.ShowInSettings()` opts every option bound through that section into the vanilla Mod Settings tab; `OptionEntry<T>.ShowInSettings()` opts in a single handle, and `OptionUi.ShowInSettings = true` does the same through metadata. `OptionEntry<T>` converts implicitly to its typed value, so simple settings can stay concise while reactive code keeps the handle.

Use `Options.ExportValues()` / `Options.ImportValues(...)` when another system wants structured snapshots. Use `Options.ExportText()` / `Options.ImportText(...)` when the snapshot needs to be copied, stored, or sent as text. The text format is machine-readable and should be round-tripped through DSPCore instead of parsed by mods.

Call `Options.OpenWindow()` only from a button, key bind, or custom UI callback after `UIRoot` is initialized. Early plugin startup is too soon for Unity UI creation. The call opens the vanilla option window and selects DSPCore's page; DSPCore does not create a separate settings window.

保存 `Register` 返回的订阅，卸载时调用 `Dispose()`。`settings.AddButton("copy-rows", "Example.CopyRows", ...)` 在点击时复制已生效的行数。按钮直接可见，点击不会应用其他编辑，导入导出时也不会调用按钮。

Keep the subscription returned by `Register` and call `Dispose()` on unload. `settings.AddButton("copy-rows", "Example.CopyRows", ...)` copies the applied row count on click. The button is visible immediately. Clicking it leaves other edits pending. Imports and exports never run the action.
