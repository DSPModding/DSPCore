# 嵌入翻译 / Embedded translations

在插件内嵌入各语言的 UTF-8 JSON 文件。插件在 Awake 绑定后调用 `RegisterTranslations()`。用 LogicalName 固定清单名，设置 WithCulture 避免构建工具把语言文件移入卫星程序集。

Embed UTF-8 JSON files by language in the plugin. The plugin calls `RegisterTranslations()` after binding in Awake. Set LogicalName to keep predictable manifest names and WithCulture to keep language files in that assembly.

```xml
<ItemGroup>
  <EmbeddedResource Include="Locale\*.json" LogicalName="Example.Locale.%(Filename)%(Extension)" WithCulture="false" />
</ItemGroup>
```

`Locale/zh-CN.json` 可写 `{"example.machine":"机器"}`。`Locale/en-US.json` can contain `{"example.machine":"Machine"}`.

`Load("Example.Locale")` 与 `Load("Example.Locale.")` 等效。每个文件按词条键索引。少量译文直接调用 `mod.Localization.Add("电磁奖券", en: "Electromagnetic Ticket", ja: "電磁チケット")`，批量仍可用 `LoadTable`。占位符不一致会进入模组诊断。当前语言缺译时显示原键。

`Load("Example.Locale")` and `Load("Example.Locale.")` are equivalent. Each file maps keys directly to text. Use `mod.Localization.Add("电磁奖券", en: "Electromagnetic Ticket", ja: "電磁チケット")` for a few translations or use `LoadTable` for batches. Mod diagnostics report placeholder mismatches. Missing translations display the original key.

[EmbeddedTranslationExample.cs](EmbeddedTranslationExample.cs)
