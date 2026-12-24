# Option Registration Example

调用 `mod.OptionsSection(...)` 取得设置分区。所有 `Bind*` 方法都返回 `OptionEntry<T>`，可链式设置 `.DisplayName(...)`、`.Tooltip(...)`、`.Order(...)`、`.EnabledWhen(...)` 等。清空提示后文件说明仍只用于配置文件。

`BindExisting(rows, 1, 6)` 与 `BindExisting(mode)` 复用原配置项，绑定和展示设置不会写值。所有配置项默认隐藏。示例用 `section.ShowInSettings()` 原地开启该分区后续绑定项的显示，也可以在普通分区调用 `entry.ShowInSettings()` 只显示单项。

Use `mod.OptionsSection(...)` to get a section. Each `Bind*` method returns an `OptionEntry<T>` for chaining presentation methods such as `.DisplayName(...)`, `.Tooltip(...)`, `.Order(...)` and `.EnabledWhen(...)`. Clearing a tooltip keeps the file comment private.

`BindExisting(rows, 1, 6)` and `BindExisting(mode)` reuse the original entries. Binding and configuring presentation leave values untouched. All entries start hidden. Call `section.ShowInSettings()` before binding a group through that same section, or call `entry.ShowInSettings()` to show one option. Keep the handle for live reads or convert it implicitly to its current value.

Use `Options.ExportText()` / `Options.ImportText(...)` when the snapshot needs to be copied, stored, or sent as text. The text format is machine-readable and should be round-tripped through DSPCore instead of parsed by mods.

Call `Options.OpenWindow()` only from a button, key bind, or custom UI callback after `UIRoot` is initialized. Early plugin startup is too soon for Unity UI creation. The call opens the vanilla option window and selects DSPCore's page; DSPCore does not create a separate settings window.

保存 `Register` 返回的订阅，卸载时调用 `Dispose()`。`settings.AddButton("copy-rows", "Example.CopyRows", ...)` 在点击时复制已生效的行数。按钮直接可见，点击不会应用其他编辑，导入导出时也不会调用按钮。

Keep the subscription returned by `Register` and call `Dispose()` on unload. `settings.AddButton("copy-rows", "Example.CopyRows", ...)` copies the applied row count on click. The button is visible immediately. Clicking it leaves other edits pending. Imports and exports never run the action.
