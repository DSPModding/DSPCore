using System;
using System.Collections.Generic;
using System.Reflection;
using DSPCore;
using UnityEngine;

namespace DSPCore.LogicTests;

internal static class AudioBankTests
{
    internal static void Run()
    {
        try
        {
            VolumeScaleValidation();
            PlayFadeSanitization();
            RestoreVanillaSanitizationAndOrdering();
            PlayEffectVolumeSanitization();
            TwoBankOverrideAndRestoreOrdering();
        }
        finally
        {
            ResetAudio();
        }
    }

    private static void VolumeScaleValidation()
    {
        ResetAudio();
        var bank = CreateLoadedBank("a", "b");
        Equal(1f, bank.Bank.VolumeScale, "default volume scale");
        bank.Bank.VolumeScale = 0.5f;
        Equal(0.5f, bank.Bank.VolumeScale, "valid volume scale");
        bank.Bank.VolumeScale = 0f;
        Equal(0f, bank.Bank.VolumeScale, "zero volume scale is allowed");
        bank.Bank.VolumeScale = 2.5f;
        Equal(2.5f, bank.Bank.VolumeScale, "amplifying volume scale is allowed");
        Throws<ArgumentOutOfRangeException>(() => bank.Bank.VolumeScale = -0.01f, "negative volume scale rejected");
        Throws<ArgumentOutOfRangeException>(() => bank.Bank.VolumeScale = float.NaN, "NaN volume scale rejected");
        Throws<ArgumentOutOfRangeException>(() => bank.Bank.VolumeScale = float.PositiveInfinity, "positive infinite volume scale rejected");
        Throws<ArgumentOutOfRangeException>(() => bank.Bank.VolumeScale = float.NegativeInfinity, "negative infinite volume scale rejected");
        Equal(2.5f, bank.Bank.VolumeScale, "rejected volume scale keeps previous value");

        VFAudio.audioVolume = 0.8f;
        VFAudio.musicVolume = 0.5f;
        bank.Bank.VolumeScale = 0.25f;
        True(bank.Bank.Play(0), "play with valid volume scale");
        Near(0.1f, bank.Sources[0].volume, "target volume combines game volumes and scale");
        bank.Bank.Update();
        Near(0.1f, bank.Sources[0].volume, "steady update keeps target volume");
        VFAudio.musicVolume = float.NaN;
        True(bank.Bank.Play(0), "play with NaN game music volume");
        Near(0f, bank.Sources[0].volume, "NaN game music volume does not write NaN target volume");
        bank.Bank.Update();
        True(!float.IsNaN(bank.Sources[0].volume), "NaN game music volume stays finite after update");
    }

