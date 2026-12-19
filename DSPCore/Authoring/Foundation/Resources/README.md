# 资源与本地化

每种语言单独存文件时，用 `LocalizationTable.RegisterLanguage(language, translations, ownerModGuid)` 登记整份“词条键 → 译文”字典。`pack.Text(language, translations)` 和 `mod.Text(language, translations)` 会自动带入所属模组 GUID。三个入口都跳过空白键、空白译文和未知语言码，返回实际登记的条目数。

多种语言按词条放在一起时，用 `LocalizationTable.Register(key, translations, ownerModGuid)` 登记一个词条的多种译文，或用 `RegisterAll(table, ownerModGuid)` 导入整张表。`RegisterAll` 返回至少有一种有效译文的词条数。模组自行读取文件，见 [JSON 示例](Examples/JsonLocalization.md)。

Resources 模块记录模组共享资源声明，并把本地化条目写入 DSP 的 `Localization` 数据。它适合放“其他功能块会引用的资源信息”和“多语言文本”，不是具体功能逻辑的运行时。

## 这个模块带来什么便利

- 你可以把资源归属、路径和关键字集中登记，并通过同一套解析/读取入口消费这些资源，避免每个功能块各自维护散落路径。
- 同一模组可以先创建 `ModResources.Pack(...)`，之后注册文本、图标和 Proto 图标绑定时不再重复传 `ownerModGuid` 和根路径。
- 已知目标 Proto 类型时，可以直接用 `pack.ItemIcon(...)`、`RecipeIcon(...)`、`TechIcon(...)` 或 `SignalIcon(...)`。挂载的虚拟路径按原文查找，未命中时再查资源包路径。原版 `TutorialProto` 没有图标字段。
- 本地化条目会统一写入 DSP 的 key 索引和语言字符串数组，不需要每个模组自己反射 `Localization`。
- 本地化条目注册后可以立刻通过 `ModResources.Translate(...)` 或 `pack.Translate(...)` 查询，不需要等待 DSP `Localization.LoadLanguage`。
- 玩家或翻译者可以在 BepInEx config 下维护 `DSPCore/Locales/locale-<language>.tsv` 覆盖任意模组的翻译；覆盖层会同时影响实时查询和原版语言数组。
- 中英文或多语言文本可以和功能声明分开维护，减少 UI、Proto、Tabs 里硬编码字符串。
- 翻译表可以两层级 JSON 形式随插件 DLL 嵌入分发，`LocalizationTable.LoadEmbedded(...)` 和 `mod.Localization.LoadEmbedded(...)` 内建解析、语言别名解析、缺失回退、占位符校验和统计明细，不需要额外 JSON 库。

## 功能：用资源包短入口登记资源和文本

```csharp
var pack = ModResources.Pack(
    ownerModGuid: "com.example.my-mod",
    rootPath: "assets",
    assembly: typeof(MyPlugin).Assembly);

pack.Root(id: "example-assets", keyword: "assets");
pack.Text("ExampleMachines", "zhCN", "示例机器");
pack.Text("ExampleMachines", "enUS", "Example Machines");
var title = pack.Translate("ExampleMachines", language: "zhCN");
pack.ItemIcon("example-machine-icon", "icons/example-machine.png", itemId: 9554);
```

`ModResourcePack` 会复用同一个 owner、资源根和默认 assembly。它适合一个模组围绕同一组资源注册多条本地化、图标或 Proto 图标绑定。`ItemIcon` / `RecipeIcon` 等 typed helper 会把相对路径拼到 `RootPath` 下，并把目标类型固定到方法名对应的 `ProtoKind`。

## 虚拟图标路径

在插件 `Awake` 中通过 `ModResourcePack` 或 `ModContext` 挂载图标。下面的三个来源共用 Unity `Resources.Load` 的路径格式，每个来源使用一个独立前缀。

```csharp
var mod = DspCore.Bind(this, "assets");
mod.MountResourceAssembly("Example.Icons.dll", "Example.Icons.", "Assets/example/dll/");
mod.MountAssetBundle("example-icons", "Assets/example/bundle/", "assets/icons/");
mod.MountIconDirectory("icons", "Assets/example/png/");
```

