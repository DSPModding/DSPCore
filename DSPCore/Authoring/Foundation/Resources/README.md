# 资源与本地化

把 A.dll、B.bundle 和插件 DLL 放在同一目录。在 `Awake` 打开两个来源，直接把各自的路径交给构建器或 `IconPath`。

```csharp
var mod = DspCore.Bind(this);
var a = mod.Resources.FromAssembly("A.dll");
var b = mod.Resources.FromAssetBundle("B.bundle");
var page = TabSlot.Vanilla(1);
mod.CreateProtos(data =>
{
    data.CreateItem("物品一", EItemType.Component, 100, a.Path("icons/chip"), "wp1", page.GridIndex(1, 1));
    data.CreateItem("物品二", EItemType.Component, 100, b.Path("icons/chip"), "wp2", page.GridIndex(1, 2));
});
```

DLL 可同时包含 `A.icons.chip.png`、语言文件和音频包。AB 中对应 `assets/icons/chip.png`。相对路径使用正斜杠，DLL 清单名可省略唯一的命名空间前缀，有歧义时写全名。插件内嵌资源用 `FromAssembly(mod.Assembly)`，插件旁的散文件用 `FromDirectory(".")`。打开新来源不会切换程序集或根目录。旧版切换写法需改成独立来源并重新编译。

同一模组重复打开同一来源复用缓存。路径按模组和来源隔离，销毁时失效，每次启动重新取得。缺图或重名歧义会抛错。UI 可用 `a.Load<Sprite>("icons/chip")`，可选文件用 `a.TryReadBytes("data.bin", out var bytes)`，必需文件用 `a.ReadBytes("data.bin")`。AB 读取字节要求 TextAsset。磁盘路径仍可用 `mod.Resources.ResolvePath`、`TryResolveExistingFile`、`TryReadBytes` 或 `TryOpenRead`，打开的流由调用方关闭。

用 `mod.Localization.Load(a, "Locale").Load(b, "labels.json")` 分别加载分语言目录和双层表。用 `mod.ImportContent(a, "content.json")` 导入内容。JSON 需要固定路径时，在导入前调用 `a.Mount("icons", "Assets/example/")`。`Assets/DSPCore.Private/` 为框架保留路径。

模型的预制体路径会写入存档。`Path` 根据模组 GUID、来源类型和相对资源根的路径生成固定前缀，移动整个插件目录或调整打开顺序不影响路径。根目录外的文件按文件名区分。借用的包按包名区分，同一模组下的不同借用包必须有唯一、非空的名称。无名、重名或需要沿用旧存档路径时，用 `mod.Resources.MountAssetBundle(bundle, "Assets/example/models/", "assets/models/")` 指定固定前缀。

## 虚拟图标路径

在原型预加载前，按资源来源选择挂载方式。三个例子使用不同的虚拟前缀。

```csharp
a.Mount("icons", "Assets/example/icons/");
b.Mount("icons", "Assets/example/bundle/");
mod.Resources.FromDirectory(".").Mount("icons", "Assets/example/png/");
```

| 来源 | 对应的虚拟路径 |
| --- | --- |
| 清单名 `Example.Icons.machine.png` | `Assets/example/icons/machine`。`icons` 匹配唯一的清单前缀。 |
| 包内 `assets/icons/machine.png` | `Assets/example/bundle/machine`。从 `assets/` 下开始查找。 |
| 本地文件 `icons/sub/machine.png` | `Assets/example/png/sub/machine`。保留子目录。 |

虚拟前缀使用正斜杠并以 `/` 结尾。将完整虚拟路径写入原型的 `IconPath`，或调用 `Resources.Load<Sprite>(path)` 获取同一个缓存精灵。查询忽略大小写，嵌套前缀同时命中时取更具体的路径。未命中时交给原版，前缀查询不产生分配。PNG 统一转为带 mipmap 的 `ARGB32` 纹理。参见[已有原型换图](../../Content/Icons/README.md)。

同一模组可以重新挂载自己的前缀，框架释放旧挂载创建的精灵和纹理。其他模组占用同一前缀、来源不存在、没有匹配资源或 PNG 无法解码时会抛出异常，旧挂载仍可用。请在生成图集前完成替换。

## AssetBundle 资源

已有资源包可用 `mod.Resources.FromAssetBundle(bundle)`，由提供方负责卸载。三种来源的 `Mount` 都返回图标路径列表。需要自定义包内前缀、替换材质或取得包句柄时用 `MountAssetBundle`。虚拟路径省去指定的包内目录和扩展名。`Resources.Load` 按类型返回精灵、纹理、着色器、材质或预制体。给已加载的包传入 `materialOverrides` 时，框架缓存预制体副本并为其渲染器设置共享材质。`MountAssetBundle` 返回的 `IconPaths.Count` 只统计图标，纯预制体包可为零。

