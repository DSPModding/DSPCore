using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace DSPCore;

/// <summary>
/// 嵌入音频包与背景音乐覆盖播放器，负责加载 AudioClip、管理 AudioSource 生命周期、淡入淡出音量并在结束时恢复原版 BGM。
/// Embedded audio bank and background-music override player that loads clips, manages AudioSource lifetime, fades volume, and restores vanilla BGM when done.
/// </summary>
public sealed class AudioBank
{
    private readonly EmbeddedAudioRuntime runtime;

    /// <summary>
    /// 使用资源包默认程序集创建音频包。
    /// Creates an audio bank from a resource pack's default assembly.
    /// </summary>
    /// <param name="pack">资源包。Resource pack.</param>
    /// <param name="embeddedResourceName">嵌入 AssetBundle 的 manifest 资源名。Manifest resource name of the embedded AssetBundle.</param>
    /// <param name="trackNames">包内 AudioClip 名称，顺序决定曲目索引。AudioClip names inside the bundle; their order defines track indices.</param>
    public AudioBank(ModResourcePack pack, string embeddedResourceName, params string[] trackNames)
        : this(pack?.Assembly ?? throw new ArgumentNullException(nameof(pack)), embeddedResourceName, trackNames)
    {
    }

    /// <summary>
    /// 使用指定程序集创建音频包。
    /// Creates an audio bank from a specific assembly.
    /// </summary>
    /// <param name="assembly">包含嵌入资源的程序集。Assembly that contains the embedded resource.</param>
    /// <param name="embeddedResourceName">嵌入 AssetBundle 的 manifest 资源名。Manifest resource name of the embedded AssetBundle.</param>
    /// <param name="trackNames">包内 AudioClip 名称，顺序决定曲目索引。AudioClip names inside the bundle; their order defines track indices.</param>
    public AudioBank(Assembly assembly, string embeddedResourceName, params string[] trackNames)
    {
        if (assembly == null)
        {
            throw new ArgumentNullException(nameof(assembly));
        }

        if (string.IsNullOrWhiteSpace(embeddedResourceName))
        {
            throw new ArgumentException("Embedded resource name cannot be empty.", nameof(embeddedResourceName));
        }

        if (trackNames == null || trackNames.Length == 0)
        {
            throw new ArgumentException("At least one track name is required.", nameof(trackNames));
        }

        for (int i = 0; i < trackNames.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(trackNames[i]))
            {
                throw new ArgumentException("Track name cannot be empty.", nameof(trackNames));
            }
        }