| 来源 | 虚拟路径示例 |
| --- | --- |
| 资源 DLL | `Example.Icons.machine.png` 挂载为 `Assets/example/dll/machine`。也可以直接传已加载的 `Assembly`。 |
| AssetBundle | `assets/icons/machine.png` 挂载为 `Assets/example/bundle/machine`。可用 `assetNamePrefix` 去掉共享目录前缀，包内须包含 `Sprite` 或 `Texture2D`。 |
| 本地目录 | `icons/sub/machine.png` 挂载为 `Assets/example/png/sub/machine`，保留子目录。 |

相对路径优先从资源包或模组登记的资源根解析，也可从插件 DLL 所在的目录查找。把纯资源 DLL 放在插件旁边或资源根内，DSPCore 会按路径加载它。独立 DLL 中的单个图标可以通过 `Icons.FromAssemblyFile(...)` 访问。

虚拟前缀用正斜杠，须以 `/` 结尾。虚拟路径按大小写不敏感匹配，与 Unity `Resources.Load` 一致；仅大小写不同的前缀视为同一前缀，嵌套前缀同时匹配时使用更具体的图标。同一模组可以替换自己的挂载，替换时会销毁旧挂载创建的 `Sprite` 和 `Texture2D`；其他模组重复占用同一前缀会报错。找不到来源、匹配不到图标或 PNG 解码失败时，挂载会抛出异常，已有挂载仍可使用。

请在原型预加载前完成挂载。图片缓存和原型共用游戏进程的生命周期，`Resources.Load` 会按请求类型返回同一个缓存 Sprite 或它的纹理。找不到的路径交给原版加载。[图标注册与构建器用法](../../Content/Icons/README.md)

## 功能：挂载资产包中的预制体、材质和其他资源

`ModResources.MountAssetBundle` 和 `pack.MountAssetBundle` 可以接收文件路径或已加载的资源包。虚拟路径省去指定的包内目录和扩展名。`Resources.Load` 按类型解析精灵、纹理、着色器、材质和预制体。前缀未命中时零分配。返回的 `VirtualIconMount` 只统计图标，所以纯预制体包的图标数为零。

```csharp
pack.MountAssetBundle("models.bundle", "Assets/example/models/", "assets/models/");
pack.MountAssetBundle(bundle, "Assets/example/variant/", "assets/models/", materialOverrides: materials);
var prefab = Resources.Load<GameObject>("Assets/example/models/machine");
var material = Resources.Load<Material>("Assets/example/models/glow");
```

在原型预加载前完成挂载并保持资源包可用。模组可以替换自己的前缀，其他模组占用同一前缀会触发冲突。给已加载的包传入 `Material[]` 后，框架会复制预制体并缓存副本，为副本的所有渲染器设置共享材质。只改一个模型时可用 [Models.FromAssetBundle](../../Content/Models/README.md)。

## 功能：嵌入音频包与 BGM 覆盖

`AudioBank` 把插件程序集里的嵌入 AssetBundle 加载为一组 `AudioSource`，负责播放、交叉淡入淡出、音量跟随游戏音乐设置，以及覆盖期间压制并恢复原版 `BGMController`。模组只保留玩法选曲判断。

```csharp
var music = ModResources.AudioBank(
    ownerModGuid: "com.example.my-mod",
    embeddedResourceName: "ExampleMod.battlebgm",
    trackNames: new[] { "pre_1", "loop_1", "fin_1" });

music.Load();
music.VolumeScale = 0.4f;
music.Play("loop_1", fade: 0.5f, loop: true);
music.Update();
music.RestoreVanilla(fade: 0.5f);
```