高级挂载返回 `(Bundle, IconPaths)`，纯模型包也能取得已加载的包句柄。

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
| `Add("电磁奖券", en: "Electromagnetic Ticket", ja: "電磁チケット")` | 一个词条可任选 `en`、`zh`、`ja`、`fr`、`de`、`ko`、`es`、`ru`。未提供或空白的译文不覆盖已有文字。 |
| `SetTexts(language, translations)` | 设置一种语言的多条译文，字典按词条索引。 |

按语言分文件时，每个文件只放一层，例如 `{"example.count":"{0} 台机器"}`。单文件表按词条分组，例如 `{"example.count":{"zh-CN":"{0} 台机器","en-US":"{0} machines"}}`。目录与嵌入前缀同名时优先使用现有目录。传入相对路径时从资源根查找。

语言码可用 `zh-CN`、`en-US`、`fr-FR`、`de-DE`、`es-ES`、`ja-JP`、`ko-KR`、`ru-RU`，也支持 `ja-JA`、`ko-KO`、短码、下划线、紧凑写法及数字 LCID。键名全局共享，建议使用独特前缀。同键同语言以后写入的有效译文为准，空白译文会跳过。`Add` 拒绝空白键，`SetTexts` 跳过空白键和未知语言。

同一模组成功加载过的来源会去重，内存表按内容判断。错误和警告进入所属模组的诊断，包括文件缺失、JSON 重复键、语言别名冲突、花括号错误和占位符不一致。加载出错后保留有效条目，修正后可以重试。参见[嵌入资源](Examples/EmbeddedTranslation.md)和[本地 JSON](Examples/JsonLocalization.md)。

## 查询与缺译

```csharp
mod.Localization.Add("电磁奖券", en: "Electromagnetic Ticket", ja: "電磁チケット");
var ticket = "电磁奖券".Translate();
mod.Localization.Add("example.count", en: "{0} machines", zh: "{0} 台机器");
var label = "example.count".Translate(3);
var english = ModResources.Translate("example.count", language: "en-US");
var hasFrench = ModResources.TryTranslate("example.count", out var french, "fr-FR");
```

默认只查当前游戏语言，显式指定语言时只查指定语言。缺译时 `TryTranslate` 返回 `false`，`Translate` 返回原键。调用方若显式传入备用文本 `fallback`，则使用该文本。带参数的字符串 `Translate` 也会查找原版当前语言的文本，格式错误时保留模板。

迟注册的译文可立即查询，DSPCore 在下一次主线程更新时批量刷新游戏键索引和所有已加载语言表。仅覆盖某种语言时保留原版的其他译文。

玩家可在 BepInEx 配置目录放置 `DSPCore/Locales/locale-zh-CN.tsv` 等文件，每行写键、制表符和译文。用 `\n` 表示换行。重启后生效，空白译文会跳过。玩家覆盖优先于作者译文，同时影响即时查询和游戏语言表。

## 嵌入音频与背景音乐

`a.AudioBank("audio/battlebgm", "intro", "loop")` 从 A.dll 读取内嵌音频包。`mod.Resources.AudioBank` 使用插件内的完整清单名。后续名称按顺序确定曲目索引。等游戏创建 `Audios/BGM/universe-1` 后调用 `Load()`。它复用已加载的音源，模板或包缺失时返回 `false` 并记录日志。缺少某首曲目时保留索引，播放该曲目返回 `false`。

调用 `Play("loop", fade: 0.5f, loop: true)` 开始覆盖，每帧调用 `Update()` 推进淡入淡出。`VolumeScale` 接受有限非负值，叠加到游戏音乐音量。`PlayEffect` 通过指定音源播放一次音效。框架在首次覆盖时安装原版 BGM 补丁，后播放的音频包接管音乐。用 `RestoreVanilla` 恢复原版，读档时用 `Reset` 停止播放，退出时用 `Unload` 释放音源、包和流。参见[音频示例](Examples/EmbeddedAudio.md)和[资源登记示例](Examples/ResourceRegistration.md)。

曲目停止播放，或模组漏掉完整一帧的 `Update()` 后，DSPCore 自动恢复原版音乐。如果已请求淡出，框架会继续推进淡出。新音频包接管后，旧包的恢复请求随之取消。
