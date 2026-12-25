# 每局计数与跨档统计 / Per-world and cross-save counters

调用 [SaveHandlerExample](SaveHandlerExample.cs) 的 Register 一次。Counter 随存档恢复，缺块时归零。示例还会在本档缺块时尝试读取旧 DSPModSave 中的整数。TotalRuns 在登记时由示例主动读取，仅在调用 RecordRun 时增加并写入独立文件。

Call Register once. Counter follows the world and starts at zero when no data exists. The example also accepts a legacy DSPModSave integer when the native block is missing. It explicitly loads TotalRuns during registration and writes it only when RecordRun increments it.
