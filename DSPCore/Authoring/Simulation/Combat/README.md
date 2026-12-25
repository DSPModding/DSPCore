# 战斗回调

战斗回调可能在模拟工作线程并发执行。共享状态需要同步，界面操作请留到主线程。

用 `var hooks = mod.RegisterCombatHooks(h => h.BeforeZeroHp = Record)` 监听原版战斗流程。DSPCore 在第一次登记有效回调时安装共用补丁。回调归属由绑定的 `mod` 确定。登记全空回调组会移除该模组的旧回调，不触发补丁安装。[计数示例](Examples/CombatEvents.md)

| 回调 | 进入的原版方法 |
| --- | --- |
| BeforeDamage | SkillSystem.DamageObject |
| BeforeLocalDamage、BeforeRemoteDamage | DamageGroundObjectByLocalCaster、DamageGroundObjectByRemoteCaster |
| BeforeZeroHp | CombatStat.HandleZeroHp |
| BeforeLoadAmmo | TurretComponent.LoadAmmo |

在主线程登记，卸载时调用 `hooks.Dispose()`。旧句柄不会移除替换后的回调。同一 GUID 再登记会原位替换整组回调。单机及主机按登记顺序在游戏调用线程执行，客户端沿用原版。参数按引用传递，返回 true 继续，返回 false 跳过后续回调和原方法。异常按模组记录并继续，已写入的字段保留。通用伤害可能继续进入地面入口，同一效果只在一个阶段结算。模组自行同步新增状态。
