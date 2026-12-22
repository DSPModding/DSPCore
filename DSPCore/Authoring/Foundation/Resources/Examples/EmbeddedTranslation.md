# 嵌入翻译 / Embedded translations

在插件或已选的附属 DLL 内嵌入各语言的 UTF-8 JSON 文件。在 Awake 调用示例的 Load。用 LogicalName 固定清单名，设置 WithCulture 避免构建工具把语言文件移入卫星程序集。

Embed UTF-8 JSON files by language in the plugin or selected companion DLL. Call the example's Load in Awake. Set LogicalName to keep predictable manifest names and WithCulture to keep language files in the selected assembly.

```xml
<ItemGroup>
  <EmbeddedResource Include="Locale\*.json" LogicalName="Example.Locale.%(Filename)%(Extension)" WithCulture="false" />
</ItemGroup>
```

`Locale/zh-CN.json` 可写 `{"example.machine":"机器"}`。`Locale/en-US.json` can contain `{"example.machine":"Machine"}`.

`Load("Example.Locale")` 与 `Load("Example.Locale.")` 等效。每个文件按词条键索引。内存表则按词条和语言码分两层。占位符不一致会进入模组诊断。玩家的回退顺序决定缺译显示。

`Load("Example.Locale")` and `Load("Example.Locale.")` are equivalent. Each file maps keys directly to text. The in-memory table groups translations by key and language. Mod diagnostics report placeholder mismatches. Player fallback settings determine the text for missing languages.

[EmbeddedTranslationExample.cs](EmbeddedTranslationExample.cs)