    private static void PlayFadeSanitization()
    {
        ResetAudio();
        var bank = CreateLoadedBank("a", "b");
        True(bank.Bank.Play(0), "initial play");
        True(bank.Sources[0].IsPlaying, "initial source playing");
        Near(1f, bank.Sources[0].volume, "initial source at target volume");

        True(bank.Bank.Play(1, fade: float.NaN), "NaN fade play accepted");
        True(!bank.Sources[0].IsPlaying, "NaN fade stops previous source immediately");
        True(bank.Sources[1].IsPlaying, "NaN fade starts new source");
        True(!float.IsNaN(bank.Sources[1].volume), "NaN fade does not write NaN volume");
        Near(1f, bank.Sources[1].volume, "NaN fade starts at target volume");
        bank.Bank.Update();
        True(!float.IsNaN(bank.Sources[0].volume) && !float.IsNaN(bank.Sources[1].volume), "update after NaN fade keeps finite volumes");
        True(!bank.Sources[0].IsPlaying, "previous source stays stopped after update");
        Near(1f, bank.Sources[1].volume, "current source stays at target volume");

        True(bank.Bank.Play(0, fade: float.PositiveInfinity), "infinite fade play accepted");
        True(!bank.Sources[1].IsPlaying, "infinite fade stops previous source immediately");
        Near(1f, bank.Sources[0].volume, "infinite fade starts at target volume");
        bank.Bank.Update();
        Near(1f, bank.Sources[0].volume, "infinite fade stays finite after update");
        True(bank.Bank.IsOverriding, "infinite fade keeps override");

        True(bank.Bank.Play(1, fade: float.NegativeInfinity), "negative infinite fade play accepted");
        Near(1f, bank.Sources[1].volume, "negative infinite fade starts at target volume");
        bank.Bank.Update();
        True(!bank.Sources[0].IsPlaying, "negative infinite fade stops previous source");
        Near(1f, bank.Sources[1].volume, "negative infinite fade stays finite");

        True(bank.Bank.Play(1, fade: 0f, startTime: float.NaN), "NaN start time play");
        Equal(0f, bank.Sources[1].time, "NaN start time resets to zero");
        True(bank.Bank.Play(1, fade: 0f, startTime: float.PositiveInfinity), "infinite start time play");
        Equal(0f, bank.Sources[1].time, "infinite start time resets to zero");
        True(bank.Bank.Play(1, fade: 0f, startTime: 4f), "valid start time play");
        Near(4f, bank.Sources[1].time, "valid start time is kept");

        True(bank.Bank.Play(1, startTime: 10f), "starting at the clip boundary is safe");
        Near(0f, bank.Sources[1].time, "a clip cannot seek past its last sample");
        True(bank.Bank.Play(0, fade: 0f), "reset track for crossfade");
        True(bank.Bank.Play(1, fade: 1f), "positive fade starts crossfade");
        True(bank.Sources[0].IsPlaying, "previous source remains for crossfade");
        True(bank.Sources[1].IsPlaying, "new source starts for crossfade");
        Near(0f, bank.Sources[1].volume, "fade in starts at zero");
        Time.unscaledDeltaTime = 0.5f;
        bank.Bank.Update();
        Near(0.5f, bank.Sources[1].volume, "fade in halfway");
        Near(0.5f, bank.Sources[0].volume, "fade out halfway");
        True(!bank.Bank.Play(-1) && !bank.Bank.Play(2), "invalid requests fail during the transition");
        Equal(1, bank.Bank.CurrentIndex, "failed requests keep the incoming track");
        bank.Bank.Update();
        True(!bank.Sources[0].IsPlaying, "previous source stops when fade completes");
        Near(1f, bank.Sources[1].volume, "new source reaches target volume");
    }

