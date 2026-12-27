using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DSPCore;

internal sealed class EmbeddedAudioRuntime
{
    private const string BgmRootPath = "Audios/BGM";
    private const string BgmTemplatePath = "Audios/BGM/universe-1";
    private readonly ResourceSource? source;
    private readonly Assembly? assembly;
    private readonly string resourceName;
    private readonly string[] trackNames;
    private readonly List<AudioSource> sources = new();
    private AssetBundle? bundle;
    private System.IO.Stream? stream;
    private bool loaded;
    private bool overriding;
    private bool restorePending;
    private int lastUpdateFrame;
    private int? automaticFadeFrame;
    private int currentIndex = -1;
    private int previousIndex = -1;
    private float fadeInTime, elapsed, previousVolume, restoreVolume;
    private float fadeOutTime;
    private float restoreFadeTime;
    private float volumeScale = 1f;

    internal EmbeddedAudioRuntime(ResourceSource? source, Assembly? assembly, string resourceName, string[] trackNames)
    {
        this.source = source;
        this.assembly = assembly;
        this.resourceName = resourceName;
        this.trackNames = trackNames;
    }

    internal IReadOnlyList<string> TrackNames => trackNames;

    internal int Count => trackNames.Length;

    internal bool IsLoaded => loaded;

    internal bool IsOverriding => overriding;

    internal int CurrentIndex => currentIndex;

    internal float CurrentTime => GetTime(currentIndex);

    internal float CurrentLength => GetLength(currentIndex);

