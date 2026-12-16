# 星球主题与矿脉分布（PlanetThemes）

PlanetThemes 模块让模组作者以确定顺序修改原版或自定义星球主题（`ThemeProto`）的常规矿脉分布、珍奇矿脉权重、气态巨星资源与环境参数，并自动处理新增自定义矿脉带来的数组扩容。

## 这个模块带来什么便利

- **自动在自定义矿脉加载后执行**：DSPCore 在 `VeinRuntime.Apply()` 之后、按 `(Priority, 注册顺序)` 执行所有主题修改器，确保自定义矿脉 ID 已经就绪。
- **自动扩容分布数组**：`theme.SetVeinDistribution(veinTypeId, spotCount, veinCount, opacity)` 会自动按需要扩容 `VeinSpot`、`VeinCount` 和 `VeinOpacity`，避免填入自定义矿脉 ID（>= 15）时触发 `IndexOutOfRangeException`。
- **安全维护珍奇矿脉 4 元组**：`theme.SetRareVein(...)` 与 `theme.RemoveRareVein(...)` 自动保持 `RareVeins` 与 4 步长 `RareSettings` 数组同步。
- **气态巨星资源助手**：`theme.SetGasGiantResources(itemIds, speeds)` 校验长度并克隆写入。

## 快速上手

```csharp
var mod = DspCore.Bind(this);

// 修改地中海主题（ID=1）的矿脉分布与珍奇矿
mod.ModifyPlanetTheme(1, theme =>
{
    theme.SetVeinDistribution(aluminumVeinId, spotCount: 2, veinCount: 1.0f, opacity: 1.0f);
    theme.SetRareVein(radioactiveVeinId, spawnChance: 0.25f, minSpots: 1f, maxSpots: 2f, countMultiplier: 1.0f);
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

## 边界

- 修改器仅影响新生成的星系或尚未生成矿脉的星球，不会篡改已加载存档中已生成的矿脉实例。
- 多模组修改同一主题时，按 `Priority` 升序叠加执行，异常会被隔离并上报诊断系统，不中断其余主题或模组。