    private static void RestoreVanillaSanitizationAndOrdering()
    {
        ResetAudio();
        var bank = CreateLoadedBank("a", "b");
        True(bank.Bank.Play(0), "play before NaN restore");
        True(bank.Bank.IsOverriding, "overriding before restore");
        bank.Bank.RestoreVanilla(float.NaN);
        True(!bank.Bank.IsOverriding, "NaN restore completes immediately");
        Equal(1, BgmOverrideRuntime.RestoreCalls, "NaN restore calls vanilla restore once");
        True(BgmOverrideRuntime.Owner == null, "NaN restore clears owner");
        Equal(-1, bank.Bank.CurrentIndex, "NaN restore clears current index");
        True(!bank.Sources[0].IsPlaying, "NaN restore stops source");
        Near(0f, bank.Sources[0].volume, "NaN restore zeroes volume");
        Time.unscaledDeltaTime = 1f;
        bank.Bank.Update();
        Equal(1, BgmOverrideRuntime.RestoreCalls, "update after NaN restore does not restore again");
        True(!float.IsNaN(bank.Sources[0].volume), "update after NaN restore keeps finite volume");
        bank.Bank.RestoreVanilla(float.NaN);
        Equal(1, BgmOverrideRuntime.RestoreCalls, "restore when idle is a no-op");

        True(bank.Bank.Play(0), "play before positive infinite restore");
        bank.Bank.RestoreVanilla(float.PositiveInfinity);
        True(!bank.Bank.IsOverriding, "positive infinite restore completes immediately");
        Equal(2, BgmOverrideRuntime.RestoreCalls, "positive infinite restore calls vanilla restore once");
        True(BgmOverrideRuntime.Owner == null, "positive infinite restore clears owner");
        True(bank.Bank.Play(0), "play before negative infinite restore");
        bank.Bank.RestoreVanilla(float.NegativeInfinity);
        True(!bank.Bank.IsOverriding, "negative infinite restore completes immediately");
        Equal(3, BgmOverrideRuntime.RestoreCalls, "negative infinite restore calls vanilla restore once");

        True(bank.Bank.Play(0), "play before fade restore");
        bank.Bank.RestoreVanilla(1f);
        True(bank.Bank.IsOverriding, "fade restore stays overriding while pending");
        Equal(3, BgmOverrideRuntime.RestoreCalls, "fade restore waits for update");
        Time.unscaledDeltaTime = 0.25f;
        bank.Bank.Update();
        Near(0.75f, bank.Sources[0].volume, "fade restore quarter");
        bank.Bank.RestoreVanilla(0f);
        True(!bank.Bank.IsOverriding, "immediate restore while pending completes");
        Equal(4, BgmOverrideRuntime.RestoreCalls, "immediate restore while pending restores once");
        True(BgmOverrideRuntime.Owner == null, "immediate restore while pending clears owner");
        True(!bank.Sources[0].IsPlaying, "immediate restore stops source");

        True(bank.Bank.Play(0), "play before pending NaN restore");
        bank.Bank.RestoreVanilla(1f);
        Time.unscaledDeltaTime = 0.25f;
        bank.Bank.Update();
        bank.Bank.RestoreVanilla(float.NaN);
        True(!bank.Bank.IsOverriding, "NaN restore while pending completes immediately");
        Equal(5, BgmOverrideRuntime.RestoreCalls, "NaN restore while pending restores once");
        True(BgmOverrideRuntime.Owner == null, "NaN restore while pending clears owner");

        var cancelling = CreateLoadedBank("a", "b");
        True(cancelling.Bank.Play(0), "play before pending restore");
        cancelling.Bank.RestoreVanilla(1f);
        Time.unscaledDeltaTime = 0.5f;
        cancelling.Bank.Update();
        Near(0.5f, cancelling.Sources[0].volume, "pending restore halfway");
        True(cancelling.Bank.IsOverriding, "pending restore still overriding");
        True(cancelling.Bank.Play(1, fade: 0f), "play cancels pending restore");
        True(cancelling.Bank.IsOverriding, "play keeps override after cancelling restore");
        Equal(5, BgmOverrideRuntime.RestoreCalls, "play cancels vanilla restore call");
        True(!cancelling.Sources[0].IsPlaying, "cancelled restore stops old track");
        Near(1f, cancelling.Sources[1].volume, "cancelled restore starts new track at target");
        Time.unscaledDeltaTime = 1f;
        cancelling.Bank.Update();
        Equal(5, BgmOverrideRuntime.RestoreCalls, "update after cancelled restore does not restore vanilla");
        Near(1f, cancelling.Sources[1].volume, "update after cancelled restore keeps target volume");
        cancelling.Bank.RestoreVanilla(float.NaN);
        Equal(6, BgmOverrideRuntime.RestoreCalls, "NaN restore after cancellation restores vanilla");

        True(cancelling.Bank.Play(0), "play before reset");
        cancelling.Bank.RestoreVanilla(1f);
        cancelling.Bank.Reset();
        True(!cancelling.Bank.IsOverriding, "reset clears pending restore override");
        Equal(6, BgmOverrideRuntime.RestoreCalls, "reset does not start vanilla playback");
        True(BgmOverrideRuntime.Owner == null, "reset clears owner");
        True(!cancelling.Sources[0].IsPlaying, "reset stops source");
        Time.unscaledDeltaTime = 1f;
        cancelling.Bank.Update();
        Equal(6, BgmOverrideRuntime.RestoreCalls, "update after reset does not restore vanilla");

        var unloading = CreateLoadedBank("a");
        True(unloading.Bank.Play(0), "play before unload");
        unloading.Bank.RestoreVanilla(1f);
        unloading.Bank.Unload();
        True(!unloading.Bank.IsOverriding, "unload clears pending restore override");
        Equal(7, BgmOverrideRuntime.RestoreCalls, "unload finishes pending restore once");
        True(BgmOverrideRuntime.Owner == null, "unload clears owner");
        True(!unloading.Bank.IsLoaded, "unload clears loaded flag");
        True(!unloading.Bank.Play(0), "play after unload fails");
    }

