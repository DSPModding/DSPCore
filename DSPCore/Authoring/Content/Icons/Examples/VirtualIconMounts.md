# Mounting Icons / 挂载图标

在插件 `Awake` 中选择一种来源，并在对应位置放入示例图标。三个方法可以独立使用。资源 DLL 使用 `Example.Icons.machine.png` 作为 manifest 资源名。AB 包包含 `assets/icons/machine.png`，磁盘目录 `icons` 中放 `machine.png`。对应的虚拟路径末尾都是 `machine`，可以直接写入 `IconPath` 或传给原型构建器的 `.Icon(...)`。

Choose the sources you ship and call their methods in the plugin's `Awake`. Embed `Example.Icons.machine.png` in the resource DLL, include `assets/icons/machine.png` in the bundle, or place `machine.png` in the `icons` folder. Each virtual path ends in `machine` and can be used as a proto's `IconPath` or passed to the builder's `.Icon(...)` method.

[VirtualIconMountsExample.cs](VirtualIconMountsExample.cs)
