using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - mod.Resources.AudioBank 从当前资源程序集的嵌入资源加载音频包，并按曲目名创建 AudioSource。
// - AudioBank 负责 AudioSource 生命周期、交叉淡入淡出和退出时恢复原版 BGM。
// - 选曲时机仍由模组决定，示例只根据传入索引切换固定曲目。
public sealed class EmbeddedAudioExample
{
    private static readonly string[] TrackNames = { "pre_1", "loop_1", "fin_1" };
    private readonly AudioBank Music;

    public EmbeddedAudioExample(ModContext mod)
    {
        Music = mod.Resources.AudioBank("ExampleMod.battlebgm", TrackNames);
    }

    // 在插件启动或首次启用功能时调用；失败时保持原版 BGM。
    // Call from plugin startup or first feature enable; failed loads leave vanilla BGM alone.
    public void Start()
    {
        if (!Music.Load())
        {
            return;
        }

        Music.VolumeScale = 0.4f;
        Lifecycle.OnDestroyed(Music.Unload);
    }

    // 每帧更新：nextTrack 为模组选出的曲目索引，小于 0 表示结束覆盖。
    // Per-frame update: nextTrack is the mod-selected index; below 0 ends the override.
    public void Update(int nextTrack)
    {
        if (nextTrack < 0)
        {
            if (Music.IsOverriding)
            {
                Music.RestoreVanilla(fade: 0.5f);
            }
        }
        else if (nextTrack != Music.CurrentIndex)
        {
            Music.Play(nextTrack, fade: 0.5f, loop: TrackNames[nextTrack][0] == 'l');
        }

        Music.Update();
    }

    // 读档时调用，立即停止并清空状态但不触发原版 BGM 播放。
    // Call on save load to stop and clear state without starting vanilla BGM.
    public void OnSaveLoaded()
    {
        Music.Reset();
    }
}
