# Error Diagnostics Example

在捕获异常后调用 `mod.ReportException(ex)`。已知实体时附上 `ErrorDiagnosticContext.ForEntity(...)`。需要在界面显示报告时调用 `Errors.BuildDiagnosticText(...)`，玩家点击复制时再调用 `Errors.CopyDiagnosticText(...)`。

Use this when your mod catches an exception and wants to include DSPCore's shared diagnostic context in a bug report UI or log file.

`mod.ReportException(...)` records the owned exception. Pass `ErrorDiagnosticContext.ForEntity(...)` when the failing code already knows the planet factory and entity id; the stored report will then keep those facts for later diagnostic text. `Errors.BuildDiagnosticText(...)` returns a copyable snapshot. `Errors.CopyDiagnosticText(...)` writes the same snapshot to the clipboard and returns it.
