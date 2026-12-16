# 自定义矿脉（Veins）

Veins 模块让模组作者以声明式方式新增矿脉类型（`VeinProto`），无需自行编写 Preloader 或补丁星球矿脉生成循环、大型采矿机着色纹理与沙盒菜单。

## 这个模块带来什么便利

- **免手写矿脉生成上限 Transpiler**：DSPCore 统一替换 `PlanetAlgorithm` 及各子类 `GenerateVeins` 中硬编码的 `15`（原版矿脉数量上限），未注册自定义矿脉时保持原版 `15` 零行为变化。
- **自动扩容 `LDB.veins` 与连续槽位分配**：自动在 `15..63` 分配连续矿脉 ID（也可通过 `PreferredVeinId` 指定期望槽位），兼容原版 `EVeinType` 字节枚举与星球主题数组索引。
- **自动生成大矿机与矿石着色**：根据每个自定义矿脉的 `Color`，自动写入 `AnimData.state` 并合成 `_VeinColorTex` 纹理刷入大型采矿机（模型 `256`）与采矿圈（模型 `59`）。
- **沙盒工具自动挂载与防越界**：夹紧原版 `UISandboxMenu.StaticLoad` 循环上限防止 `veinProtos` 越界，并自动将 `ShowInSandbox = true` 的自定义矿脉填入沙盒工具空位。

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
```

## 边界

- 自定义矿脉 ID 范围为 `15..63`（原版 `1..14` 保持不变）。
- 同一 `(OwnerModGuid, Id)` 重复注册会替换先前声明。
- `DSPCore.Preloader` 同时幂等补充了 `PlanetData.birthResourcePoint2..4` 字段，方便总改模组扩展初始星出生点矿脉。
