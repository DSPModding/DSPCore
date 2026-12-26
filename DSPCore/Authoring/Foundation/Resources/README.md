# 资源与本地化

在插件 `Awake` 中绑定一次模组，图标、翻译和音频就能共用资源目录和程序集。DSPCore 负责解析路径、缓存资源、登记翻译并在游戏切换语言时更新文本。

```csharp
var mod = DspCore.Bind(this).UseResourceAssembly("Example.Resource.dll");
mod.Resources.MountResourceAssembly("Example.Icons", "Assets/example/icons/");
mod.Localization.SetDefaultLanguage("zh-CN").Load("Example.Locale");
```

## 文件与程序集

资源根目录默认为插件所在目录。若大量外部文件集中在子目录，可按需调用 `mod.Resources.SetRootDirectory("assets")`（重复调用始终从插件目录解析）。用 `mod.Resources.ResolvePath("tables/items.json")` 拼接路径，用 `TryResolveExistingFile`、`TryReadBytes` 或 `TryOpenRead` 查找和读取文件。读取失败时检查返回值，打开的流由调用方关闭。

默认读取插件程序集内的嵌入资源。`UseResourceAssembly` 接受文件名、路径或已加载的 `Assembly`。可把附属 DLL 放在资源根或插件旁。加载失败会抛出异常，之前的选择继续生效。每个上下文分别保存选择，`mod.Assembly` 仍代表插件。再次选择只影响后续加载，已创建的音频包、已挂载的图标和已登记的译文都保留。切回插件时用 `mod.UseResourceAssembly(mod.Assembly)`。

## 虚拟图标路径

在原型预加载前，按资源来源选择挂载方式。三个例子使用不同的虚拟前缀。

```csharp
mod.Resources.MountResourceAssembly("Example.Icons", "Assets/example/icons/");
mod.Resources.MountAssetBundle("example.bundle", "Assets/example/bundle/", "assets/icons/");
mod.Resources.MountIconDirectory("icons", "Assets/example/png/");
```

| 来源 | 对应的虚拟路径 |
| --- | --- |
| 清单名 `Example.Icons.machine.png` | `Assets/example/icons/machine`。`Example.Icons` 和 `Example.Icons.` 等效。 |
| 包内 `assets/icons/machine.png` | `Assets/example/bundle/machine`。`assetNamePrefix` 指定要去掉的目录。 |
| 本地文件 `icons/sub/machine.png` | `Assets/example/png/sub/machine`。保留子目录。 |

虚拟前缀使用正斜杠并以 `/` 结尾。将完整虚拟路径写入原型的 `IconPath`，或调用 `Resources.Load<Sprite>(path)` 获取同一个缓存精灵。查询忽略大小写，嵌套前缀同时命中时取更具体的路径。未命中时交给原版，前缀查询不产生分配。PNG 统一转为带 mipmap 的 `ARGB32` 纹理。参见[已有原型换图](../../Content/Icons/README.md)。

同一模组可以重新挂载自己的前缀，框架释放旧挂载创建的精灵和纹理。其他模组占用同一前缀、来源不存在、没有匹配资源或 PNG 无法解码时会抛出异常，旧挂载仍可用。请在生成图集前完成替换。

## AssetBundle 资源

`MountAssetBundle` 可接收文件路径或已加载的包。虚拟路径省去指定的包内目录和扩展名。`Resources.Load` 按类型返回精灵、纹理、着色器、材质或预制体。给已加载的包传入 `materialOverrides` 时，框架缓存预制体副本并为其渲染器设置共享材质。`MountAssetBundle` 返回的 `IconPaths.Count` 只统计图标，纯预制体包可为零。

目录和程序集挂载返回虚拟路径列表。资源包挂载返回 `(Bundle, IconPaths)`，纯模型包也能取得已加载的包句柄。

```csharp
var mount = mod.Resources.MountAssetBundle("models.bundle", "Assets/example/models/", "assets/models/");
var prefab = Resources.Load<GameObject>("Assets/example/models/machine");
```

用 `mount.Bundle` 复用句柄，或用 `mod.Resources.TryGetAssetBundle` 按文件名、路径、包名或虚拟前缀查询本模组的挂载。全局查询用 `ModResources.TryGetAssetBundle`。同名时先挂载且仍有效的包优先。路径未命中时不会改查其他目录的同名文件。

成功替换前缀后，框架移除旧别名和材质覆盖生成的预制体副本。由框架从文件加载的包在最后一个前缀被替换时卸载，已加载的原始资产仍可使用。自行传入的外部包由调用方保持加载并负责卸载。

## 翻译来源

