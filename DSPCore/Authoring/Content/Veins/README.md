# 自定义矿脉（Veins）

Veins 模块让模组作者以声明式方式新增矿脉类型（`VeinProto`），无需自行编写 Preloader 或补丁星球矿脉生成循环、大型采矿机着色纹理与沙盒菜单。

## 这个模块带来什么便利

- **免手写矿脉生成上限 Transpiler**：DSPCore 统一替换 `PlanetAlgorithm` 及各子类 `GenerateVeins` 中硬编码的 `15`（原版矿脉数量上限），未注册自定义矿脉时保持原版 `15` 零行为变化。
- **星球与恒星详情页矿脉枚举同步**：DSPCore 把 `UIPlanetDetail.OnPlanetDataSet` 与 `UIStarDetail.OnStarDataSet` 中硬编码的 `15` 换成无锁运行时上限，自定义矿脉会直接出现在详情页的矿脉资源列表里。
- **自动扩容 `LDB.veins`**。`mod.AddVein` 根据绑定的模组和本地键自动分配 `15..63` 中的空槽，无需选号或预留。
- **自动生成大矿机与矿石着色**：根据每个自定义矿脉的 `Color`，自动写入 `AnimData.state` 并合成 `_VeinColorTex` 纹理刷入大型采矿机（模型 `256`）与采矿圈（模型 `59`）。
- **沙盒工具自动挂载与防越界**：夹紧原版 `UISandboxMenu.StaticLoad` 循环上限防止 `veinProtos` 越界，并自动将 `ShowInSandbox = true` 的自定义矿脉填入沙盒工具空位。

登记时传本地短键，用 `mod.TryGetVeinId("aluminum", out var id)` 查询，空键或冒用其他模组前缀会被拒绝。省略归属查询短键时，多个模组同名会返回 `false`。已返回的编号可能已写入主题，因此固定编号遇到已分配的动态槽也会报冲突。允许回退时请用 `PreferredVeinId`。

## 存档与加载顺序

DSPCore 把分配结果写入配置目录的 `DSPCore/StableProtoIds.tsv`。同一配置下改变注册顺序会复用旧编号。历史记录继续占位，最多可容纳 49 个自定义矿脉身份。保持本地键稳定，迁移配置时一起复制该文件。

存档快照记录已投射的矿脉。读档前若发现矿脉缺失或编号变化，DSPCore 会列出相关身份并拒绝读档。仅新增矿脉不影响旧身份。没有矿脉身份记录的旧存档仍按原编号读取，首次升级请保留原模组和注册顺序。

主菜单会显示同一原版矿脉的冲突及双方来源。新游戏、继续或读档时会再次提示并阻止进入。

## 修改原版矿脉颜色

在 `Awake()` 或数据阶段（最晚 `DataFinalFixes`）调用 `mod.SetVeinColor(EVeinType.Fractal, new Color32(110, 190, 235, 255));` 即可覆盖分形硅矿的颜色。DSPCore 在重建缓存时更新采矿机纹理和原版矿石材质的对应色槽。共用同一个模型的金伯利矿和分形硅矿可以分别设置颜色。

原版编号 1～14 可用，同一模组重复设置以最后一次为准，两个模组修改同一原版矿脉时会提示双方并阻止进入游戏。只改色无需新增矿脉，也不会修改产物、分布或编号。新增矿脉用 `AddVein` 的 `color` 参数。

## 快速上手

```csharp
var mod = DspCore.Bind(this, ModKind.Standard);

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

```

## 边界

把 `mod.AddVein(...)` 返回的编号传给主题配置，后续按本地键查询。

- 自定义矿脉 ID 范围为 `15..63`（原版 `1..14` 保持不变）。
- 同一 `(OwnerModGuid, Id)` 重复注册会替换声明并保留首次分配的编号。后续 `PreferredVeinId` 会被忽略，指定不同的 `FixedVeinId` 会抛出 `InvalidOperationException`。`Configure` 修改编号时，DSPCore 会恢复已分配的编号并记录错误。
- 旧调用可继续使用 `FixedVeinId` 或 `PreferredVeinId`。固定编号与已有分配冲突时抛出 `InvalidOperationException`。首次分配优先使用固定编号，其次是可用的期望编号，最后取首个空槽。已有记录优先于期望编号。
- `Veins.GetActiveVeinTypeCount()` 无锁读取当前生效的矿脉类型上限（未注册自定义矿脉时为原版 `15`），适合每帧与 UI 热路径调用；`Veins.GetVeinTypeCount()` 与注册表快照一致。
- 注册和查询都会对归属与稳定键做 Trim；空键、缺失本地键和冒用他模组前缀的键会被拒绝，限定查询不会跨模组解析。未提供归属的短键在多个模组同名时返回 `false`。
- 原版矿脉默认保留 `AnimData.state` 类型值及高亮。自定义矿脉使用模型索引 1、2 时可写入打包颜色，晶体模型保留类型值。星球和恒星详情页读取 `MiningItem` 时会跳过空槽。
- 重建派生缓存时会在矿脉与主题修改器应用之后重算生产掩码，使新矿脉产出物品获得矿产位。
- `DSPCore.Preloader` 同时幂等补充了 `PlanetData.birthResourcePoint2..4` 字段，方便总改模组扩展初始星出生点矿脉。
