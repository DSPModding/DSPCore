using System.Runtime.CompilerServices;
using HarmonyLib;
using ABN;

namespace DSPCore;

internal static class AchievementRuntime
{
    private static volatile VanillaAchievementIndex? vanilla;

    internal static void Capture(AchievementProtoSet set)
    {
        if (vanilla != null || set?.dataArray == null || set.dataArray.Length == 0) return;
        var index = new VanillaAchievementIndex();
        foreach (var proto in set.dataArray)
        {
            if (proto != null) index.Add(proto.ID, proto.PlatformSID, proto.SteamStatSID, proto.XGPSID);
        }
        if (index.Count != 0) vanilla = index;
    }

    internal static VanillaAchievementIndex? Vanilla
    {
        get
        {
            if (vanilla == null) _ = LDB.achievements;
            return vanilla;
        }
    }

    public static bool AllowAbnormalityCheck()
    {
        return !DspCore.Achievements.ShouldBlockAbnormalityChecks();
    }

    public static bool AllowLeaderboardUpload()
    {
        return !DspCore.Achievements.ShouldBlockLeaderboardUpload();
    }

    public static void ClearAbnormalityRuntimeData(ref AbnormalityRuntimeData data)
    {
        if (!DspCore.Achievements.ShouldBlockAbnormalityChecks())
        {
            return;
        }

        data.triggerTime = 0L;
        data.protoId = 0;
        data.evidences = System.Array.Empty<long>();
    }
}

