# 自定义矿脉

DSPCore 根据模组和本地键分配矿脉编号，扩容 `LDB.veins` 和星球建模缓存，接入原版矿脉生成、星球与恒星详情、采矿机着色及沙盒笔刷。模组只需声明矿脉并在目标主题中设置分布。无需自行修改原版枚举或给生成循环打补丁。

## 声明与分布

在 `Awake` 或数据阶段取得产物编号后登记，最晚在 `DataFinalFixes` 结束前完成。示例中的 `oreItemId` 是铝矿物品编号，见[完整示例](Examples/AluminumVein.md)。

```csharp
var mod = DspCore.Bind(this);
int veinId = mod.CreateVein("aluminum", oreItemId, VeinCategory.Normal, new Color32(140, 155, 170, 255))
    .Name("vein.aluminum.name")
    .Description("vein.aluminum.desc")
    .Icon("Assets/mymod/icons/vein-aluminum")
    .Register();

mod.ModifyPlanetTheme(1, theme => theme.SetVeinDistribution(veinId, spotCount: 2, veinCount: 1f, opacity: 1f));
```

- `CreateVein` 只创建草稿。请传非空本地键、1 到 11999 的物品编号、详情分类和颜色。分类必须显式指定为 `VeinCategory.Normal` 或 `VeinCategory.Rare`，传入 `default` 或其他值会抛出 `ArgumentOutOfRangeException`。名称默认沿用本地键，可用 `.Name(nameKey)` 覆盖。本地键不能含冒号。`Register()` 发布配置快照并返回编号，同一模组再次发布同键会替换声明并保留编号。只改草稿不会影响已发布的快照。主题的常规分布和珍奇分布都应使用返回值。
- `Description`、`Icon(path, tag)` 的文本与标签默认留空，支持虚拟图标路径。`MiningTime` 必须为正，默认 60 个游戏刻。`MiningEffect`、`MiningAudio` 默认分别为 1、122。`Model` 的连续模型范围必须在 1 到 2047 内，默认从 1 开始使用一个模型。`MinerModels` 默认使用底座 58 和采集圈 59，`CircleRadius` 默认 1。`ShowInSandbox(false)` 可关闭默认的沙盒空位填充。
- 同一选项以最后一次设置为准。`Configure(v => ...)` 在每次投射时、原型预加载前运行。若回调抛错、改写编号或写入无效产物、耗时、模型范围，框架记录错误并恢复编号和上述采矿与模型字段。缓存重建会在矿脉与主题修改后刷新物品生产掩码。
- 地表石质和金属矿石在 Direct3D 11 下按编号查颜色表，保留原版动画状态和高亮。其他图形后端或不匹配的 Shader 保留原版显示并记录警告。大型采矿机和采集圈使用框架生成的 `_VeinColorTex`。预加载器还会补齐 `PlanetData.birthResourcePoint2..4` 字段。

## 沙盒笔刷

前两种可见新增矿脉使用首页空位。再次点击第一类或按 `1` 翻页，每页八种，末页再按关闭。切换分类后恢复首页。可写阶段结束后新增、替换矿脉或修改原版矿脉颜色均抛出 `InvalidOperationException`。

## 星球和恒星详情

`VeinCategory.Normal` 把矿脉列在煤矿之后，`VeinCategory.Rare` 把矿脉列在原版珍奇矿之后。各区内新增矿脉按编号升序排列，跳过空号。星球详情中的海洋、地表、风能和光能信息仍在两个分区之间。原油保留高亮和每秒速率显示。

两处详情沿用原版观测等级和显示筛选。星球普通区在采集速度筛选下只显示有产量的矿脉，珍奇区要求矿点数大于零。恒星详情只列出筛选后储量大于零的矿脉。已有条目刷新时若观测等级不足，普通矿保留名称，珍奇矿显示为未知珍奇信号。分类不改变编号、着色或星球生成。请单独用 `SetVeinDistribution` 或 `SetRareVein` 配置主题分布。

## 查询和存档

本模组用 `mod.TryGetVeinId("aluminum", out var id)`，跨模组用 `ProtoIds.TryGetVeinId("other.mod:aluminum", out var id)`。全局查询短键遇到重名时返回 `false`，编号清零。`ProtoIds.GetVeinTypeCount()` 无锁返回枚举上限，原版为 15，首次投射前按已登记的最大编号加一计算，投射后以已生效的上限为准。编号可能不连续。

配置目录下的 `DSPCore/StableProtoIds.tsv` 保留历史分配，同一配置下调整注册顺序会复用旧编号。原版占用 1 到 14，自定义编号为 15 到 63，共 49 个位置，耗尽时登记失败。请保持本地键稳定并随配置迁移此文件。存档快照记录已投射的矿脉。读档前如发现矿脉缺失或编号变化，框架会列出相关身份并拒绝读档。仅新增矿脉不影响旧身份。没有身份记录的旧存档仍按原编号读取，首次升级请保留原模组和注册顺序。

## 原版矿脉改色

在相同的登记时段调用 `mod.SetVeinColor(EVeinType.Fractal, new Color32(110, 190, 235, 255))`。该调用仅设置 1 到 14 的原版矿脉颜色，保留分布和产物。金伯利矿和分形硅矿共用模型，也可分别着色。同一模组重复设置时最后一次生效。不同模组修改同一原版矿脉会提示双方来源并阻止新游戏、继续和读档。
