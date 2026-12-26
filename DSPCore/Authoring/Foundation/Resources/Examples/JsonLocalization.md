# 本地 JSON / Local JSON

在 Awake 中先调用 `mod.Resources.SetRootDirectory("assets")`，再调用 `JsonLocalizationExample.Register(mod)`。在 assets 下放置这两个 UTF-8 文件，DSPCore 会自动解析。

Call `mod.Resources.SetRootDirectory("assets")` and then `JsonLocalizationExample.Register(mod)` in Awake. DSPCore reads these two UTF-8 files under assets with its built-in parser.

| 文件 / File | 内容 / Contents |
| --- | --- |
| Languages/ru-RU.json | `{"example.machine":"Машина","example.start":"Запуск"}` |
| labels.json | `{"example.machine":{"zh-CN":"机器","en-US":"Machine"}}` |

目录里的每个语言文件使用一层词典。单独加载的文件使用两层词典。解析失败时查看模组诊断，修正后可重试。后登记的同键同语言译文生效，玩家 TSV 覆盖优先。

Use a flat dictionary for each language in the directory and a two-level dictionary for the standalone file. Check mod diagnostics on parsing errors and retry after correcting the file. Later entries replace earlier values for the same key and language. Player TSV overrides take precedence.

[JsonLocalizationExample.cs](JsonLocalizationExample.cs)
