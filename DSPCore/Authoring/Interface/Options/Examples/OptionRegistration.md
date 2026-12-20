# Option Registration Example

在绑定模组后，新增设置调用 `Register(mod)`。已有整数和枚举配置可单独使用 `BindExisting(mod, rows, mode)`，传入同一模组 Display 分区的原始条目。文件说明与界面提示独立，清空提示不会显示文件说明。

After binding the mod, call `Register(mod)` for new keys. For existing entries in the mod's Display section, call `BindExisting(mod, rows, mode)` with the original integer and enum entries. Clearing the UI tooltip leaves the file comment private.

Use the same method name with `OptionUi` when the row needs a display name, in-page order, or Reset button. Page contexts carry the page id automatically. This keeps simple settings short while avoiding a fall back to low-level `Register(...)` for ordinary presentation and row behavior metadata.

`OptionUi.Order` only changes row order inside the same page. `OptionUi.CanReset` only shows a Reset button that writes the descriptor default value back to the DSPCore BepInEx config file.

Use `Options.ExportValues()` / `Options.ImportValues(...)` when another system wants structured snapshots. Use `Options.ExportText()` / `Options.ImportText(...)` when the snapshot needs to be copied, stored, or sent as text. The text format is machine-readable and should be round-tripped through DSPCore instead of parsed by mods.

Call `Options.OpenWindow()` only from a button, key bind, or custom UI callback after `UIRoot` is initialized. Early plugin startup is too soon for Unity UI creation. The call opens the vanilla option window and selects DSPCore's page; DSPCore does not create a separate settings window.
