# 挂载图标 / Mounting icons

在 Awake 选择合适的来源。DLL 的清单前缀可省略尾点，虚拟前缀必须以 `/` 结尾。可把挂载后的完整路径写入 `IconPath` 或传给 `Resources.Load<Sprite>`。

Choose a source in Awake. The manifest prefix accepts an optional trailing dot. The virtual prefix must end in `/`. Use the full mounted path for `IconPath` or `Resources.Load<Sprite>`.

| 来源 / Source | 文件 / File | 虚拟路径 / Virtual path |
| --- | --- | --- |
| DLL | `Example.Icons.machine.png` | `Assets/example/dll/machine` |
| AssetBundle | `assets/icons/machine.png` | `Assets/example/bundle/machine` |
| 本地目录 / Directory | `icons/machine.png` | `Assets/example/png/machine` |

[VirtualIconMountsExample.cs](VirtualIconMountsExample.cs) · [资源 DLL / Resource DLL](ResourceDllPackaging.md)