| 成员 | 说明 |
| --- | --- |
| `Load()` | 从嵌入资源读取 AssetBundle，以 `Audios/BGM/universe-1` 为模板在 `Audios/BGM` 下为每个曲目创建 AudioSource 并加载同名 AudioClip。重复调用复用已加载实例。 |
| `Play(...)` | 按索引或名称开始播放，设置起始时间、循环标记和淡入，同时淡出上一首并压低原版 BGM。 |
| `PlayEffect(name, source, volume)` | 用指定音源播放一次音效，保持背景音乐不变。 |
| `SetLoop(bool)` | 修改当前曲目的循环标记，例如战斗结束后让当前曲目播完。 |
| `Update()` | 每帧调用，推进交叉淡入淡出和目标音量（`VFAudio.audioVolume * VFAudio.musicVolume * VolumeScale`），完成待恢复的原版切换。 |
| `RestoreVanilla(float fade = 0)` | 淡出当前曲目、清空覆盖状态并调用 `BGMController.Playback(0, 1, 1)` 恢复原版 BGM；未处于覆盖状态时不动作。 |
| `Reset()` | 立即停止全部曲目并清空状态，不播放原版 BGM，用于读档。 |
| `Unload()` | 销毁本音频包创建的 AudioSource 并卸载 AssetBundle。 |
| `CurrentTime` / `CurrentLength` / `CurrentIndex` / `IsOverriding` / `IsLoaded` | 供玩法选曲读取的播放状态。 |

多个音频包依次开始播放时，后启动的包接管背景音乐。卸载时调用 `Unload()` 释放音源、资源包和底层流。

覆盖期间 DSPCore 通过补丁平台自行装配三个 Harmony 补丁：每 5 帧压制原版 `BGMController` 当前曲目音量、拦截覆盖期间的 `BGMController.Playback`，以及在星图视图保持音乐通带。首次进入覆盖时自动注册。注册抛出异常时，DSPCore 记录错误并允许下次覆盖或当前覆盖的再次 `Play` 重试。`VolumeScale` 只接受非负有限数。曲目索引由 `trackNames` 顺序固定，包内 AudioClip 按名称精确匹配；模板节点缺失、嵌入资源不存在或不是可加载 AssetBundle 时 `Load()` 返回 `false` 并写入日志，单个曲目缺失 AudioClip 时保留索引并跳过播放。[示例](Examples/EmbeddedAudio.md)


## 功能：登记资源描述

如果只需要登记一个独立资源根，仍可使用低层短入口：

```csharp
ModResources.Root(
    id: "example-icons",
    ownerModGuid: "com.example.my-mod",
    keyword: "icons",
    rootPath: "assets/icons");
```

资源描述会进入统一资源索引。消费方可以用 `DspCore.Resources.ResolvePath(...)`、`TryResolvePath(...)`、`TryOpenRead(...)` 或 `TryReadBytes(...)` 按 root id、owner + keyword 或 owner 的默认资源根解析和读取文件；例如 Icons 的本地 PNG 和 AssetBundle 路径会复用这套解析规则。同一个资源 root id 只能由所属模组替换；其他模组用相同 id 登记会抛出 `InvalidOperationException`，不会覆盖原资源根。`TryGetResource(...)`、`TryResolvePath(...)` 和 `TryResolveBundlePath(...)` 传入空 id 时返回 `false`。

## 功能：登记独立本地化条目

```csharp
ModResources.Text(
    key: "ExampleMachines",
    language: "zhCN",
    value: "示例机器",
    ownerModGuid: "com.example.my-mod");
```

语言码支持 `zh-CN`、`en-US`、`fr-FR`、`de-DE`、`es-ES`、`ja-JP`、`ko-KR` 和 `ru-RU`。解析时忽略大小写和首尾空白。可以将连字符换成下划线、去掉分隔符或只写前两位，例如 `ru_RU`、`ruRU`、`ru`。日语和韩语也接受 `ja-JA`、`ko-KO` 及对应的紧凑写法。数字 LCID 字符串同样有效，例如俄语的 `1049`。词条键为 null 或空白时注册会抛出参数异常且不会留下半注册状态；译文为 null 或空白时不登记该条目。

## 功能：实时查询已注册翻译

```csharp
ModResources.Text("ExampleMachines", "zhCN", "示例机器", "com.example.my-mod");

var zh = ModResources.Translate("ExampleMachines", language: "zhCN");
var current = ModResources.Translate("ExampleMachines", fallback: "Example Machines");
```

