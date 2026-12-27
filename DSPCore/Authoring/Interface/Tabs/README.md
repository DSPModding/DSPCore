# 分页槽位

Tabs 模块让模组声明自定义页面，并取得可用于物品/配方 `GridIndex` 的 `TabSlot`。DSPCore 会把这些页面投射到当前已支持的原版 UI 表面。

## 这个模块带来什么便利

- 你不需要自己分配自定义 tab 编号，也不需要协调多个模组之间的页面编号冲突。
- 你不需要自己 clone 原版分类按钮、计算按钮位置或 hook 每个窗口的创建流程。
- 多个模组可以把分页声明交给同一个分页注册表；分页身份由 `OwnerModGuid` 和 `Id` 共同确定，不同模组的同名 `Id` 会得到独立槽位，同一个模组重复声明同一 `Id` 才会替换描述并保留原 `TabSlot`。
- 传入标题翻译键，图标可选用挂载路径、原版图标路径或资源根下的 PNG。
- DSPCore 会把分页点击转回原版 `OnTypeButtonClick` 流程，让按钮状态和原版分类逻辑保持一致。

## 功能：声明自定义页面

```csharp
TabSlot machinesTab = mod.RegisterTab(
    id: "example-machines",
    titleKey: "ExampleMachines",
    iconPath: "Assets/Example/machines");
```

`id` 是不含冒号的稳定本地标识，归属由 `mod` 提供。保留返回的 `TabSlot`，需要游戏分类编号时读取 `machinesTab.Value`。跨模组查询用 `TabSlot.TryGet("other.mod:machines", out var tab)`，只匹配指定模组。短 ID 仅在全局唯一时可用。

`Value` 只代表本次运行的页码。保存布局时记录分页身份、行和列，加载时重新取槽位。其他模组可能稍后才登记分页。可选联动可在 `ModifyProtos` 按限定键查询，命中后再移动已有物品。物品与分页可以分属不同模组。

```csharp
mod.ModifyProtos(data =>
{
    if (TabSlot.TryGet("other.mod:machines", out var page))
        data.GetItem(2303).SetGridIndex(page, 1, 5);
});
```

## 复用科技图标

复用原版科技图标时，在 `mod.CreateProtos` 阶段读取科技的 `IconPath`。下面使用 `zh-CN` 版 `Vanilla.cs` 模板。分页登记时复制当前路径。

```csharp
mod.CreateProtos(data =>
{
    mod.RegisterTab("FE.Tab", "分馏页面", data.GetTech(Vanilla.Tech.重氢分馏).IconPath);
});
```

第三个参数可省略，留空时只提供标题。本地文件相对模组资源根解析。第二个参数始终是标题，第三个参数始终是图标。`id` 为空白或含冒号、标题或图标为 `null` 时会抛出参数异常。

## 功能：把物品或配方放到页面格子

`GridIndex` 是 `ItemProto` / `RecipeProto` 自己的游戏原生格子字段。创建物品或配方时，用 `TabSlot`、行号和格子号生成 `GridIndex`：

```csharp
itemProto.GridIndex = machinesTab.GridIndex(row: 1, index: 5);
recipeProto.GridIndex = machinesTab.GridIndex(row: 1, index: 5);
```

原版页只接受 1 或 2。所有页面的行号范围为 1–9，列号范围为 1–99。

```csharp
itemProto.GridIndex = TabSlot.Vanilla(1).GridIndex(row: 2, index: 3);
```

## 调用后 DSPCore 会怎么处理

- 注册阶段按 `OwnerModGuid` + `Id` 保存 descriptor；同一模组的同一 `Id` 后一次声明会替换前一次并保留已分配的 `TabSlot`，不同模组可以使用同名 `Id` 并各自获得槽位。无效描述（null 或空 `Id`/归属 GUID）会在 registry 入口抛参数异常且不修改已有快照。
- 新 `OwnerModGuid` + `Id` 会从 DSPCore 自定义页面范围分配新的 `TabSlot`。`TabSlot.TryGet` 的短 `Id` 仅在唯一匹配时成功；本模组保留返回的槽位，查询其他模组的同名分页时使用 `ownerModGuid:id`。
- 按钮按分页首次注册顺序显示。更新分页保留原位置，接管旧库分页时保留原槽位。
- `UIItemPicker`、`UIRecipePicker`、`UIReplicatorWindow`、`UISignalPicker` 和 `UISignalTagPicker` 创建时，DSPCore 会 clone 原版 type button，并为每个声明创建一个额外按钮。
- 分页注册表带有版本号；已创建的选择器在分页晚注册或替换后会在下一帧刷新按钮、标题和图标，无需重新打开窗口。
- 按钮翻译 `titleKey`，图标可用时一并显示。
- 点击自定义按钮时，DSPCore 会调用对应窗口的原版 `OnTypeButtonClick`，并在选择变化时刷新按钮可点击状态。

## 这个模块不负责什么

- 不直接注册物品或配方；物品/配方仍通过 `mod.CreateProtos(...)` 注册，并用自己的 `GridIndex` 指向页面里的格子。
- 不支持所有 DSP UI 表面；当前覆盖原版物品选择器、配方选择器、制造器窗口、信号选择器和标签图标选择器。
- 蓝图图标、描述图标和智能输入框图标等复用原版 signal/tag picker 的界面会受益。DSPCore 不按 GenesisBook、OrbitalRing、FE 等插件 GUID 跳过分页按钮注入；真正自建且不复用原版 picker 的第三方界面需要专门适配。
- 不创建图标或本地化；需要图标和文本时分别使用 Icons 与 Resources。

## 示例

- `Examples/TabRegistration.md`
- `Examples/TabRegistrationExample.cs`

## 拾取筛选器

`UILootFilter` 以 `-slot.Value` 表示自定义拾取页。分页切换、全选和全不选都按同一个 `GridIndex` 页码处理。只显示掉落设置时会隐藏新增按钮。
