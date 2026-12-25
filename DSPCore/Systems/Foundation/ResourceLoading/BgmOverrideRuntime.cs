using System;
using HarmonyLib;

namespace DSPCore;

internal static class BgmOverrideRuntime
{
    private const string PatchId = "dspcore.bgm-override";
    private static EmbeddedAudioRuntime? owner;
    private static BGMController? originalController;
    private static int originalIndex;
    private static readonly AccessTools.FieldRef<BGMController, int> PlaybackIndex = AccessTools.FieldRefAccess<BGMController, int>("playbackIndex");
    private static readonly AccessTools.FieldRef<BGMController, float[]> FadeOutTimes = AccessTools.FieldRefAccess<BGMController, float[]>("fadeOutTimes");
    private static readonly AccessTools.FieldRef<BGMController, float[]> TargetVolumes = AccessTools.FieldRefAccess<BGMController, float[]>("volsTar");
    private static readonly PatchRegistrationGate PatchGate = new();

    internal static bool AnyOverriding => owner != null;

    internal static void Update() => owner?.RecoverIfUnattended();

    internal static void RestoreActive() => owner?.RestoreVanilla(0f);

    internal static void SetOverriding(EmbeddedAudioRuntime runtime, bool active)
    {
        if (active)
        {
            EnsurePatches();
            if (owner == null)
            {
                originalController = BGMController.instance;
                originalIndex = originalController == null ? -1 : PlaybackIndex(originalController);
            }
            else if (owner != runtime) owner.Reset();
            owner = runtime;
        }
        else if (owner == runtime) owner = null;
    }

    private static void EnsurePatches()
    {
        if (!PatchGate.TryBegin())
        {
            return;
        }

        try
        {
            DspCore.Patches.Register(new PatchDescriptor(
                PatchId,
                DSPCorePlugin.PluginGuid,
                ApplyPatches,
                "Suppress vanilla BGM while a mod audio bank overrides it."));
            PatchGate.Complete();
        }
        catch (Exception ex)
        {
            PatchGate.Abort();
            DspCore.Errors.ReportException(DSPCorePlugin.PluginGuid, ex);
            DspCore.Logger?.LogError($"DSPCore BGM override patch registration failed: {ex}");
        }
    }

    internal static void ResetForTests()
    {
        owner = null;
        originalController = null;
        originalIndex = -1;
        PatchGate.ResetForTests();
    }

    private static void ApplyPatches()
    {
        var harmony = new Harmony(DSPCorePlugin.PluginGuid);
        harmony.PatchAll(typeof(BgmProcessFramePatch));
        harmony.PatchAll(typeof(BgmPlaybackPatch));
        harmony.PatchAll(typeof(BgmPassFilterPatch));
    }

    internal static void MuteVanilla(float fadeSeconds)
    {
        var controller = BGMController.instance;
        if (controller == null || controller.musics == null)
        {
            return;
        }

        int index = PlaybackIndex(controller);
        if (!BGMController.HasBGM(index))
        {
            return;
        }

        var fadeOutTimes = FadeOutTimes(controller);
        var targetVolumes = TargetVolumes(controller);
        if (fadeOutTimes == null || targetVolumes == null || index < 0 || index >= fadeOutTimes.Length || index >= targetVolumes.Length)
        {
            return;
        }

        fadeOutTimes[index] = fadeSeconds;
        targetVolumes[index] = 0f;
    }

    internal static void StopVanillaPlayback(int bgmIndex)
    {
        var controller = BGMController.instance;
        if (controller == null || controller.musics == null) return;
        if (!BGMController.HasBGM(bgmIndex))
        {
            bgmIndex = 0;
        }

        if (bgmIndex < 0 || bgmIndex >= controller.musics.Length)
        {
            return;
        }

        var music = controller.musics[bgmIndex];
        if (music != null)
        {
            music.Stop();
        }
    }

    internal static void RestoreVanilla()
    {
        var controller = BGMController.instance;
        var index = controller == originalController ? originalIndex : -1;
        originalController = null;
        originalIndex = -1;
        if (controller == null || controller.musics == null || controller.musics.Length == 0) return;
        if (index < 0 || index >= controller.musics.Length || !BGMController.HasBGM(index)) index = 0;
        BGMController.Playback(index, 1, 1);
    }
}

[HarmonyPatch(typeof(ThreadManager), nameof(ThreadManager.ProcessFrame))]
internal static class BgmProcessFramePatch
{
    [HarmonyPostfix]
    private static void Postfix(long frameCounter)
    {
        if (frameCounter % 5 == 0 && BgmOverrideRuntime.AnyOverriding)
        {
            BgmOverrideRuntime.MuteVanilla(0f);
        }
    }
}

[HarmonyPatch(typeof(BGMController), nameof(BGMController.Playback))]
internal static class BgmPlaybackPatch
{
    [HarmonyPostfix]
    private static void Postfix(int bgmIndex)
    {
        if (BgmOverrideRuntime.AnyOverriding)
        {
            BgmOverrideRuntime.StopVanillaPlayback(bgmIndex);
        }
    }
}

[HarmonyPatch(typeof(BGMController), "UpdateLogic")]
internal static class BgmPassFilterPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        if (BgmOverrideRuntime.AnyOverriding && UIGame.viewMode == EViewMode.Starmap)
        {
            VFListener.SetPassFilter(100);
        }
    }
}
