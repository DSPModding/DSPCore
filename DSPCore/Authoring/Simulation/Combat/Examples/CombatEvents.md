# 记录生命值归零事件 / Counting zero-HP events

在插件启动时调用 [Register](CombatEventsExample.cs)，卸载时调用 Unregister。计数器统计游戏进入 HandleZeroHp 的次数。若只统计一种目标，请先筛选 stat。回调可能运行在工作线程，界面刷新请留到主线程。

Call Register at startup and Unregister on unload. This counts entries into HandleZeroHp. Filter stat to narrow the count. Keep UI work on the main thread.
