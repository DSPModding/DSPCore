# 自定义矿脉

DSPCore 根据模组和本地键分配矿脉编号，扩容 `LDB.veins` 和星球建模缓存，接入原版矿脉生成、星球与恒星详情、采矿机着色及沙盒笔刷。模组只需声明矿脉并在目标主题中设置分布。无需自行修改原版枚举或给生成循环打补丁。

## 声明与分布

在 `Awake` 或数据阶段取得产物编号后登记，最晚在 `DataFinalFixes` 结束前完成。示例中的 `oreItemId` 是铝矿物品编号，见[完整示例](Examples/AluminumVein.md)。

```csharp
var mod = DspCore.Bind(this, ModKind.Standard);
int veinId = mod.CreateVein("aluminum", "vein.aluminum.name", oreItemId, new Color32(140, 155, 170, 255))
    .Description("vein.aluminum.desc")
    .Icon("Assets/mymod/icons/vein-aluminum")
    .MiningTime(60)
    .Model(modelIndex: 1, modelCount: 1)
    .ShowInSandbox(true)
    .Register();

mod.ModifyPlanetTheme(1, theme => theme.SetVeinDistribution(veinId, spotCount: 2, veinCount: 1f, opacity: 1f));
```

- `CreateVein` 只创建草稿。请传非空本地键、名称翻译键、1 到 11999 的物品编号和颜色。本地键不能含冒号。`Register()` 发布配置快照并返回编号，同一模组再次发布同键会替换声明并保留编号。只改草稿不会影响已发布的快照。主题的常规分布和珍奇分布都应使用返回值。
- `Description`、`Icon(path, tag)` 的文本与标签默认留空，支持虚拟图标路径。`MiningTime` 必须为正，默认 60 个游戏刻。`MiningEffect`、`MiningAudio` 默认分别为 1、122。`Model` 的连续模型范围必须在 1 到 2047 内，默认从 1 开始使用一个模型。`MinerModels` 默认使用底座 58 和采集圈 59，`CircleRadius` 默认 1。`ShowInSandbox(false)` 可关闭默认的沙盒空位填充。
- 同一选项以最后一次设置为准。`Configure(v => ...)` 在每次投射时、原型预加载前运行。若回调抛错、改写编号或写入无效产物、耗时、模型范围，框架记录错误并恢复编号和上述采矿与模型字段。缓存重建会在矿脉与主题修改后刷新物品生产掩码。
- 矿石模型 1、2 使用打包颜色，晶体模型保留原版类型值。大型采矿机和采集圈使用框架生成的 `_VeinColorTex`。预加载器还会补齐 `PlanetData.birthResourcePoint2..4` 字段。

## 查询和存档

本模组用 `mod.TryGetVeinId("aluminum", out var id)`，跨模组用 `Veins.TryGetVeinId("other.mod:aluminum", out var id)`。全局查询短键遇到重名时返回 `false`，编号清零。`Veins.GetAll()` 返回按编号排列的声明快照。`Veins.GetVeinTypeCount()` 无锁返回枚举上限，原版为 15，首次投射前按已登记的最大编号加一计算，投射后以已生效的上限为准。编号可能不连续。

配置目录下的 `DSPCore/StableProtoIds.tsv` 保留历史分配，同一配置下调整注册顺序会复用旧编号。原版占用 1 到 14，自定义编号为 15 到 63，共 49 个位置，耗尽时登记失败。请保持本地键稳定并随配置迁移此文件。存档快照记录已投射的矿脉。读档前如发现矿脉缺失或编号变化，框架会列出相关身份并拒绝读档。仅新增矿脉不影响旧身份。没有身份记录的旧存档仍按原编号读取，首次升级请保留原模组和注册顺序。

## 原版矿脉改色

在相同的登记时段调用 `mod.SetVeinColor(EVeinType.Fractal, new Color32(110, 190, 235, 255))`。该调用仅设置 1 到 14 的原版矿脉颜色，保留分布和产物。金伯利矿和分形硅矿共用模型，也可分别着色。同一模组重复设置时最后一次生效。不同模组修改同一原版矿脉会提示双方来源并阻止新游戏、继续和读档。
