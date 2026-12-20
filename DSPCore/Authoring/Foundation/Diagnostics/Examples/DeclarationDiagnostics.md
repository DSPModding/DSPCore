# Declaration Diagnostics Example

在绑定后调用 `mod.Warn(...)` 或 `mod.Error(...)`，用稳定代码和具体对象标记本模组的声明问题。用 `mod.RegisterProfilerEntry` 注册 CPU 采样项，父项先于子项登记，计时范围结束时释放 `Sample()` 返回的句柄。

Use this when a mod has author-side invariants that DSPCore cannot infer from shared registries.

DSPCore runs built-in checks during startup for registered proto IDs, GridIndex reuse, missing custom tabs, tab icons, option pages, and basic localization language pairs. Use `mod.Warn(...)` or `mod.Error(...)` for mod-specific rules such as unreachable recipes, missing machine unlocks, unsupported config combinations, or required third-party adapter state.

Use stable `code` values. Logs and copied diagnostic text should be searchable by both the code and the concrete subject. `subject` should name the object that needs attention, such as `item=9554`, `recipe=9554`, `tab=com.example.machines`, or `option=Example/Enabled`.

Diagnostics do not stop loading. They are intended to make support reports and author testing faster. Use a runtime guard or a conditional patch declaration when a feature must actually be disabled.
