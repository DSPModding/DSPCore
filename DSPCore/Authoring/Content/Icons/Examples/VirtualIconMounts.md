# 为已有内容文件挂载图标 / Mount icons for existing content files

如果 JSON 中的 `IconPath` 已经是 `Assets/Example/chip`，在 `Awake` 导入文件前调用 `source.Mount("icons", "Assets/Example/")`。切换来源只换 `source` 声明，挂载语句和 JSON 都保持原样。虚拟前缀以 `/` 结尾。

If the JSON already uses `Assets/Example/chip`, call `source.Mount("icons", "Assets/Example/")` in `Awake` before importing it. Change only the source declaration. Keep the trailing slash on the virtual prefix.

| 来源 / Source | 位置 / Location | 来源内的图标 / Icon within the source |
| --- | --- | --- |
| DLL | 插件旁 / Beside the plugin DLL | `Example.Icons.dll` → 清单名 / Manifest name `icons.chip.png` |
| AssetBundle | 插件旁 / Beside the plugin DLL | `example.bundle` → `assets/icons/chip.png` |
| 本地开发 / Local development | `FromDirectory` 指定的目录 / Selected directory | `icons/chip.png` |

将 DLL 中的 PNG 作为嵌入资源，设置 `LogicalName` 为 `icons.chip.png`。代码直接声明原型时，使用 `source.Path("icons/chip")` 即可。发行包平铺插件和所选资源文件，无需另附图标目录。

Embed the PNG in the DLL with `LogicalName` set to `icons.chip.png`. For protos declared in code, use `source.Path("icons/chip")`. Ship the plugin and the chosen resource file side by side. No separate icon directory is needed.

[VirtualIconMountsExample.cs](VirtualIconMountsExample.cs) · [资源 DLL / Resource DLL](ResourceDllPackaging.md)
