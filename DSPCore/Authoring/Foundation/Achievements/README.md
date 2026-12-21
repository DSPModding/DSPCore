# 成就策略

## 原版成就

默认允许本地和平台成就。若某个功能会绕过成就条件，在插件 `Awake` 绑定时声明一次，DSPCore 会统一处理本地解锁、进度和 Steam、RAIL、XGP 写入。

```csharp
var mod = DspCore.Bind(this, ModKind.Standard, b => b
    .DisableVanillaAchievements("沙盒模式允许免费建造"));
```

未取得的原版成就图标变暗，说明区显示禁用原因及来源 GUID。原因留空时显示默认提示。已取得的成就、已有进度及平台已获记录的拉取保留。DSPCore 继续屏蔽原版异常检查并清理导入的异常记录。

运行中开关变化时可用 `mod.SetVanillaAchievementsEnabled(enabled, reason)` 更新策略。`mod.SetVanillaAchievementsEnabled(true)` 只撤销自己的限制，最后一方撤销后恢复。

DSPCore 以挂接后 `LDB.achievements` 首次返回的非空原型表确定原版 ID 和平台标识。此后加入的独立 ID 和独立平台标识不受影响。提前插入该表或复用原版标识的成就可能被视为原版。模组自行维护的成就系统独立运行。

## 竞争性上传

`DspCore.Bind(this, ModKind.Standard, b => b.BlockCompetitiveUpload())` 单独阻止银河系和 Steam 排行榜上传。运行时调用 `mod.SetCompetitiveUploadBlocked(false)` 仅撤销自身请求。`Achievements.ShouldBlockCompetitiveUpload()` 查询汇总结果。`Achievements.GetDeclarations()` 提供每个模组的 `ModGuid` 和最近一次声明的 `BlockCompetitiveUpload` 值。

参见[场景说明](Examples/AchievementPolicy.md)和[代码](Examples/AchievementPolicyExample.cs)。
