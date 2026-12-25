# 嵌入音频包与 BGM 覆盖 / Embedded Audio Bank

本场景用于把当前资源程序集中的嵌入 AssetBundle 音频作为覆盖 BGM 播放，并在结束后恢复原版 BGM。

Use this scenario to play an embedded AssetBundle from the selected resource assembly as override BGM and restore vanilla BGM when done.

若音频包在附属 DLL 中，请先调用 `mod.UseResourceAssembly("Example.Resource.dll")`，再创建音频包。默认使用插件程序集。

Call `mod.UseResourceAssembly("Example.Resource.dll")` before creating the bank for audio in a companion DLL. The plugin assembly is the default.

## 适用时机

- 模组自带一组战斗、剧情或场景音乐，希望按名称加载嵌入包中的 `AudioClip`，并沿用原版 `AudioSource` 模板。
- 播放、交叉淡入淡出、音量跟随游戏音乐设置以及压制原版 BGM 的流程重复出现，玩法只需要决定什么时候播放哪一首。
- 希望结束覆盖、关闭功能或读档时可靠地停止自制音乐并恢复到原版 `BGMController`。

## 关键参数

- `embeddedResourceName`：嵌入 AssetBundle 的 manifest 资源名，例如 `ExampleMod.battlebgm`，不是文件路径。
- `trackNames`：包内 `AudioClip` 名称列表，顺序固定曲目索引；`Play(int index)` / `Play(string trackName)` 都按这个列表定位。
- `fade`：交叉淡入淡出秒数，`0` 表示立即切换；恢复原版时同样可指定淡出秒数。
- `loop` / `startTime`：单曲循环标记和起始播放时间，可按曲目规则由模组决定。
- `VolumeScale`：叠加在 `VFAudio.audioVolume * VFAudio.musicVolume` 上的音量倍率。

## 运行时前提

- 游戏已经创建 `Audios/BGM` 与模板节点 `Audios/BGM/universe-1`；调用 `Load()` 时这些节点必须存在。
- `trackNames` 中每个名称在 AssetBundle 内都有同名 `AudioClip`；缺失的曲目保留索引但 `Play` 返回 `false` 并记录日志。
- 播放期间每帧调用 `Update()`。原版 BGM 抑制补丁会在首次进入覆盖时通过 DSPCore 补丁平台自动装配，无需修改启动文件。
- 曲目停止或漏掉完整一帧的 `Update()` 时，框架恢复原版音乐。已经请求的淡出会继续完成。新的音频包接管后，旧包不会触发恢复。
- 模组只负责玩法选曲：何时播放、播放哪一首、是否循环、何时结束覆盖。

## 常见误用

- 不要每帧对同一曲目重复调用 `Play(index)`；它会把该曲目视为重新开始并重置播放进度。
- 不要用 `Reset()` 代替 `RestoreVanilla()` 结束覆盖；`Reset()` 用于读档，不会重新启动原版 BGM。
- 不要在未调用 `Load()` 成功前读取 `CurrentTime` / `CurrentLength` 作为选曲依据。
- 不要把 `RestoreVanilla()` 当作通用停止方法；未处于覆盖状态时它不做处理。
- 不要把玩法分组、小节对齐或结束条件写进音频包；这些规则仍属于模组。

代码示例见 `EmbeddedAudioExample.cs`，接入方式见 `../README.md`。
