using System.Collections.Generic;

namespace UnityEngine
{
    public sealed class AudioClip
    {
        public AudioClip(string name, float length = 10f)
        {
            this.name = name;
            this.length = length;
        }

        public string name { get; }
        public float length { get; set; }
    }

    public sealed class AudioSource
    {
        public AudioClip? clip;
        public float time;
        public bool loop;
        public float volume;
        public bool playOnAwake;
        public GameObject gameObject = new();
        public bool IsPlaying { get; private set; }
        public bool isPlaying => IsPlaying;
        public int PlayCalls { get; private set; }
        public int StopCalls { get; private set; }
        public List<(AudioClip Clip, float Volume)> OneShots { get; } = new();

        public void Play()
        {
            PlayCalls++;
            IsPlaying = true;
        }

        public void Stop()
        {
            StopCalls++;
            IsPlaying = false;
        }

        public void PlayOneShot(AudioClip clip, float volume)
        {
            OneShots.Add((clip, volume));
        }
    }

    public static class Time
    {
        public static int frameCount;
        public static float time;
        public static float unscaledTime;
        public static float unscaledDeltaTime;
    }

    public static class Mathf
    {
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;
        public static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
        public static float Ceil(float value) => (float)System.Math.Ceiling(value);
        public static float Round(float value) => (float)System.Math.Round(value);
        public static int RoundToInt(float value) => (int)System.Math.Round(value);
        public static float Abs(float value) => System.Math.Abs(value);
        public static bool Approximately(float a, float b) => System.Math.Abs(a - b) < 1e-6f;
    }

    public static class AudioAssetBundleExtensions
    {
        internal static readonly List<(AssetBundle, bool)> Unloads = new();
        public static void Unload(this AssetBundle bundle, bool unloadAllObjects)
        {
            Unloads.Add((bundle, unloadAllObjects));
        }
    }
}

namespace DSPCore
{
    public static class VFAudio
    {
        public static float audioVolume = 1f;
        public static float musicVolume = 1f;
        public static void Create(string name, UnityEngine.Transform? trans, UnityEngine.Vector3 position, bool something)
        {
        }
    }

    internal static class BgmOverrideRuntime
    {
        internal static EmbeddedAudioRuntime? Owner;
        internal static int MuteCalls;
        internal static int RestoreCalls;
        internal static float LastMuteFade;

        internal static bool AnyOverriding => Owner != null;

        internal static void ResetForTests()
        {
            Owner = null;
            MuteCalls = 0;
            RestoreCalls = 0;
            LastMuteFade = 0f;
        }

        internal static void MuteVanilla(float fadeSeconds)
        {
            MuteCalls++;
            LastMuteFade = fadeSeconds;
        }

        internal static void RestoreVanilla()
        {
            RestoreCalls++;
        }

        internal static void SetOverriding(EmbeddedAudioRuntime runtime, bool active)
        {
            if (active)
            {
                if (Owner != runtime)
                {
                    Owner?.Reset();
                }

                Owner = runtime;
            }
            else if (Owner == runtime)
            {
                Owner = null;
            }
        }
    }
}