        runtime = new EmbeddedAudioRuntime(assembly, embeddedResourceName, (string[])trackNames.Clone());
    }

    /// <summary>
    /// 曲目名称，顺序与曲目索引一致。
    /// Track names in the same order as track indices.
    /// </summary>
    public IReadOnlyList<string> TrackNames => runtime.TrackNames;

    /// <summary>
    /// 曲目数量。
    /// Number of tracks.
    /// </summary>
    public int Count => runtime.Count;

    /// <summary>
    /// 嵌入音频包是否已经加载。
    /// Whether the embedded audio bundle has been loaded.
    /// </summary>
    public bool IsLoaded => runtime.IsLoaded;

    /// <summary>
    /// 当前是否正在覆盖原版 BGM。
    /// Whether this bank is currently overriding vanilla BGM.
    /// </summary>
    public bool IsOverriding => runtime.IsOverriding;

    /// <summary>
    /// 当前曲目索引，未播放时为 -1。
    /// Current track index, or -1 when idle.
    /// </summary>
    public int CurrentIndex => runtime.CurrentIndex;

    /// <summary>
    /// 当前曲目的播放时间。
    /// Playback time of the current track.
    /// </summary>
    public float CurrentTime => runtime.CurrentTime;

    /// <summary>
    /// 当前曲目的时长。
    /// Length of the current track.
    /// </summary>
    public float CurrentLength => runtime.CurrentLength;

    /// <summary>
    /// 覆盖播放时叠加到游戏音乐音量上的有限非负倍率。
    /// Finite non-negative multiplier applied on top of game music volume during override playback.
    /// </summary>
    public float VolumeScale
    {
        get => runtime.VolumeScale;
        set => runtime.VolumeScale = value;
    }

    /// <summary>
    /// 从嵌入资源加载 AssetBundle，并按曲目名创建独立的 AudioSource；重复调用不会重复创建。
    /// Loads the AssetBundle from the embedded resource and creates one AudioSource per track name; repeated calls reuse the loaded sources.
    /// </summary>
    /// <returns>加载成功时返回 true。Returns true when the bundle and sources are ready.</returns>
    public bool Load() => runtime.Load();

    /// <summary>
    /// 停止播放、销毁本音频包创建的 AudioSource 并卸载 AssetBundle。
    /// Stops playback, destroys the AudioSources created by this bank, and unloads the AssetBundle.
    /// </summary>
    public void Unload() => runtime.Unload();

    /// <summary>
    /// 立即停止全部曲目并清空覆盖状态，不触发原版 BGM 播放，适合读档时调用。
    /// Immediately stops all tracks and clears override state without starting vanilla BGM, suitable for save loads.
    /// </summary>
    public void Reset() => runtime.Reset();

    /// <summary>
    /// 按名称查找曲目索引。
    /// Looks up a track index by name.
    /// </summary>
    /// <param name="trackName">曲目名称。Track name.</param>
    /// <param name="index">曲目索引。Track index.</param>
    /// <returns>找到曲目时返回 true。Returns true when the track exists.</returns>
    public bool TryIndexOf(string trackName, out int index) => runtime.TryIndexOf(trackName, out index);

    /// <summary>
    /// 播放指定索引的曲目，并与当前曲目交叉淡入淡出。
    /// Plays the track at the given index and crossfades with the current track.
    /// </summary>
    /// <param name="index">曲目索引。Track index.</param>
    /// <param name="fade">淡入淡出秒数，0 表示立即切换；负数或非有限值按 0 处理。Fade duration in seconds; 0 switches immediately, and negative or non-finite values are treated as 0.</param>
    /// <param name="loop">是否循环播放。Whether to loop the track.</param>
    /// <param name="startTime">起始播放时间；负数或非有限值按 0 处理。Playback start time; negative or non-finite values are treated as 0.</param>
    /// <returns>曲目开始播放时返回 true。Returns true when playback starts.</returns>
    public bool Play(int index, float fade = 0f, bool loop = false, float startTime = 0f) => runtime.Play(index, fade, loop, startTime);

    /// <summary>
    /// 按名称播放曲目，并与当前曲目交叉淡入淡出。
    /// Plays the named track and crossfades with the current track.
    /// </summary>
    /// <param name="trackName">曲目名称。Track name.</param>
    /// <param name="fade">淡入淡出秒数，0 表示立即切换；负数或非有限值按 0 处理。Fade duration in seconds; 0 switches immediately, and negative or non-finite values are treated as 0.</param>
    /// <param name="loop">是否循环播放。Whether to loop the track.</param>
    /// <param name="startTime">起始播放时间；负数或非有限值按 0 处理。Playback start time; negative or non-finite values are treated as 0.</param>
    /// <returns>曲目开始播放时返回 true。Returns true when playback starts.</returns>
    public bool Play(string trackName, float fade = 0f, bool loop = false, float startTime = 0f) =>
        runtime.TryIndexOf(trackName, out var index) && runtime.Play(index, fade, loop, startTime);

    /// <summary>用调用方的音源播放一次音效，保持背景音乐不变；音量钳制到 0 到 1，NaN 按 0 处理。Plays a one-shot clip through the caller's source without changing BGM; volume is clamped to 0..1 with NaN treated as 0.</summary>
    public bool PlayEffect(string name, UnityEngine.AudioSource source, float volume = 1f) => runtime.PlayEffect(name, source, volume);

    /// <summary>
    /// 设置当前曲目的循环标记。
    /// Sets the loop flag of the current track.
    /// </summary>
    /// <param name="loop">是否循环播放。Whether to loop the track.</param>
    public void SetLoop(bool loop) => runtime.SetLoop(loop);

    /// <summary>
    /// 淡出当前曲目并恢复原版 BGM，未处于覆盖状态时不做处理。
    /// Fades out the current track and restores vanilla BGM; does nothing when not overriding.
    /// </summary>
    /// <param name="fade">淡出秒数，0 表示立即恢复；负数或非有限值按 0 处理。Fade duration in seconds; 0 restores immediately, and negative or non-finite values are treated as 0.</param>
    public void RestoreVanilla(float fade = 0f) => runtime.RestoreVanilla(fade);

    /// <summary>
    /// 每帧推进淡入淡出和待完成的原版 BGM 恢复，需要在播放期间每帧调用。
    /// Advances fades and pending vanilla BGM restore each frame; call it every frame while playing.
    /// </summary>
    public void Update() => runtime.Update();
}

public static partial class ModResources
{
    /// <summary>
    /// 使用调用程序集创建嵌入音频包。
    /// Creates an embedded audio bank using the calling assembly.
    /// </summary>
    /// <param name="ownerModGuid">所属模组 GUID。Owner mod GUID.</param>
    /// <param name="embeddedResourceName">嵌入 AssetBundle 的 manifest 资源名。Manifest resource name of the embedded AssetBundle.</param>
    /// <param name="trackNames">包内 AudioClip 名称，顺序决定曲目索引。AudioClip names inside the bundle; their order defines track indices.</param>
    /// <returns>音频包播放器。Audio bank player.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static AudioBank AudioBank(string ownerModGuid, string embeddedResourceName, params string[] trackNames) =>
        Pack(ownerModGuid, assembly: Assembly.GetCallingAssembly()).AudioBank(embeddedResourceName, trackNames);
}

public sealed partial class ModResourcePack
{
    /// <summary>
    /// 使用这个资源包的默认程序集创建嵌入音频包。
    /// Creates an embedded audio bank using this pack's default assembly.
    /// </summary>
    /// <param name="embeddedResourceName">嵌入 AssetBundle 的 manifest 资源名。Manifest resource name of the embedded AssetBundle.</param>
    /// <param name="trackNames">包内 AudioClip 名称，顺序决定曲目索引。AudioClip names inside the bundle; their order defines track indices.</param>
    /// <returns>音频包播放器。Audio bank player.</returns>
    public AudioBank AudioBank(string embeddedResourceName, params string[] trackNames) =>
        new AudioBank(this, embeddedResourceName, trackNames);
}
