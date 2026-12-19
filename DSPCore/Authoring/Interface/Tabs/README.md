# 分页槽位

Tabs 模块让模组声明自定义页面，并取得可用于物品/配方 `GridIndex` 的 `TabSlot`。DSPCore 会把这些页面投射到当前已支持的原版 UI 表面。

## 这个模块带来什么便利

- 你不需要自己分配自定义 tab 编号，也不需要协调多个模组之间的页面编号冲突。
- 你不需要自己 clone 原版分类按钮、计算按钮位置或 hook 每个窗口的创建流程。
- 多个模组可以把分页声明交给同一个 `TabRegistry`；分页身份由 `OwnerModGuid` 和 `Id` 共同确定，不同模组的同名 `Id` 会得到独立槽位，同一个模组重复声明同一 `Id` 才会替换描述并保留原 `TabSlot`。
- 分页图标可以引用 Icons 模块的图标 ID，标题可以使用 DSP 本地化 key。
- DSPCore 会把分页点击转回原版 `OnTypeButtonClick` 流程，让按钮状态和原版分类逻辑保持一致。

## 功能：声明自定义页面

```csharp
TabSlot machinesTab = Tabs.AddTab(
    id: "example-machines",
    ownerModGuid: "com.example.my-mod",
    title: "ExampleMachines",
    iconId: "example-machines-icon",
    order: 100);
```

`Id` 应保持稳定；`OwnerModGuid` 用于归属；`Title` 通常写本地化 key；`IconId` 指向 Icons 中已注册的图标；`Order` 用于表达按钮显示排序。返回的 `TabSlot` 是页面槽位，不是物品/配方 `GridIndex`。

`CoreTabDescriptor` 仍可直接传给 `Tabs.AddTab(...)`，适合批量构造、配置驱动注册或需要先保存 descriptor 对象的高级路径。

## 功能：通过 ModContext 注册分页

`ModContext.AddTab(id, titleKey, iconIdOrAssetPath, order)` 会把当前上下文 `Guid` 作为分页归属。第三个参数可以是已注册图标 ID、虚拟资源路径（如 `Assets/...`）或本地图片路径；标题与图标参数反序时会按图标引用自动纠正。虚拟资源路径会直接注册带 `VirtualPath` 的图标，不会按本地 PNG 文件解析；只有本地图片路径才调用资源包的文件图标入口。空 `id`、null 标题或 null 图标参数会抛参数异常，而不是在运行时出现空引用。

```csharp
mod.AddTab("example-machines", "ExampleMachines", "Assets/Icons/example-machines.png", order: 100);
```

## 功能：把物品或配方放到页面格子

`GridIndex` 是 `ItemProto` / `RecipeProto` 自己的游戏原生格子字段。创建物品或配方时，用 `TabSlot`、行号和格子号生成 `GridIndex`：

```csharp
itemProto.GridIndex = ProtoRegistration.GetGridIndex(machinesTab, row: 1, index: 5);
recipeProto.GridIndex = ProtoRegistration.GetGridIndex(machinesTab, row: 1, index: 5);
```

如果不注册新页面，也可以继续用游戏原本的 tab 分类编号生成 `GridIndex`：

```csharp
itemProto.GridIndex = ProtoRegistration.GetGridIndex(tab: 1, row: 2, index: 3);
```

## 调用后 DSPCore 会怎么处理

- 注册阶段按 `OwnerModGuid` + `Id` 保存 descriptor；同一模组的同一 `Id` 后一次声明会替换前一次并保留已分配的 `TabSlot`，不同模组可以使用同名 `Id` 并各自获得槽位。无效描述（null 或空 `Id`/归属 GUID）会在 registry 入口抛参数异常且不修改已有快照。
- 新 `OwnerModGuid` + `Id` 会从 DSPCore 自定义页面范围分配新的 `TabSlot`。`TryGetSlot` 的短 `Id` 仅在唯一匹配时成功；出现跨模组重名时请使用 `ownerModGuid:id` 唯一标识查询。
- 创建按钮时，DSPCore 会按 `Order`、`Id` 和所属模组 GUID 排序；显示顺序不改变已分配的 `TabSlot` 值。
- `UIItemPicker`、`UIRecipePicker`、`UIReplicatorWindow`、`UISignalPicker` 和 `UISignalTagPicker` 创建时，DSPCore 会 clone 原版 type button，并为每个声明创建一个额外按钮。
- 分页注册表带有版本号；已创建的选择器在分页晚注册或替换后会在下一帧刷新按钮、标题和图标，无需重新打开窗口。
- 按钮标题会走 `.Translate()`；如果能通过 `IconId` 找到图标，DSPCore 会解析 sprite 并写入按钮 image。
- 点击自定义按钮时，DSPCore 会调用对应窗口的原版 `OnTypeButtonClick`，并在选择变化时刷新按钮可点击状态。

## 这个模块不负责什么

- 不直接注册物品或配方；物品/配方仍通过 ProtoRegistration 注册，并用自己的 `GridIndex` 指向页面里的格子。
- 不支持所有 DSP UI 表面；当前覆盖原版物品选择器、配方选择器、制造器窗口、信号选择器和标签图标选择器。
- 蓝图图标、描述图标和智能输入框图标等复用原版 signal/tag picker 的界面会受益。DSPCore 不按 GenesisBook、OrbitalRing、FE 等插件 GUID 跳过分页按钮注入；真正自建且不复用原版 picker 的第三方界面需要专门适配。
- 不创建图标或本地化；需要图标和文本时分别使用 Icons 与 Resources。

## 示例

- `Examples/TabRegistration.md`
- `Examples/TabRegistrationExample.cs`

## 拾取筛选器

`UILootFilter` 以 `-slot.Value` 表示自定义拾取页。分页切换、全选和全不选都按同一个 `GridIndex` 页码处理。只显示掉落设置时会隐藏新增按钮。