internal static class AchievementRuntimePatches
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(GameAbnormalityData_0925), nameof(GameAbnormalityData_0925.NotifyOnAbnormalityChecked))]
    [HarmonyPatch(typeof(GameAbnormalityData_0925), nameof(GameAbnormalityData_0925.TriggerAbnormality))]
    [HarmonyPatch(typeof(AbnormalityLogic), nameof(AbnormalityLogic.GameTick))]
    private static bool AbnormalityCheck()
    {
        return AchievementRuntime.AllowAbnormalityCheck();
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(AbnormalityLogic), nameof(AbnormalityLogic.InitDeterminators))]
    private static bool InitializeDeterminators(ref System.Collections.Generic.Dictionary<int, AbnormalityDeterminator> ___determinators)
    {
        if (AchievementRuntime.AllowAbnormalityCheck()) return true;
        // 原版 GameTick 直接枚举该字段，重复初始化时保留其他模组已登记的对象。
        ___determinators ??= new();
        return false;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIAbnormalityTip), "_OnInit")]
    private static void SuppressAbnormalityTip(UIAbnormalityTip __instance, ref bool ___isWarned, ref bool ___willClose, ref float ___closeDelayTime)
    {
        if (AchievementRuntime.AllowAbnormalityCheck())
        {
            return;
        }

        ___isWarned = true;
        ___willClose = true;
        __instance.mainTweener?.Play1To0Continuing();
        ___closeDelayTime = 3f;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(AbnormalityRuntimeData), nameof(AbnormalityRuntimeData.Import))]
    private static void AbnormalityRuntimeDataImport(ref AbnormalityRuntimeData __instance)
    {
        AchievementRuntime.ClearAbnormalityRuntimeData(ref __instance);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GameAbnormalityData_0925), nameof(GameAbnormalityData_0925.IsAbnormalTriggerred))]
    private static bool IsAbnormalTriggerred(ref bool __result)
    {
        if (AchievementRuntime.AllowAbnormalityCheck())
        {
            return true;
        }

        __result = false;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(MilkyWayWebClient), nameof(MilkyWayWebClient.SendUploadLoginRequest))]
    [HarmonyPatch(typeof(MilkyWayWebClient), nameof(MilkyWayWebClient.SendUploadRecordRequest))]
    [HarmonyPatch(typeof(STEAMX), nameof(STEAMX.UploadScoreToLeaderboard))]
    private static bool MilkyWayUpload()
    {
        return AchievementRuntime.AllowLeaderboardUpload();
    }

    [HarmonyPostfix, HarmonyPriority(Priority.First)]
    [HarmonyPatch(typeof(LDB), nameof(LDB.achievements), MethodType.Getter)]
    private static void CaptureVanillaAchievements(AchievementProtoSet __result) => AchievementRuntime.Capture(__result);

    [HarmonyPrefix]
    [HarmonyPatch(typeof(AchievementSystem), nameof(AchievementSystem.UnlockAchievement))]
    [HarmonyPatch(typeof(AchievementSystem), nameof(AchievementSystem.SetAchievementProgress))]
    private static bool AllowLocalWrite(int __0) =>
        !DspCore.Achievements.ShouldBlockAchievementAccess() || AchievementRuntime.Vanilla?.Contains(__0) != true;

    // Sync writes directly to platform APIs. Keep the pull path and shared manager lifecycle running.
    [HarmonyPrefix]
    [HarmonyPatch(typeof(STEAMX), nameof(STEAMX.UnlockAchievement))]
    [HarmonyPatch(typeof(STEAMX), nameof(STEAMX.SetAchievementProgress))]
    [HarmonyPatch(typeof(SteamAchievementManager), nameof(SteamAchievementManager.UnlockAchievement))]
    [HarmonyPatch(typeof(SteamAchievementManager), nameof(SteamAchievementManager.SetAchievementProgress))]
    [HarmonyPatch(typeof(RAILX), nameof(RAILX.UnlockAchievement))]
    [HarmonyPatch(typeof(RAILX), nameof(RAILX.SetAchievementProgress))]
    [HarmonyPatch(typeof(RailAchievementManager), nameof(RailAchievementManager.UnlockAchievement))]
    [HarmonyPatch(typeof(RailAchievementManager), nameof(RailAchievementManager.SetAchievementProgress))]
    private static bool AllowPlatformWrite(string __0) =>
        !DspCore.Achievements.ShouldBlockPlatformMetadata() || AchievementRuntime.Vanilla?.ContainsPlatform(__0) != true;

    [HarmonyPrefix]
    [HarmonyPatch(typeof(XGPX), nameof(XGPX.AddTask))]
    [HarmonyPatch(typeof(XGPX), nameof(XGPX.UnlockAchievement))]
    [HarmonyPatch(typeof(XGPX), nameof(XGPX.SetAchievementProgress))]
    [HarmonyPatch(typeof(XGPAchievementManager), nameof(XGPAchievementManager.AddTask))]
    [HarmonyPatch(typeof(XGPAchievementManager), nameof(XGPAchievementManager.UnlockAchievementAsync))]
    [HarmonyPatch(typeof(XGPAchievementManager), nameof(XGPAchievementManager.SetAchievementProgress))]
    private static bool AllowXgpWrite(string __0) =>
        !DspCore.Achievements.ShouldBlockPlatformMetadata() || AchievementRuntime.Vanilla?.ContainsXgp(__0) != true;

    private sealed class EntryState
    {
        internal string Reason = string.Empty;
        internal bool Chinese;
    }

    private static readonly ConditionalWeakTable<UIAchievementEntry, EntryState> Entries = new();

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIAchievementEntry), nameof(UIAchievementEntry.Refresh))]
    private static void ShowRestriction(UIAchievementEntry __instance)
    {
        int id = __instance.achievementId;
        bool vanilla = AchievementRuntime.Vanilla?.Contains(id) == true;
        bool unlocked = DSPGame.achievementSystem.IsLocalAchievementUnlocked(id);
        if (!vanilla || unlocked)
        {
            Entries.Remove(__instance);
            return;
        }

        var state = Entries.GetOrCreateValue(__instance);
        state.Reason = DspCore.Achievements.GetDisabledReason(vanilla, unlocked);
        if (state.Reason.Length == 0) return;
        state.Chinese = Localization.isZHCN;

        // Refresh rebuilds the description and alpha values for every branch, including pooled rows.
        var icon = __instance.icon.color;
        icon.a *= 0.5f;
        __instance.icon.color = icon;
        var text = __instance.descText;
        text.text = (state.Chinese ? "原版成就已禁用\n" : "Vanilla achievements disabled\n") + state.Reason;
        var color = text.color;
        color.a = 1f;
        text.color = color;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(UIAchievementEntry), "_OnUpdate")]
    private static void RefreshChangedPolicy(UIAchievementEntry __instance)
    {
        if (__instance.achievementId != 0 && Entries.TryGetValue(__instance, out var state) &&
            (!ReferenceEquals(state.Reason, DspCore.Achievements.VanillaAchievementBlockReason) ||
             state.Reason.Length != 0 && state.Chinese != Localization.isZHCN))
            __instance.Refresh();
    }
}
