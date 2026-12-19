# 图标

Icons 模块让模组用稳定 ID 注册图标资源，并在 Proto 缓存重建后把图标应用到目标物品、配方、科技或信号。没有独立图标的建筑模型和配方会继承物品图标。单个目标解析失败时跳过该绑定，资源加载失败时继续尝试备用图标。

## 功能：设置传送带货物材质

用 `item.SetCargoIconDesc(material)` 或流式构建器的 `.CargoIconDesc(material)` 传入 `IconToolNew.IconDesc`，可设置传送带货物的完整材质。旧的 `SetCargoColors(face, side)` / `.CargoColors(face, side)` 仍只设置正面和侧面颜色，并保留原有默认材质参数。

```csharp
var cargo = new IconToolNew.IconDesc
{
    faceColor = face,
    sideColor = side,
    faceEmission = new Color(0f, 0f, 0f, 1f),
    sideEmission = new Color(0f, 0f, 0f, 1f),
    iconEmission = new Color(0.2f, 0.2f, 0.2f, 1f),
    reserved0 = default,
    reserved1 = default,
    metallic = 0.8f,
    smoothness = 0.5f,
    solidAlpha = 1f,
    iconAlpha = 1f,
    iconVari = 0f,
    liquidity = 0f
};

itemProto.SetCargoIconDesc(cargo);
Icons.RegisterCargoIconDesc(9554, cargo);
data.CreateItem("chip").CargoIconDesc(cargo).StackSize(100);
```

原版 `IconSet` 为每个图标在 `itemDescArr` 中保留 40 个浮点数，顺序依次为七组 RGBA：`faceColor`、`sideColor`、`faceEmission`、`sideEmission`、`iconEmission`、`reserved0`、`reserved1`，随后是 `metallic`、`smoothness`、`solidAlpha`、`iconAlpha`、`iconVari`、`liquidity` 和 `prop0` 到 `prop5`。`IconToolNew.IconDesc` 的 `name`、`id`、`texture` 和 `commit` 不参与图集写入。

调用时复制材质字段，之后修改传入对象不会改变已登记结果；同一物品多次设置以最后一次为准，可在分配最终物品编号前调用。图集创建时会按最终物品编号把材质写入 `IconSet`，不会修改图标贴图像素或创建物品原型。`SetCargoColors` 的默认结果为 `faceEmission`/`sideEmission` 黑色且 alpha 为 1、`iconEmission` 为 `(0.2, 0.2, 0.2, 1)`、`metallic` 0.8、`smoothness` 0.5、`solidAlpha` 与 `iconAlpha` 为 1，其余材质项保留图集中的值。

## 这个模块带来什么便利

- 你不需要在每个功能块里重复写 PNG 加载、Unity Resources / AssetBundle 加载、sprite 缓存和 fallback 逻辑。
- 如果同一模组有统一资源根，可以通过 `ModResources.Pack(...)` 注册图标，避免每次重复传 `ownerModGuid` 和路径前缀。
- 目标类型明确时，可以用 `pack.ItemIcon(...)`、`RecipeIcon(...)`、`TechIcon(...)` 或 `SignalIcon(...)`，不再重复写 `ProtoKind`。当前游戏的 `TutorialProto` 没有图标字段，`TutorialIcon(...)` 可登记资源，但不会修改教程显示。
- 其他模块可以用稳定 `IconId` 引用图标，而不是直接依赖文件路径。
- 图标可以声明目标 Proto，DSPCore 会在运行时解析目标并写入 `_iconSprite`。
- 加载失败和目标缺失会写日志，不需要每个模组自己加同样的诊断。

## 功能：用资源包注册共享图标

```csharp
var pack = ModResources.Pack(
    ownerModGuid: "com.example.my-mod",
    rootPath: "assets/icons",
    assembly: typeof(MyPlugin).Assembly);

pack.IconFromFile("example-file-icon", "example-icon.png", fallbackIconId: "default-machine");
pack.IconFromEmbedded("example-embedded-icon", "ExampleMod.Assets.example-icon.png");
pack.IconFromAssetBundle("example-bundle-icon", "example-icons", "example-machine");
pack.ItemIcon("example-machine", "example-machine.png", itemId: 9554);
```

