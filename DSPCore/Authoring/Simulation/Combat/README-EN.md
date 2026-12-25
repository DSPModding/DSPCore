# Combat hooks

Combat callbacks can run on simulation workers. Synchronize shared state and defer UI work to the main thread.

Use `var hooks = mod.RegisterCombatHooks(h => h.BeforeZeroHp = Record)` to observe vanilla combat. DSPCore installs shared patches on the first nonempty registration. The bound `mod` supplies the callback owner. An empty group removes that mod’s previous callbacks without installing patches. See the [counter example](Examples/CombatEvents.md).

| Callback | Vanilla entry |
| --- | --- |
| BeforeDamage | SkillSystem.DamageObject |
| BeforeLocalDamage, BeforeRemoteDamage | DamageGroundObjectByLocalCaster, DamageGroundObjectByRemoteCaster |
| BeforeZeroHp | CombatStat.HandleZeroHp |
| BeforeLoadAmmo | TurretComponent.LoadAmmo |

Register and dispose the handle on the main thread. Calling `hooks.Dispose()` leaves newer registrations intact. Registering the same GUID replaces its entire group in place. Single-player and host callbacks run in order on the calling game thread. Clients keep vanilla behavior. Changes to ref arguments carry forward. Return true to continue or false to skip subsequent callbacks and the original method. Exceptions are reported by owner and dispatch continues without rollback. General damage can enter a ground method, so apply each modifier at one stage only. Mods synchronize their own extra state.
