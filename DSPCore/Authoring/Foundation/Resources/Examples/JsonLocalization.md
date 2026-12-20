# 从模组 JSON 文件登记翻译 / Loading translations from JSON

在插件 `Awake` 中调用 `JsonLocalizationExample.Register(DspCore.Bind(this, ModKind.Standard, "assets"))`。示例模组自行引用 Newtonsoft.Json，并将下面两个 UTF-8 文件放到插件旁的 `assets` 目录。DSPCore 接收解析后的字典，作者可以换用自己的解析器和文件结构。

Call `JsonLocalizationExample.Register(DspCore.Bind(this, ModKind.Standard, "assets"))` in the plugin's `Awake`. The example mod references Newtonsoft.Json and ships these two UTF-8 files in `assets` next to the plugin. DSPCore accepts dictionaries, so you can choose your own parser and file format.

## `ru-RU.json`

```json
{ "example.machine": "Машина", "example.start": "Запуск" }
```

`RegisterLanguage` 读取键到译文的字典。已有 `ModContext` 时，也可以用 `mod.Text("ru-RU", russian)` 登记同一份字典。

`RegisterLanguage` accepts keys mapped to translated text. With a `ModContext`, `mod.Text("ru-RU", russian)` registers the same dictionary.

## `labels.json`

```json
{ "example.machine": { "zh-CN": "机器", "en-US": "Machine" } }
```

`RegisterAll` 的外层键是词条名。相同词条和语言以后登记的译文为准，玩家 TSV 覆盖优先。文件缺失或 JSON 格式错误会在示例的读取步骤抛出异常。

`RegisterAll` expects translation keys at the outer level. Later entries replace earlier values for the same key and language. Player TSV overrides take precedence. Missing files or malformed JSON throw during the example's read step.

[JsonLocalizationExample.cs](JsonLocalizationExample.cs)