    internal float VolumeScale
    {
        get => volumeScale;
        set
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "VolumeScale must be a finite non-negative value.");
            }

            volumeScale = value;
        }
    }

    internal bool Load()
    {
        if (loaded)
        {
            return true;
        }

        var parentObject = GameObject.Find(BgmRootPath);
        var templateObject = GameObject.Find(BgmTemplatePath);
        if (parentObject == null || templateObject == null)
        {
            DspCore.Logger?.LogWarning("DSPCore audio bank: vanilla BGM AudioSources were not found under Audios/BGM.");
            return false;
        }

        // Unity can read an AssetBundle stream again while loading individual clips.
        try
        {
            stream = source == null ? assembly!.GetManifestResourceStream(resourceName)
                : source.OpenRead(resourceName);
            if (stream == null || (bundle = AssetBundle.LoadFromStream(stream)) == null)
            {
                DspCore.Logger?.LogWarning($"Cannot load embedded audio bundle {resourceName}.");
                return false;
            }
            foreach (string name in trackNames)
            {
                var clip = bundle.LoadAsset<AudioClip>(name);
                if (clip == null) DspCore.Logger?.LogWarning($"AudioClip {name} missing from {resourceName}.");
                var instance = Object.Instantiate(templateObject, parentObject.transform);
                var source = instance.GetComponent<AudioSource>();
                if (source == null)
                {
                    Object.Destroy(instance);
                    throw new InvalidOperationException("Missing AudioSource on BGM template.");
                }
                sources.Add(source);
                instance.name = name;
                source.playOnAwake = false;
                source.Stop();
                source.loop = false;
                source.volume = 0f;
                source.clip = clip;
            }
            loaded = true;
            return true;
        }
        catch (Exception ex)
        {
            DspCore.Logger?.LogError($"Cannot load audio bank {resourceName}: {ex}");
            return false;
        }
        finally
        {
            if (!loaded) Unload();
        }
    }

    internal void Unload()
    {
        if (overriding) FinishRestore();
        else Reset();
        DestroySources();
        if (bundle != null)
        {
            bundle.Unload(true);
            bundle = null;
        }

        stream?.Dispose();
        stream = null;
        loaded = false;
    }

    internal void Reset()
    {
        StopAllSources();
        currentIndex = -1;
        previousIndex = -1;
        fadeInTime = 0f;
        fadeOutTime = 0f;
        restoreFadeTime = 0f;
        restorePending = false;
        SetOverriding(false);
    }

    internal bool TryIndexOf(string trackName, out int index)
    {
        for (int i = 0; i < trackNames.Length; i++)
        {
            if (string.Equals(trackNames[i], trackName, StringComparison.Ordinal))
            {
                index = i;
                return true;
            }
        }

        index = -1;
        return false;
    }

    internal bool Play(int index, float fade, bool loop, float startTime)
    {
        if (!loaded || index < 0 || index >= sources.Count)
        {
            return false;
        }

        var source = sources[index];
        if (source == null || source.clip == null)
        {
            return false;
        }

        fade = SanitizeSeconds(fade);
        startTime = SanitizeSeconds(startTime);
        if (!overriding) BgmOverrideRuntime.MuteVanilla(1f);
        if (TryGetSource(previousIndex, out var old)) old.Stop();
        if (fade == 0f && TryGetSource(currentIndex, out var playing)) playing.Stop();
        previousIndex = index == currentIndex ? -1 : currentIndex;
        previousVolume = TryGetSource(previousIndex, out var previous) ? previous.volume : 0f;
        elapsed = 0f;
        lastUpdateFrame = Time.frameCount;
        automaticFadeFrame = null;
        fadeOutTime = fadeInTime = fade;
        source.Stop();
        restorePending = false;
        restoreFadeTime = 0f;
        currentIndex = index;
        source.time = startTime < source.clip.length ? startTime : 0f;
        source.loop = loop;
        source.volume = fade > 0f ? 0f : TargetVolume();
        source.Play();
        SetOverriding(true);
        return true;
    }

    internal bool PlayEffect(string name, AudioSource source, float volume)
    {
        if (source == null || !TryIndexOf(name, out var index) || !TryGetSource(index, out var track) || track.clip == null) return false;
        if (float.IsNaN(volume))
        {
            volume = 0f;
        }

        source.PlayOneShot(track.clip, Mathf.Clamp01(volume));
        return true;
    }

    internal void SetLoop(bool loop)
    {
        if (TryGetSource(currentIndex, out var source))
        {
            source.loop = loop;
        }
    }

    internal float GetTime(int index) => TryGetSource(index, out var source) ? source.time : 0f;

    internal float GetLength(int index)
    {
        if (!TryGetSource(index, out var source) || source.clip == null)
        {
            return 0f;
        }

        return source.clip.length;
    }

    // The plugin may run before the author in a given Unity frame. Only a complete missed frame counts.
    internal void RecoverIfUnattended()
    {
        var frame = Time.frameCount;
        if (!overriding || unchecked((uint)(frame - lastUpdateFrame)) <= 1 || automaticFadeFrame == frame) return;
        if (!restorePending)
        {
            FinishRestore();
            return;
        }

        automaticFadeFrame = frame;
        AdvancePlayback();
    }

    internal void Update()
    {
        if (!overriding) return;
        lastUpdateFrame = Time.frameCount;
        if (automaticFadeFrame != lastUpdateFrame) AdvancePlayback();
    }

    private void AdvancePlayback()
    {
        elapsed += Time.unscaledDeltaTime;
        if (TryGetSource(previousIndex, out var previous))
        {
            if (elapsed >= fadeOutTime)
            {
                previous.Stop();
                previousIndex = -1;
            }
            else previous.volume = previousVolume * (1f - elapsed / fadeOutTime);
        }
        if (!TryGetSource(currentIndex, out var current) || current.clip == null || !current.isPlaying)
        {
            FinishRestore();
            return;
        }
        if (restorePending)
        {
            if (elapsed >= restoreFadeTime) FinishRestore();
            else current.volume = restoreVolume * (1f - elapsed / restoreFadeTime);
            return;
        }
        current.volume = TargetVolume() * (elapsed >= fadeInTime ? 1f : elapsed / fadeInTime);
    }

    internal void RestoreVanilla(float fade)
    {
        if (!overriding)
        {
            return;
        }

        fade = SanitizeSeconds(fade);
        if (fade <= 0f)
        {
            FinishRestore();
            return;
        }

        if (restorePending) return;
        restoreVolume = TryGetSource(currentIndex, out var current) ? current.volume : 0f;
        previousVolume = TryGetSource(previousIndex, out var previous) ? previous.volume : 0f;
        elapsed = 0f;
        restorePending = true;
        restoreFadeTime = fade;
        fadeInTime = 0f;
        fadeOutTime = fade;
    }

    private float TargetVolume()
    {
        var volume = VFAudio.audioVolume * VFAudio.musicVolume * volumeScale;
        return float.IsNaN(volume) || float.IsInfinity(volume) || volume < 0f ? 0f : volume;
    }

    private static float SanitizeSeconds(float seconds) =>
        float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f ? 0f : seconds;

    private void FinishRestore()
    {
        Reset();
        BgmOverrideRuntime.RestoreVanilla();
    }

    private void SetOverriding(bool active)
    {
        if (overriding == active)
        {
            // Repeated Play on the current override retries BGM patch registration after a failed first attempt.
            if (active) BgmOverrideRuntime.SetOverriding(this, true);
            return;
        }

        overriding = active;
        BgmOverrideRuntime.SetOverriding(this, active);
    }

    private bool TryGetSource(int index, out AudioSource source)
    {
        if (index >= 0 && index < sources.Count && sources[index] != null)
        {
            source = sources[index];
            return true;
        }

        source = null!;
        return false;
    }

    private void StopAllSources()
    {
        foreach (var source in sources)
        {
            if (source == null)
            {
                continue;
            }

            source.Stop();
            source.volume = 0f;
            source.loop = false;
        }
    }

    private void DestroySources()
    {
        foreach (var source in sources)
        {
            if (source != null)
            {
                Object.Destroy(source.gameObject);
            }
        }

        sources.Clear();
    }
}