`mod.Localization` 的写入方法可连续调用。`Load` 使用内置 JSON 解析器，按来源选择格式。

| 调用 | 数据 |
| --- | --- |
| `Load("Example.Locale")` | 清单资源 `Example.Locale.zh-CN.json`、`Example.Locale.en-US.json` 等，前缀尾点可省略。 |
| `Load("Languages")` | 资源根下现有目录中的 `zh-CN.json`、`en-US.json` 等，只读当前层。路径带分隔符时按目录处理。 |
| `Load("labels.json")` | 单个双层 JSON。先查本地文件，找不到时按完整清单名读取嵌入资源。 |
| `LoadTable(table)` | 外层键为词条，内层为语言码到译文的字典。 |
| `SetText(key, language, value)` | 设置一种语言的一条译文。 |
| `SetTexts(language, translations)` | 设置一种语言的多条译文，字典按词条索引。 |

按语言分文件时，每个文件只放一层，例如 `{"example.count":"{0} 台机器"}`。单文件表按词条分组，例如 `{"example.count":{"zh-CN":"{0} 台机器","en-US":"{0} machines"}}`。目录与嵌入前缀同名时优先使用现有目录。传入相对路径时从资源根查找。

语言码可用 `zh-CN`、`en-US`、`fr-FR`、`de-DE`、`es-ES`、`ja-JP`、`ko-KR`、`ru-RU`，也支持 `ja-JA`、`ko-KO`、短码、下划线、紧凑写法及数字 LCID。键名全局共享，建议使用独特前缀。同键同语言以后写入的有效译文为准，空白译文会跳过。`SetText` 拒绝空白键，`SetTexts` 跳过空白键和未知语言。

同一模组成功加载过的来源会去重，内存表按内容判断。错误和警告进入所属模组的诊断，包括文件缺失、JSON 重复键、语言别名冲突、花括号错误和占位符不一致。加载出错后保留有效条目，修正后可以重试。参见[嵌入资源](Examples/EmbeddedTranslation.md)和[本地 JSON](Examples/JsonLocalization.md)。

## 查询和回退

```csharp
mod.Localization.SetText("example.count", "en-US", "{0} machines");
var label = "example.count".Translate(3);
var english = ModResources.Translate("example.count", language: "en-US");
var hasFrench = ModResources.TryTranslate("example.count", out var french, "fr-FR");
```

登记后可以立即查询。带参数的字符串 `Translate` 先查 DSPCore，再查原版，格式错误时返回模板。指定语言的 `TryTranslate` 只检查该语言。指定语言的 `Translate` 缺译时优先返回显式 `fallback`，否则按玩家设置回退，最终返回键名。空白键返回显式备用文本或空字符串。

省略语言时先查当前语言，再按玩家顺序回退。`SetDefaultLanguage` 配置回退顺序中的模组原生语言，未指定时按该模组有效译文最多的语言推断。迟注册的译文和默认语言改动可立即查询，DSPCore 在下一次主线程更新时批量刷新游戏键索引和所有已加载语言表。仅覆盖某种语言时保留原版的其他译文。

玩家可在 BepInEx 配置目录放置 `DSPCore/Locales/locale-zh-CN.tsv` 等文件，每行写键、制表符和译文。用 `\n` 表示换行。重启后生效，空白译文会跳过。玩家覆盖优先于作者译文，同时影响即时查询和游戏语言表。

## 嵌入音频与背景音乐

`mod.Resources.AudioBank("ExampleMod.battlebgm", "intro", "loop")` 使用创建时选定的程序集。第一个参数是嵌入 AssetBundle 的完整清单名，后续名称按顺序确定曲目索引。等游戏创建 `Audios/BGM/universe-1` 后调用 `Load()`。它复用已加载的音源，模板或包缺失时返回 `false` 并记录日志。缺少某首曲目时保留索引，播放该曲目返回 `false`。

调用 `Play("loop", fade: 0.5f, loop: true)` 开始覆盖，每帧调用 `Update()` 推进淡入淡出。`VolumeScale` 接受有限非负值，叠加到游戏音乐音量。`PlayEffect` 通过指定音源播放一次音效。框架在首次覆盖时安装原版 BGM 补丁，后播放的音频包接管音乐。用 `RestoreVanilla` 恢复原版，读档时用 `Reset` 停止播放，退出时用 `Unload` 释放音源、包和流。参见[音频示例](Examples/EmbeddedAudio.md)和[资源登记示例](Examples/ResourceRegistration.md)。

曲目停止播放，或模组漏掉完整一帧的 `Update()` 后，DSPCore 自动恢复原版音乐。如果已请求淡出，框架会继续推进淡出。新音频包接管后，旧包的恢复请求随之取消。
