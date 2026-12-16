# 嵌入 JSON 翻译表 / Embedded JSON Translation Tables

本场景用于把两层级 JSON 翻译表作为嵌入资源或随模组分发，一次性完成解析、语言别名解析、缺失回退、格式校验和登记。

Use this scenario to ship a two-level JSON translation table as an embedded resource or mod file and complete parsing, language-alias resolution, missing-text fallback, format validation, and registration in one call.

## 适用时机

- 模组把翻译表和插件 DLL 一起分发，希望像 `Resources` 图标一样按 manifest 资源名读取。
- 同一批词条要覆盖多种语言，并且作者希望缺失语言自动回退到英文，同时拿到可检查的统计与问题明细。
- 不想为了翻译表给模组引入第三方 JSON 库。

## 关键参数

- `resourceName`：嵌入资源的 manifest 名称，例如 `ExampleMod.Locale.translations.json`，不是文件路径。
- `assembly`：提供资源的程序集；`mod.Localization.LoadEmbedded` 默认使用模组程序集，`LocalizationTable.LoadEmbedded` 默认使用调用方程序集。
- `fallback`：缺失译文时使用的语言代码，默认 `enUS`。
- `requiredLanguages`：必须提供的语言代码集合；缺失或为空的译文用 `fallback` 文本补齐，并记 `MissingTranslation` 警告。
- `ownerModGuid`：`LocalizationTable` 静态重载的所属模组 GUID；`mod.Localization` 自动带入模组 GUID。
- `source`：`LoadTable` 的可选来源标识，用于报告 `Source` 和重复调用去重。

## JSON 结构

外层键是词条键，内层是语言码到译文的映射；不支持第三层或非字符串值。

```json
{
  "ExampleMachines": { "enUS": "Example Machines", "zhCN": "示例机器", "ja-JP": "示例機械" },
  "ExampleCount": { "enUS": "{0} machines", "zhCN": "{0} 台机器" }
}
```

## 运行时前提

- 在插件 `Awake` 阶段调用，和其他本地化登记一样在原型加载前完成。
- 嵌入资源已包含在程序集清单里；资源名拼写与 manifest 名称一致。
- 需要回退的语言在词条中确实有非空译文；没有回退文本时，缺失语言记 `MissingFallback` 错误并跳过该语言。

## 校验与统计

- 语言码支持 `zh-CN`、`zh_CN`、`zhCN`、`zh` 和数字 LCID 等写法；同一词条里多个写法解析到同一 LCID 时，后面的译文生效并记 `DuplicateLanguage` 警告。
- 格式校验把 `{{` / `}}` 视为转义文本，把 `{0}`、`{0,5}`、`{0:N2}` 视为占位符；花括号配对不合法记 `MalformedFormat` 警告，占位符集合与参考语言不一致记 `PlaceholderMismatch` 警告。
- `TranslationTableReport` 提供 `EntryCount`、`RegisteredEntryCount`、`RegisteredTextCount`、`FallbackTextCount`、`SkippedEntryCount`、`WarningCount`、`ErrorCount`、`Succeeded` 和 `Issues` 明细。
- 同一来源重复调用只登记一次，第二次返回 `AlreadyLoaded = true`；去重按所属模组 GUID 区分。

## 常见误用

- 不要把 JSON 写成三层对象或把译文写成数字、数组，解析器只接受两层字符串表。
- 不要指望 `LoadTable` 在内容相同但顺序不同的两份表之间去重；需要稳定去重时传入相同的 `source`。
- 不要在 `LoadEmbedded` 返回 `Succeeded = false` 后继续假设文本已经登记；错误词条会被跳过，其他词条仍按规则登记。
- 不要把玩家覆盖写进 JSON 翻译表；玩家覆盖使用 `DSPCore/Locales/locale-*.tsv`。

代码示例见 `EmbeddedTranslationExample.cs`，接入方式见 `../README.md`。
