# 星球主题与矿脉分布（PlanetThemes）

PlanetThemes 模块让模组作者以确定顺序修改原版或自定义星球主题（`ThemeProto`）的常规矿脉分布、珍奇矿脉权重、气态巨星资源与环境参数，并自动处理新增自定义矿脉带来的数组扩容。

## 这个模块带来什么便利

- **自动在自定义矿脉加载后执行**：DSPCore 在 `VeinRuntime.Apply()` 之后、按 `(Priority, 注册顺序)` 执行所有主题修改器，确保自定义矿脉 ID 已经就绪。
- **自动扩容分布数组**：`theme.SetVeinDistribution(veinTypeId, spotCount, veinCount, opacity)` 会自动按需要扩容 `VeinSpot`、`VeinCount` 和 `VeinOpacity`，避免填入自定义矿脉 ID（>= 15）时触发 `IndexOutOfRangeException`。
- **安全维护珍奇矿脉 4 元组**：`theme.SetRareVein(...)` 与 `theme.RemoveRareVein(...)` 自动保持 `RareVeins` 与 4 步长 `RareSettings` 数组同步。
- **气态巨星资源助手**：`theme.SetGasGiantResources(itemIds, speeds)` 校验长度并克隆写入。物品 ID 范围为 1..11999。普通矿脉、珍奇矿脉及气体参数的数量、系数和采集速率须为非负有限值。校验失败时保留原数组。

## 快速上手

在启动期或可写数据回调中登记修改器，最晚在 `DataFinalFixes` 结束前完成。修改器内使用传入的主题。封闭后追加修改器或用扩展方法改写保留的主题会抛出 `InvalidOperationException`。见[珍奇矿示例](Examples/RareVein.md)。

```csharp
var mod = DspCore.Bind(this);

// 修改地中海主题（ID=1）的矿脉分布与珍奇矿
mod.ModifyPlanetTheme(1, theme =>
{
    theme.SetVeinDistribution(aluminumVeinId, spotCount: 2, veinCount: 1.0f, opacity: 1.0f);
    theme.SetRareVein(radioactiveVeinId,
        spawnChance: 0.25f,    // 出生星系的基础概率
        minSpots: 0.5f,        // 其他星系的基础概率
        maxSpots: 0.2f,        // 每次追加一组的概率
        countMultiplier: 1f);  // 矿点数量和丰度
});

// 统一调整所有气态巨星资源
mod.ModifyAllPlanetThemes(theme =>
{
    if (theme.PlanetType == EPlanetType.Gas)
    {
        theme.SetGasGiantResources(new[] { 1120, 1121 }, new[] { 0.8f, 0.2f });
    }
});
```

`SetRareVein` 沿用早期参数名。原版用 `spawnChance` 和 `minSpots` 分别计算出生星系和其他星系的生成概率。`maxSpots` 是每次追加一组矿脉的概率，最多生成 12 组。`countMultiplier` 同时影响矿脉数量和丰度。四项都建议填 0 到 1 之间的值。

用 `mod.CreateVein(...).Register()` 的返回值配置自定义矿脉。重复调用 `SetRareVein` 保留该矿首次出现的位置，四项参数以最后一次调用为准。`RemoveRareVein` 删除该矿的所有记录。修改器直接写入重复编号时，最终投射仅保留首组参数，缺少的值补零。

## 星球出生资源点访问器

`PlanetData` 扩展方法提供出生矿点槽位读写，统一封装原版槽位 0..1 与 `DSPCore.Preloader` 注入的 `birthResourcePoint2..4`：

- `planet.GetBirthResourcePoint(slot)` / `planet.SetBirthResourcePoint(slot, position)`：槽位可用时直接读写坐标，不可用时抛出 `NotSupportedException`，槽位超出 0..4 时抛出 `ArgumentOutOfRangeException`。
- `planet.TryGetBirthResourcePoint(slot, out point)` / `planet.TrySetBirthResourcePoint(slot, position)`：槽位不可用时返回 `false`，不会抛出异常。
- `PlanetBirthResourcePoints.AvailableSlotCount`、`SupportsSlot(slot)` 与 `HasInjectedSlots`：在访问前检测当前进程可用的连续槽位数；未注入 Preloader 字段时只支持槽位 0..1。

```csharp
if (PlanetBirthResourcePoints.SupportsSlot(2))
{
    planet.SetBirthResourcePoint(2, normalizedDirection);
}
```

复制星球扫描数据时同步复制可用的槽位 2 至 4。非零坐标按星球编号和槽位写入同名 `.dspcore` 侧车，请随存档一起迁移。读档缺块时扩展槽位归零。槽位 0 和 1 保留原版行为。

## 边界

- 修改器仅影响新生成的星系或尚未生成矿脉的星球，不会篡改已加载存档中已生成的矿脉实例。
- 多模组修改同一主题时，按 `Priority` 升序叠加执行，异常会被隔离并上报诊断系统，不中断其余主题或模组。
- 最终投射会按已生效的自定义矿脉上限与稀有矿引用扩容 `VeinSpot`、`VeinCount`、`VeinOpacity`；指向未注册且未投射矿脉的稀有矿条目会连同对应 4 项 `RareSettings` 一起移除并写入诊断警告，缺失的 `RareSettings` 元组会补零对齐，避免原版按固定长度数组越界。
- 主题修改器执行且矿脉投射完成后，生产掩码会基于最终主题重算：新水物品获得位 `4`，新气态资源物品获得位 `128`，已替换的旧水/气物品不保留残位，同时保留第三方使用的其他掩码位。
- 出生资源点访问器只读写字段本身，不做向量归一化；槽位 2..4 依赖 `DSPCore.Preloader.dll` 注入字段，缺少注入时能力检测报告不可用，`Try*` 返回 `false`。
