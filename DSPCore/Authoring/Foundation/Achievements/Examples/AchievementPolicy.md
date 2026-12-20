# 免费建造与排行榜 / Free construction and leaderboards

在 `Awake` 调用 `var mod = DspCore.Bind(this, ModKind.Standard);`，将上下文传给 [Apply](AchievementPolicyExample.cs)。开启免费建造时，`Apply(mod, true, false)` 禁用原版成就并保留排行榜上传。关闭免费建造时，`Apply(mod, false, true)` 撤销自身成就限制，单独阻止上传。其他模组的限制仍然有效。只在启动和设置变化时调用。

In `Awake`, bind with `var mod = DspCore.Bind(this, ModKind.Standard);` and pass the context to [Apply](AchievementPolicyExample.cs). `Apply(mod, true, false)` disables vanilla achievements for free construction while allowing leaderboard uploads. `Apply(mod, false, true)` withdraws this mod's achievement restriction and blocks uploads independently. Other mods' restrictions still apply. Call only at startup and when settings change.