    private static void PlayEffectVolumeSanitization()
    {
        ResetAudio();
        var bank = CreateLoadedBank("unrelated", "sfx");
        var target = new AudioSource();
        True(!bank.Bank.PlayEffect("missing", target), "missing effect name fails");
        True(target.OneShots.Count == 0, "missing effect does not play");
        True(!bank.Bank.PlayEffect("sfx", null!), "null target source fails");
        foreach (var (input, audible) in new[]
                 { (float.NaN, 0f), (float.PositiveInfinity, 1f), (float.NegativeInfinity, 0f), (-1f, 0f), (2f, 1f), (.25f, .25f) })
        {
            int previous = target.OneShots.Count;
            True(bank.Bank.PlayEffect("sfx", target, input), "valid effect dispatch");
            Equal(previous + 1, target.OneShots.Count, "each request produces exactly one effect");
            True(ReferenceEquals(bank.Sources[1].clip, target.OneShots[previous].Clip), "the requested name selects the second clip");
            Equal(audible, target.OneShots[previous].Volume, "effect gain is finite and within the playable range");
        }
        True(!bank.Bank.IsOverriding, "effect does not override BGM");
        Equal(0, BgmOverrideRuntime.MuteCalls, "effect does not mute vanilla BGM");
        Equal(0, BgmOverrideRuntime.RestoreCalls, "effect does not restore vanilla BGM");
        True(BgmOverrideRuntime.Owner == null, "effect does not take BGM ownership");
    }

    private static void TwoBankOverrideAndRestoreOrdering()
    {
        ResetAudio();
        var first = CreateLoadedBank("a0");
        var second = CreateLoadedBank("b0");
        True(first.Bank.Play(0), "mod A starts playback");
        Equal(1, BgmOverrideRuntime.MuteCalls, "mod A mutes vanilla once");
        True(BgmOverrideRuntime.Owner == Runtime(first.Bank), "mod A owns BGM");
        True(first.Bank.IsOverriding, "mod A overriding");

        True(!second.Bank.Play(1), "an unavailable track cannot take ownership");
        var effects = new AudioSource();
        True(second.Bank.PlayEffect("b0", effects, .4f), "a peer can play effects during another bank's music");
        Equal(1, effects.OneShots.Count, "one effect dispatched");
        True(first.Sources[0].IsPlaying && BgmOverrideRuntime.Owner == Runtime(first.Bank), "music survives the failed request and effect");
        Equal(1, BgmOverrideRuntime.MuteCalls, "neither request mutes vanilla again");
        True(second.Bank.Play(0), "mod B starts playback");
        Equal(2, BgmOverrideRuntime.MuteCalls, "mod B mutes vanilla once");
        True(BgmOverrideRuntime.Owner == Runtime(second.Bank), "mod B owns BGM");
        True(second.Bank.IsOverriding, "mod B overriding");
        True(!first.Bank.IsOverriding, "mod A no longer overriding after B takeover");
        Equal(-1, first.Bank.CurrentIndex, "mod A reset by B takeover");
        True(!first.Sources[0].IsPlaying, "mod A source stopped by B takeover");
        Near(0f, first.Sources[0].volume, "mod A source volume zeroed by B takeover");
        Equal(0, BgmOverrideRuntime.RestoreCalls, "B takeover does not restore vanilla");
        True(second.Sources[0].IsPlaying, "mod B source playing");

        first.Bank.RestoreVanilla(float.NaN);
        Equal(0, BgmOverrideRuntime.RestoreCalls, "inactive mod A restore is ignored");
        True(BgmOverrideRuntime.Owner == Runtime(second.Bank), "inactive mod A restore keeps B owner");
        True(second.Sources[0].IsPlaying, "inactive mod A restore keeps B playing");

        first.Bank.Unload();
        Equal(0, BgmOverrideRuntime.RestoreCalls, "unloading inactive mod A does not restore vanilla");
        True(BgmOverrideRuntime.Owner == Runtime(second.Bank), "unloading inactive mod A keeps B owner");
        True(second.Bank.IsOverriding, "unloading inactive mod A keeps B overriding");
        True(second.Sources[0].IsPlaying, "unloading inactive mod A keeps B source playing");

        second.Bank.RestoreVanilla(float.NaN);
        Equal(1, BgmOverrideRuntime.RestoreCalls, "mod B NaN restore restores vanilla once");
        True(BgmOverrideRuntime.Owner == null, "mod B restore clears BGM owner");
        True(!second.Bank.IsOverriding, "mod B no longer overriding after restore");

        ResetAudio();
        var replacing = CreateLoadedBank("a0", "a1");
        var pending = CreateLoadedBank("b0");
        True(pending.Bank.Play(0), "mod B starts playback before pending restore");
        pending.Bank.RestoreVanilla(1f);
        Time.unscaledDeltaTime = 0.25f;
        pending.Bank.Update();
        Near(0.75f, pending.Sources[0].volume, "mod B restore one quarter complete");
        Equal(1, BgmOverrideRuntime.MuteCalls, "mod B muted vanilla once");

        True(replacing.Bank.Play(0, fade: 0f), "mod A takes over while mod B restore pending");
        Equal(2, BgmOverrideRuntime.MuteCalls, "mod A mutes vanilla once on takeover");
        Equal(0, BgmOverrideRuntime.RestoreCalls, "mod A takeover cancels mod B vanilla restore");
        True(BgmOverrideRuntime.Owner == Runtime(replacing.Bank), "mod A owns BGM after cancelling B restore");
        True(!pending.Bank.IsOverriding, "mod B cleared by mod A takeover");
        Equal(-1, pending.Bank.CurrentIndex, "mod B reset by mod A takeover");
        True(!pending.Sources[0].IsPlaying, "mod B source stopped by mod A takeover");
        True(replacing.Sources[0].IsPlaying, "mod A new source playing");

        Time.unscaledDeltaTime = 1f;
        pending.Bank.Update();
        pending.Bank.Unload();
        True(replacing.Sources[0].IsPlaying && BgmOverrideRuntime.Owner == Runtime(replacing.Bank),
            "late cleanup from the cancelled fade cannot stop its successor");
        Equal(0, BgmOverrideRuntime.RestoreCalls, "the displaced bank never restores vanilla");
        replacing.Bank.RestoreVanilla(float.NaN);
        Equal(1, BgmOverrideRuntime.RestoreCalls, "mod A NaN restore restores vanilla once");
        True(BgmOverrideRuntime.Owner == null, "mod A restore clears BGM owner");
        True(!replacing.Bank.IsOverriding, "mod A no longer overriding after restore");
        True(!replacing.Sources[0].IsPlaying, "mod A source stopped after restore");

        Time.unscaledDeltaTime = 1f;
        replacing.Bank.Update();
        pending.Bank.Update();
        Equal(1, BgmOverrideRuntime.RestoreCalls, "idle updates do not restore vanilla again");
        Equal(2, BgmOverrideRuntime.MuteCalls, "idle updates do not mute vanilla");
        True(BgmOverrideRuntime.Owner == null, "vanilla control remains active after restore");
    }