资源包会通过 Resources 的统一路径规则把相对路径拼到 `RootPath` 下，例如 `"example-machine.png"` 会解析为 `"assets/icons/example-machine.png"`。`ItemIcon` / `RecipeIcon` 等 typed helper 会自动选择目标 `ProtoKind`。嵌入资源名不拼接 root，因为它必须是 assembly 的 manifest resource name。

## 功能：注册独立共享图标

```csharp
Icons.FromResources(
    id: "example-icon",
    ownerModGuid: "com.example.my-mod",
    resourcesPath: "icons/example-icon");

Icons.FromFile(
    id: "example-file-icon",
    ownerModGuid: "com.example.my-mod",
    filePath: "assets/example-icon.png",
    fallbackIconId: "example-icon");

Icons.FromEmbedded(
    id: "example-embedded-icon",
    ownerModGuid: "com.example.my-mod",
    assembly: typeof(MyPlugin).Assembly,
    resourceName: "ExampleMod.Assets.example-icon.png");

Icons.FromAssetBundle(
    id: "example-bundle-icon",
    ownerModGuid: "com.example.my-mod",
    bundlePath: "assets/example-icons",
    assetName: "example-machine");
```

`AssetPath` 可以是 Unity `Resources` sprite 路径、本地 PNG 文件路径，也可以通过 `FromEmbedded` 指向已加载程序集里的嵌入 PNG，或通过 `FromAssetBundle` 指向 AssetBundle 内的 `Sprite` / `Texture2D`。`Id` 应保持稳定，供 Tabs、ProtoRegistration 或你的模块代码引用。

## 虚拟路径与独立资源 DLL

