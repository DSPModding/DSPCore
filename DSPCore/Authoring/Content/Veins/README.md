# 自定义矿脉（Veins）

Veins 模块让模组作者以声明式方式新增矿脉类型（`VeinProto`），无需自行编写 Preloader 或补丁星球矿脉生成循环、大型采矿机着色纹理与沙盒菜单。

## 这个模块带来什么便利

- **免手写矿脉生成上限 Transpiler**：DSPCore 统一替换 `PlanetAlgorithm` 及各子类 `GenerateVeins` 中硬编码的 `15`（原版矿脉数量上限），未注册自定义矿脉时保持原版 `15` 零行为变化。
- **星球与恒星详情页矿脉枚举同步**：DSPCore 把 `UIPlanetDetail.OnPlanetDataSet` 与 `UIStarDetail.OnStarDataSet` 中硬编码的 `15` 换成无锁运行时上限，自定义矿脉会直接出现在详情页的矿脉资源列表里。
- **自动扩容 `LDB.veins` 与连续槽位分配**：自动在 `15..63` 分配连续矿脉 ID（也可通过 `PreferredVeinId` 指定期望槽位、通过 `FixedVeinId` 强制占位），兼容原版 `EVeinType` 字节枚举与星球主题数组索引。
- **自动生成大矿机与矿石着色**：根据每个自定义矿脉的 `Color`，自动写入 `AnimData.state` 并合成 `_VeinColorTex` 纹理刷入大型采矿机（模型 `256`）与采矿圈（模型 `59`）。
- **沙盒工具自动挂载与防越界**：夹紧原版 `UISandboxMenu.StaticLoad` 循环上限防止 `veinProtos` 越界，并自动将 `ShowInSandbox = true` 的自定义矿脉填入沙盒工具空位。

登记时可传短键或本模组的 `modGuid:key`，空键或冒用其他模组前缀会被拒绝。省略归属查询短键时，多个模组同名会返回 `false`。已返回的编号可能已写入主题，因此固定编号遇到已分配的动态槽也会报冲突。允许回退时请用 `PreferredVeinId`。

## 修改原版矿脉颜色

在 `Awake()` 或数据阶段（最晚 `DataFinalFixes`）调用 `Veins.SetColor(EVeinType.Fractal, new Color32(110, 190, 235, 255));` 即可覆盖分形硅矿的颜色。DSPCore 在重建缓存时更新采矿机纹理和原版矿石材质的对应色槽。共用同一个模型的金伯利矿和分形硅矿可以分别设置颜色。

原版编号 1～14 可用，同一类型最后一次设置生效。只改色无需新增矿脉，也不会修改产物、分布或编号。新增矿脉用 `AddVein` 的 `color` 参数。

## 快速上手

```csharp
var mod = DspCore.Bind(this);

int aluminumVeinId = mod.AddVein(
    id: "aluminum",
    name: "铝矿脉",
    description: "富含铝矿的浅层矿脉",
    miningItemId: aluminumOreItemId,
    color: new Color32(140, 155, 170, 255),
    iconPath: "Assets/mymod/icons/vein-aluminum",
    miningTime: 60,
    miningEffect: 1,
    modelIndex: 1);

// 随后可在 PlanetThemes 中直接配置该矿脉在各星球主题上的分布：
mod.ModifyPlanetTheme(1, theme => theme.SetVeinDistribution(aluminumVeinId, spotCount: 2, veinCount: 1.0f, opacity: 1.0f));

// 需要硬占某个槽位时追加 fixedVeinId；与已分配的矿脉撞号会立即报错并指出双方归属：
int fixedSlotId = mod.AddVein("sulfur", "硫矿脉", "", 1102, new Color32(240, 220, 60, 255), fixedVeinId: 20);
```

## 边界

需要固定编号的模组在 `Awake` 调用 `Veins.ReserveFixed("mod.b", "salt", 15)`，把 `AddVein` 放到 `Data` 阶段。这样即使其他模组先注册动态矿脉，也会跳过 15。相同预留可重复，冲突立即报错。预留只占槽位，正式注册后才能查询和使用。已返回的编号始终保留，避免主题指向另一种矿。

- 自定义矿脉 ID 范围为 `15..63`（原版 `1..14` 保持不变）。
- 同一 `(OwnerModGuid, Id)` 重复注册会替换声明并保留首次分配的编号。后续 `PreferredVeinId` 会被忽略，指定不同的 `FixedVeinId` 会抛出 `InvalidOperationException`。`Configure` 修改编号时，DSPCore 会恢复已分配的编号并记录错误。
- `FixedVeinId`（或 `AddVein(..., fixedVeinId: ...)`）是硬占位：与已分配的矿脉撞号时立即抛出 `InvalidOperationException`，错误文本同时写出双方 `ownerModGuid:id`，DSPCore 不会把任何一方换到别的槽位。
- `PreferredVeinId` 保持原有回退语义：期望槽位被固定声明或先注册的期望声明占用时，自动落到下一个连续空槽，不报错；同一矿脉同时设置固定 ID 与期望 ID 时以固定 ID 为准。
- `Veins.GetActiveVeinTypeCount()` 无锁读取当前生效的矿脉类型上限（未注册自定义矿脉时为原版 `15`），适合每帧与 UI 热路径调用；`Veins.GetVeinTypeCount()` 与注册表快照一致。
- 注册和查询都会对归属与稳定键做 Trim；空键、缺失本地键和冒用他模组前缀的键会被拒绝，限定查询不会跨模组解析。未提供归属的短键在多个模组同名时返回 `false`。
- 动态槽位只跳过已占用的固定或动态槽位。固定 ID 先注册时会预留该槽位；如果动态 ID 已经返回并可能写入主题数组，后到的固定声明不能移动它，会以 `InvalidOperationException` 明确报出双方归属，这一顺序冲突无法在不破坏已返回引用的前提下自动化解。
- 自定义矿脉不会改写原版矿脉的 `AnimData.state`：未显式改色的原版矿脉保留类型状态，只有自定义矿脉或显式 `Veins.SetColor` 覆盖的类型才写入打包颜色。星球/恒星详情页的枚举上限改写会同时把 `MiningItem` 读取替换为空安全访问，固定编号之间的空槽不会触发空引用。
- 重建派生缓存时会在矿脉与主题修改器应用之后重算生产掩码，使新矿脉产出物品获得矿产位。
- `DSPCore.Preloader` 同时幂等补充了 `PlanetData.birthResourcePoint2..4` 字段，方便总改模组扩展初始星出生点矿脉。
