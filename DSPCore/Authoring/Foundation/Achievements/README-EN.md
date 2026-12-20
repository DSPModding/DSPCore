# Achievement policy

## Vanilla achievements

Local and platform achievements are enabled by default. If a feature bypasses achievement requirements, declare its policy after binding in `Awake` or when the feature changes. DSPCore handles local unlocks, progress and writes to Steam, RAIL and XGP.

```csharp
var mod = DspCore.Bind(this, ModKind.Standard);
mod.SetVanillaAchievementsEnabled(false, "Sandbox mode allows free construction");
```

`false` disables both destinations. Unearned vanilla entries show a dimmed icon and list the reasons and source GUIDs in the description. A blank reason uses a default message. Earned achievements, saved progress and pulls of previously earned platform records remain available. DSPCore continues to suppress vanilla abnormality checks and clear imported abnormality records.

A repeated declaration replaces that mod's reason. `mod.SetVanillaAchievementsEnabled(true)` withdraws only your restriction. The last withdrawal restores access. `DspCore.Achievements.VanillaAchievementBlockReason` lists current restrictions in GUID order and is empty when enabled.

DSPCore identifies vanilla IDs and platform keys from the first nonempty `LDB.achievements` table returned after patch installation. Later additions with distinct IDs and platform keys remain independent. Earlier insertions or reused vanilla keys may be treated as vanilla. Mods with their own achievement systems remain independent.

## Competitive uploads

`mod.BlockCompetitiveUpload()` independently blocks Milky Way and Steam leaderboard uploads. Pass `false` to withdraw your own request. `Achievements.ShouldBlockCompetitiveUpload()` reports the aggregate. The legacy `disableAchievements` argument to `Declare`, `ShouldDisableAchievements()` and `GetDeclarations()` still apply only to competitive uploads.

See the [scenario](Examples/AchievementPolicy.md) and [example](Examples/AchievementPolicyExample.cs).
