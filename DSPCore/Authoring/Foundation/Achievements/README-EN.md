# Achievement policy

## Vanilla achievements

Local and platform achievements are enabled by default. If a feature bypasses achievement requirements, declare its policy when binding in `Awake`. DSPCore handles local unlocks, progress and writes to Steam, RAIL and XGP.

```csharp
var mod = DspCore.Bind(this, ModKind.Standard, b => b
    .DisableVanillaAchievements("Sandbox mode allows free construction"));
```

Unearned vanilla entries show a dimmed icon and list the reasons and source GUIDs in the description. A blank reason uses a default message. Earned achievements, saved progress and pulls of previously earned platform records remain available. DSPCore continues to suppress vanilla abnormality checks and clear imported abnormality records.

Use `mod.SetVanillaAchievementsEnabled(enabled, reason)` when the setting changes at runtime. `mod.SetVanillaAchievementsEnabled(true)` withdraws only your restriction. The last withdrawal restores access.

DSPCore identifies vanilla IDs and platform keys from the first nonempty `LDB.achievements` table returned after patch installation. Later additions with distinct IDs and platform keys remain independent. Earlier insertions or reused vanilla keys may be treated as vanilla. Mods with their own achievement systems remain independent.

## Competitive uploads

`DspCore.Bind(this, ModKind.Standard, b => b.BlockCompetitiveUpload())` independently blocks Milky Way and Steam leaderboard uploads. Call `mod.SetCompetitiveUploadBlocked(false)` to withdraw your own request. `Achievements.ShouldBlockCompetitiveUpload()` reports the aggregate. `Achievements.GetDeclarations()` returns each mod’s `ModGuid` and most recent `BlockCompetitiveUpload` value.

See the [scenario](Examples/AchievementPolicy.md) and [example](Examples/AchievementPolicyExample.cs).
