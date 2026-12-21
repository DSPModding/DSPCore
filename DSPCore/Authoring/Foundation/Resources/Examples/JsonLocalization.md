# 从模组 JSON 文件登记翻译 / Loading translations from JSON

在插件 `Awake` 中调用 `JsonLocalizationExample.Register(DspCore.Bind(this, ModKind.Standard, b => b.Assets("assets")))`。示例模组自行引用 Newtonsoft.Json，并将下面两个 UTF-8 文件放到插件旁的 `assets` 目录。DSPCore 接收解析后的字典，作者可以换用自己的解析器和文件结构。

Call `JsonLocalizationExample.Register(DspCore.Bind(this, ModKind.Standard, b => b.Assets("assets")))` in the plugin's `Awake`. The example mod references Newtonsoft.Json and ships these two UTF-8 files in `assets` next to the plugin. DSPCore accepts dictionaries, so you can choose your own parser and file format.

## `ru-RU.json`

```json
{ "example.machine": "Машина", "example.start": "Запуск" }
```

`mod.Resources.Text("ru-RU", russian)` 登记词条键到译文的字典。

`mod.Resources.Text("ru-RU", russian)` registers keys mapped to Russian text.

## `labels.json`

```json
{ "example.machine": { "zh-CN": "机器", "en-US": "Machine" } }
```

`mod.Resources.RegisterTranslations(table)` 的外层键是词条名。相同词条和语言以后登记的译文为准，玩家 TSV 覆盖优先。文件缺失或 JSON 格式错误会在示例的读取步骤抛出异常。

`mod.Resources.RegisterTranslations(table)` expects translation keys at the outer level. Later entries replace earlier values for the same key and language. Player TSV overrides take precedence. Missing files or malformed JSON throw during the example's read step.

[JsonLocalizationExample.cs](JsonLocalizationExample.cs)