资源 DLL、AssetBundle 和本地 PNG 目录都能挂载成虚拟 `Resources` 路径，例如 `Assets/example/icons/machine`。挂载后可以直接设置原型的 `IconPath`，也可以把同样的路径传给物品、配方或科技构建器的 `.Icon(...)`。若先调用 `.Icon(...)` 再挂载对应虚拟图标，挂载完成后会回写到原型的 `IconPath`。虚拟路径和挂载前缀按大小写不敏感匹配；只提供 `Texture2D` 的图标在查找时会包装成缓存的 `Sprite`。[挂载方法与路径规则](../../Foundation/Resources/README.md#虚拟图标路径)

只用 DLL 里的一张图时，可以用 `Icons.FromAssemblyFile(...)` 注册共享图标，或用 `Icons.BindAssemblyFileToProto(...)` 直接绑定目标。对单个 AssetBundle 或已加载程序集的图标，三个构建器都提供 `.IconFromAssetBundle(bundlePath, assetName)` 和 `.IconFromEmbedded(assembly, resourceName)`。

PNG 会转换成带 mipmap 的 `ARGB32` 纹理，使用双线性过滤和 Clamp 边界。AB 包使用导入时的纹理格式和尺寸。

## 自动图集扩容与格式归一（突破 625 图标上限）

原版 `IconSet` 将所有物品、矿脉、配方、科技和信号图标塞进固定的 `25×25`（625 格，`2000×2000`）图集，多模组组合极易触发 `图标图集空间不足！`，迫使模组屏蔽科技图标或覆写 `IconSet.Create()`；同时 `Graphics.CopyTexture` 对 BC7 压缩贴图或非 `80×80` 尺寸贴图会报 Unity 错误。

DSPCore 在底层接管 `IconSet.Create()` 并提供全自动扩容：

- **零丢弃动态扩容**：唯一图标数 ≤ 624 时保持原版 `25×25` 零额外开销；超出时自动按需扩容至 `32×32`（1,024 格）、`40×40`（1,600 格）、`50×50`（2,500 格）或 `64×64`（4,096 格），同步扩展 `itemDescArr` / `itemIconDescBuffer`、`TextIconMapping` UV、7 处原版 UI 网格 `_Grid` 参数，并在内存中自动补丁 8 个 3D 世界图集着色器（货物/垃圾/建筑标志/告警/标记/物流机船），**无需再屏蔽任何科技或配方图标**。
- **格式与尺寸自动归一**：对非 `ARGB32`（如 BC7/DXT5）或非 `80×80` 的图标自动通过临时 `RenderTexture` 采样拷贝进图集，消除 `Graphics.CopyTexture` 报错。
- **只读诊断属性**：作者可通过 `Icons.AtlasGridCount`、`Icons.AtlasCapacity` 与 `Icons.AtlasUsedCount` 查询当前运行时的图集规格与占用量。

## 功能：把图标应用到目标 Proto

如果 descriptor 指定了 `TargetKind` 和 `TargetProtoId`，DSPCore 会尝试把解析出的 sprite 写到目标 Proto：

```csharp
Icons.BindToProto(
    id: "example-item-icon",
    ownerModGuid: "com.example.my-mod",
    assetPath: "assets/example-item.png",
    targetKind: ProtoKind.Item,
    targetProtoId: 9554,
    fallbackIconId: "example-icon");
```

资源包上的 typed helper 是这个高级入口的短写：`pack.ItemIcon(...)` 等价于复用 pack 的 owner/root，并把 `targetKind` 固定为 `ProtoKind.Item`。

## 调用后 DSPCore 会怎么处理

- 注册阶段只保存图标 descriptor；同一模组重复注册同一个 `Id` 会覆盖前一次，其他模组占用同一 `Id` 会抛出 `InvalidOperationException`，空 `Id` 或空 `OwnerModGuid` 会被拒绝。
- `ModResourcePack` 的单图标入口会补齐 owner 和相对路径，并注册普通 `IconDescriptor`。
- 图标解析会识别 `embedded://` 和 `assetbundle://` 内部路径；普通路径先尝试 `Resources.Load<Sprite>`，再尝试 `Resources.Load<Texture2D>` 并包装成 `Sprite`，最后按文件路径读取 PNG。
- 本地 PNG 和 AssetBundle 路径会通过 `DspCore.Resources` 解析：先尝试原路径，找不到时再按图标 owner 已登记的资源根查找。
- `FromEmbedded` 使用内部 `embedded://` 路径约定，运行时会在当前 AppDomain 已加载 assembly 中读取 manifest resource stream。
- `FromAssetBundle` 使用内部 `assetbundle://` 路径约定，运行时会缓存 AssetBundle，并按资源名加载 `Sprite`，找不到时尝试 `Texture2D` 并包装成 `Sprite`。
- 主图标加载失败时，DSPCore 会沿 `FallbackIconId` 查找可用图标。遇到循环引用时停止查找并记录警告。
- 替换图标声明或重新挂载虚拟路径后，下次解析会使用新来源。已绑定的 `Sprite` 需重新绑定才会更新。
- Proto 派生缓存重建时，DSPCore 会处理带目标 Proto 的图标并写入目标 `_iconSprite`。

## 这个模块不负责什么

- 不创建 Proto；目标物品、配方、科技等必须已经存在。
- 不负责本地化文本；文本属于 Resources。
- 不保证未登记资源根的外部 PNG 路径跨机器稳定；发布模组时应使用确定的资源路径或先通过 `ModResources.Root(...)` / `ModResources.Pack(...)` 登记资源根。
- 嵌入资源和 AssetBundle 的 typed 绑定暂未单独展开；复杂来源继续使用 `BindEmbeddedIconToProto(...)` 或 `BindAssetBundleIconToProto(...)`。
- 不负责卸载 AssetBundle；如果需要更细的生命周期控制，模组应自己管理独立 bundle。
- 不替你处理图标尺寸、美术风格或透明边缘。

## 示例

- `Examples/IconSetRegistration.md`
- `Examples/IconSetRegistrationExample.cs`
- [挂载 DLL、AB 包和目录](Examples/VirtualIconMounts.md)