`Translate(...)` 会直接读取 DSPCore registry 中已经注册的文本。指定 `language` 时优先查询该语言；缺译时优先使用显式 `fallback`，未传 `fallback` 时按玩家的语言回退顺序查找。未指定语言时按当前游戏语言查询。当前语言缺少译文或 Awake 阶段语言 LCID 为 0 时，会先尝试当前语言，再按玩家“翻译回退优先级”依次回退；`mod` 槽位使用 `RegisterModDefaultLanguage(...)` 声明的默认语言，未声明时取该 key 所属模组已登记译文最多的语言，并列时按默认回退顺序决胜。空或空白 key 返回 `fallback`，未提供则返回空字符串。要检查某种语言是否缺译，用 `TryTranslate` 指定语言，只查该语言。注册、覆盖、默认语言或回退顺序变化都会递增本地化修订号，分页、Profiler、研究结果、虚拟统计和窗口标题据此刷新已显示文本，不需要等待切换语言。这个查询不依赖 DSP 当前 `Localization.currentStrings` 是否已经刷新。

## 功能：嵌入 JSON 翻译表

翻译表和插件 DLL 一起分发时，用 `mod.Localization.LoadEmbedded(...)`、`LocalizationTable.LoadEmbedded(...)`、`LoadFile(...)` 或 `LoadTable(...)` 一次读取并登记两层级 JSON：外层是词条键，内层是语言码到译文的映射。解析器内建在 DSPCore 里，不需要额外 JSON 库。

```json
{
  "ExampleMachines": { "enUS": "Example Machines", "zhCN": "示例机器" },
  "ExampleCount": { "enUS": "{0} machines", "zhCN": "{0} 台机器" }
}
```

```csharp
var report = mod.Localization.LoadEmbedded(
    "ExampleMod.Locale.translations.json",
    fallback: "enUS",
    requiredLanguages: new[] { "enUS", "zhCN", "frFR" });
```

- 语言码沿用登记接口的解析规则：`zh-CN`、`zh_CN`、`zhCN`、`zh` 和数字 LCID 都能识别；同一词条里多个写法解析到同一 LCID 时，后面的译文生效并记 `DuplicateLanguage` 警告。
- `requiredLanguages` 中列出但缺失或为空的译文会用 `fallback` 的文本补齐，并记 `MissingTranslation` 警告；回退文本也不存在时记 `MissingFallback` 错误，该语言不登记，其余语言照常登记。
- 词条没有可登记译文、键为空或 JSON 解析失败时记错误；JSON 重复键和重复语言键在解析阶段报错，错误信息带偏移量。
- 每个词条登记前检查格式花括号：`{{` 和 `}}` 视为转义文本，`{0}`、`{0,5}`、`{0:N2}` 视为占位符；花括号配对不合法记 `MalformedFormat` 警告，占位符集合与参考语言（回退语言，没有时取第一个译文）不一致记 `PlaceholderMismatch` 警告。
- `TranslationTableReport` 返回 `EntryCount`、`RegisteredEntryCount`、`RegisteredTextCount`、`FallbackTextCount`、`SkippedEntryCount`、`WarningCount`、`ErrorCount`、`Succeeded` 和 `Issues` 明细；每条 `TranslationTableIssue` 带级别、类别、键、语言和说明。
- 加载成功后，同一来源（同程序集的同名嵌入资源、同一文件路径，或 `LoadTable` 的相同内容 / 相同 `source` 标识）重复调用只登记一次，第二次返回 `AlreadyLoaded = true` 且不重复登记；去重按所属模组 GUID 区分。加载报错时保留已登记的有效条目，修正后可重试。
- 文件读取和字典加载与嵌入资源共用同一套校验和回退规则；`mod.Localization.LoadFile` 的相对路径按模组资源根解析。见 [嵌入翻译示例](Examples/EmbeddedTranslation.md)。

## 功能：玩家 locale 文件覆盖

玩家、翻译者或整合包作者可以在 BepInEx config 目录下创建：

