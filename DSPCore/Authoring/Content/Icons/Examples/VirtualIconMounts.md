# Mounting Icons / 挂载图标

在插件 `Awake` 中选择一种来源挂载图标，三个方法可独立使用：
- **纯资源 DLL（推荐用于 Thunderstore 发布）**：`Example.Icons.machine.png` 挂载为 `Assets/example/dll/machine`；完整的纯图片 `.csproj` 模板与 Thunderstore 平铺打包说明见 [ResourceDllPackaging.md](ResourceDllPackaging.md)。
- **AssetBundle**：`assets/icons/machine.png` 挂载为 `Assets/example/bundle/machine`。
- **本地目录**：`icons/machine.png` 挂载为 `Assets/example/png/machine`。

挂载后虚拟路径末尾均为 `machine`，可直接写入 `IconPath`、传给原型构建器 `.Icon(...)` 或直接通过 `Resources.Load<Sprite>(...)` 读取。

Choose the icon source you ship and mount it in `Awake`. For Thunderstore packages (where zip files flatten directories), packaging PNGs into a pure resource DLL is strongly recommended — see [ResourceDllPackaging.md](ResourceDllPackaging.md) for a ready-to-copy `.csproj` template.

[VirtualIconMountsExample.cs](VirtualIconMountsExample.cs)
