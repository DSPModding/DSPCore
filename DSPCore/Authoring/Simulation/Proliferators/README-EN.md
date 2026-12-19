# Proliferator Modifiers

Use `Proliferators` to change extra products (`ExtraProduct`), production speed (`SpeedUp`), or power usage (`PowerUsage`) at spray levels `0..10`. A content mod can define a high-level curve and research or balance mods can contribute modifiers to it. Assemblers, labs, generators, and vanilla tooltips read the refreshed values through the game's `Cargo` tables.

## Registration and Refresh

In the plugin's `Awake`, use `mod.ProliferatorModifier(...)` for one level or `mod.ProliferatorModifierRange(...)` for an inclusive range. Call `Proliferators.Register(...)` or `RegisterRange(...)` when you have the mod GUID directly. A declaration replaces an earlier one with the same owner GUID and ID.

`SetLevelBase` assigns a base bonus for each matching level and metric. When multiple enabled definitions overlap, the highest priority wins. Ties resolve in ascending ordinal order of the mod GUID and declaration ID. Diagnostics record the winner and the overridden definition. `AddBonus` adds percentage points, where `0.05` adds five points. `Multiply` scales the combined bonus. Declared values must be finite: `SetLevelBase` must be at least 0, `AddBonus` must be at least `-1`, and `Multiply` must not be negative. Invalid declarations are rejected before they can replace an earlier one.

DSPCore refreshes after proto loading and save loading. It evaluates `isEnabled` during refresh. Call `Proliferators.Refresh()` on the main thread when a technology changes the predicate. Every refresh starts from the startup curve. Level 0 represents unsprayed items, so a declaration at that level changes vanilla logic that reads the level 0 entry.

If any of the seven `Cargo` tables is missing or has fewer than 11 levels, DSPCore skips the write. Call `Proliferators.Refresh()` to retry once the tables are complete.

## Aggregation and Precision

Players can select the policy in the DSPCore tab of the vanilla settings window. The choice takes effect immediately.

| Policy | Bonus calculation |
| --- | --- |
| `Additive` (default) | Add every `AddBonus` to the base bonus, then apply every `Multiply`. |
| `MaxOnly` | Use the largest `AddBonus` and the largest `Multiply` in the default formula. |
| `Multiplicative` | Start with `1 + base bonus`, multiply by each `1 + AddBonus`, subtract 1, then apply the multipliers. |

Extra product bonuses are bounded to `0..1` and rounded to steps of `1/40`. `incFastDivisionNumerator` is `40 + steps`, `incTable` is `25 × steps`, and `incTableMilli` is `incTable / 1000`, so fuel division with its fixed denominator of 40 and displayed percentages use the same bonus. Speed and power bonuses are bounded to `0..4` and rounded to thousandths. `accTableMilli` is `accTable / 1000`. `powerTableRatio` is `1 + powerTable / 1000`. Rounding also removes floating-point half-step error so negative bonuses and multipliers snap symmetrically at half-step boundaries.

DSPCore computes all seven numeric tables before writing them into the live `Cargo` arrays. Game ticks continue to read the existing arrays. Before a refresh, `Describe()` marks declared modifiers as pending; after a refresh it shows enabled states and the latest base curve conflicts, and error diagnostics show the same states. Registration, queries, evaluation, and refresh snapshots of the modifier set are lock-protected.

[Five-point spray and research example](Examples/ProliferatorTuning.md)