```text
DSPCore/Locales/locale-zh-CN.tsv
DSPCore/Locales/locale-ru-RU.tsv
```

文件每行一条翻译，格式是 `key<TAB>value`：

```text
# 注释行会被忽略
ExampleMachines	示例机器
ExampleDescription	第一行\n第二行
```

文件名中的语言码和登记接口使用相同的解析规则。DSPCore 启动时读取这些文件，修改后请重启游戏。玩家覆盖层优先级高于模组作者注册的同 key 同语言文本，所以它可以覆盖任意模组的翻译。空译文行（包括只有空白或仅换行的行）会被跳过并记录警告，不会覆盖已有译文。

## 调用后 DSPCore 会怎么处理

- 资源描述进入 registry 后可被统一路径解析和文件读取入口消费。
- `ModResourcePack` 会复用同一套资源路径规则，把相对路径解析到自己的 `RootPath` 下；嵌入资源名仍按 manifest resource name 原样传给 Icons。
- Icons 读取本地 PNG 或 AssetBundle 时会先尝试原始路径，找不到时再按图标 owner 的已注册资源根解析。
- 启动时会读取 `DSPCore/Locales/locale-*.tsv`，把玩家覆盖层登记到 DSPCore 自己的本地化索引。
- 本地化 key 会加入 DSP `Localization.namesIndexer`。
- 切换或应用语言时，DSPCore 会按当前语言 LCID 取出匹配条目，并写入 `Localization.strings`；如果玩家文件和作者注册了同一个 key，玩家文件优先。只覆盖原版键的某一种语言时，其余语言的原版译文保持不变。
- 为已加载的语言补入新键或更新已有键译文时，DSPCore 会同步刷新所有已加载语言的 `strings` / `floats` 数组和当前语言数组引用。缺少译文时显示键名，已有译文和玩家覆盖值会保留。
- `Translate(...)` / `TryTranslate(...)` 查询的是 DSPCore 自己的实时本地化索引，注册后立即可见，且同样优先返回玩家文件覆盖值。
- 如果语言字符串数组长度不足，DSPCore 会扩容对应 strings / floats 数组。

## 这个模块不负责什么

- 不加载图标 sprite；图标加载属于 Icons。
- 不创建 Proto 或 UI；它只提供资源和文本数据。
- `ItemIcon` 等 typed helper 只登记图标和目标绑定，不创建目标 Proto。
- 不自动处理同一个 key 的多模组冲突；作者注册层仍然后写入同语言同 key 的值覆盖先前文本，但玩家 locale 文件始终优先。
- 不在注册时验证资源路径是否真的存在；使用资源的功能块需要处理加载失败，`TryOpenRead(...)` / `TryReadBytes(...)` 会用返回值表示是否成功。
- 不会主动加载资源 DLL；`Pack(..., assembly: ...)` 只记录默认 assembly，资源 DLL 仍必须已经加载到当前 AppDomain。
- 不热重载玩家 locale 文件；修改翻译文件后需要重启游戏。
- 通过 `MountAssetBundle(...)` 挂载的 `AssetBundle` 可直接从返回的 `VirtualIconMount.Bundle` 获取句柄，或随时调用 `ModResources.TryGetAssetBundle(nameOrPath, out bundle)` / `mod.TryGetAssetBundle(...)` 按文件名、路径、包名或虚拟前缀复取，避免二次 `AssetBundle.LoadFromFile` 或遍历全局已加载包。按裸文件名或包名查找时，先挂载的模组保留该别名，其他模组不会静默覆盖它；包含非法路径字符的名称直接返回 `false`。
- 不决定玩法选曲时机、曲目分组或小节对齐；`AudioBank` 只提供嵌入音频加载、AudioSource 生命周期、淡入淡出和原版 BGM 恢复。

## 示例

- `Examples/ResourceRegistration.md`
- `Examples/ResourceRegistrationExample.cs`
- `Examples/EmbeddedAudio.md`
- `Examples/EmbeddedAudioExample.cs`
- `Examples/EmbeddedTranslation.md`
- `Examples/EmbeddedTranslationExample.cs`