    private static void ResetAudio()
    {
        BgmOverrideRuntime.ResetForTests();
        VFAudio.audioVolume = 1f;
        VFAudio.musicVolume = 1f;
        Time.unscaledDeltaTime = 0f;
    }

    private static TestBank CreateLoadedBank(params string[] tracks)
    {
        var bank = new AudioBank(typeof(AudioBankTests).Assembly, "AudioBankTests.bundle", tracks);
        var runtime = Runtime(bank);
        var list = (List<AudioSource>)typeof(EmbeddedAudioRuntime)
            .GetField("sources", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(runtime)!;
        var sources = new AudioSource[tracks.Length];
        for (int i = 0; i < tracks.Length; i++)
        {
            sources[i] = new AudioSource
            {
                gameObject = new GameObject(tracks[i]),
                clip = new AudioClip(tracks[i], 10f)
            };
            list.Add(sources[i]);
        }

        typeof(EmbeddedAudioRuntime)
            .GetField("loaded", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(runtime, true);
        return new TestBank(bank, sources);
    }

    private static EmbeddedAudioRuntime Runtime(AudioBank bank) =>
        (EmbeddedAudioRuntime)typeof(AudioBank)
            .GetField("runtime", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(bank)!;

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"{message}: expected {expected}, got {actual}.");
        }
    }

    private static void True(bool value, string message)
    {
        if (!value)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Near(float expected, float actual, string message)
    {
        if (float.IsNaN(actual) || Math.Abs(expected - actual) > 1e-5f)
        {
            throw new InvalidOperationException($"{message}: expected {expected}, got {actual}.");
        }
    }

    private static void Throws<T>(Action action, string message)
        where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }

        throw new InvalidOperationException(message);
    }

    private sealed class TestBank
    {
        internal TestBank(AudioBank bank, AudioSource[] sources)
        {
            Bank = bank;
            Sources = sources;
        }

        internal AudioBank Bank { get; }
        internal AudioSource[] Sources { get; }
    }
}
