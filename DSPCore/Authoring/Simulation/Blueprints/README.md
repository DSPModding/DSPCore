# 蓝图参数

登记时只写本地键，例如 `storage`。框架保存时自动带上模组 GUID，两个模组可用同名键。旧数据只有短键时，仅在归属唯一时读取。

Blueprints 模块为建筑复制粘贴、蓝图和预建筑落地提供 tagged 参数块。模组不需要抢原版 `int[] parameters` 的固定槽位，而是注册稳定 `BlockId`，由 DSPCore 编码到参数数组尾部并在粘贴或预建筑落地时回调。使用 `mod.RegisterBlueprint(blockId, copy, paste)` 处理整数负载。

## 这个模块带来什么便利

- 多个模组共享 `BuildingParameters.parameters`。块 ID 和所属模组 GUID 去除首尾空白后必须非空。同一模组可替换自己的回调。
- 复制、蓝图导出、蓝图导入、粘贴和预建筑落地走同一个 block ID。
- `CanPaste` 可以阻止不兼容的参数块粘贴。直接调用 `PasteToFactoryObject` 时也会先执行 `CanPaste`；目标实体无效、实体 ID 已失效或预建筑落地时缺少有效 prefab，都不会触发粘贴或 `ApplyPrebuild` 回调。
- 复制预建筑时，更新后的块会按 `BlockId` 合并到已有块中；未注册模组或 `copy` 返回 `null` 的已有块继续保留。

## 功能：短入口注册整数参数块

假设模组已有 `TowerComponent`，其中 `FullStack` 控制分馏塔是否等到满堆再输出。复制不带此组件的建筑时跳过，已有实体和预建筑落地共用同一个写入方法。

对分馏塔等 `BuildingType.Other` 建筑，原版不支持粘贴时，DSPCore 只允许粘贴到物品编号相同的已建成实体。参数中至少要有一个已注册的块，且所有已注册的块都必须提供 `CanPaste` 并通过校验，才会开始写入。未注册的块会跳过。预览和实际粘贴分别校验。复制或粘贴成功后，已有提示会保留，缺少提示时使用原版的本地化文本。

```csharp
mod.RegisterBlueprint("tower-full-stack",
    (factory, id) => factory.TryGetComponent<TowerComponent>(id, out var tower)
        ? new[] { tower.FullStack ? 1 : 0 } : null,
    Apply, o =>
    {
        o.CanPaste = (factory, id, data) => data.Length == 1 && data[0] is 0 or 1
            && factory.TryGetComponent<TowerComponent>(id, out _);
        o.ApplyPrebuild = Apply;
    });

static void Apply(PlanetFactory factory, int id, int[] data)
{
    if (data.Length == 1 && data[0] is 0 or 1 && factory.TryGetComponent<TowerComponent>(id, out var tower))
        tower.FullStack = data[0] == 1;
}
```

短入口会把 `copy` 返回的 `int[]` 自动包装成带 `blockId` 的 `BuildingParameterBlock`，粘贴和预建筑落地回调只接收负载数组。`CanPaste` 在原版移动物品或写参数之前执行，正编号表示实体，负编号表示预建筑，校验函数应只读。任一块否决或抛错时整次粘贴失败，其他补丁取消的操作也不会触发 `paste` 或补发成功提示。`paste` 只接收已建成实体。向预建筑粘贴时保留参数块，复制和建造只读取 `paramCount` 范围。建成后用 `ApplyPrebuild` 接收新实体 ID。省略该选项时跳过该块的建成回调，不会自动调用可能只适用于已建成建筑的 `paste`。在最后的配置回调中设置 `CanPaste`、`ApplyPrebuild` 或 `RemapIds`。

预建筑落地前，DSPCore 会先从 `prebuildPool` 参数中分离扩展块，再交给原版 `CreateEntityLogicComponents`，避免大型矿机、分拣器和地热建筑把块整数当成原版参数读取。原版应用参数时恢复原数组，保留分拣器已经转换的时长。建造成功后先挂载模组组件，再执行一次 `ApplyPrebuild`。此时可用 `factory.TryGetComponent<T>` 查询组件。组件未匹配或创建失败时仍需处理查询失败。建造抛错时丢弃本次待用参数。直接调用原版参数方法时，回调仍在方法返回时执行。

## 边界

- 参数块负载当前是 `int[]`；复杂二进制数据应由模组自行编码为整数。
- `BlockId` 必须长期稳定。
- DSPCore 只管理参数块的搬运和分发，不理解具体业务语义。

原版蓝图用有符号 16 位整数保存每栋建筑的参数数量。原版参数与全部扩展块合计超过 `32767` 个整数时，DSPCore 会保留原版参数，跳过该建筑的全部扩展块并记录警告。

## 示例

- `Examples/BuildingParameters.md`
- `Examples/BuildingParametersExample.cs`

## 分享含模组内容的蓝图

两个分享字符串入口都会生成临时副本。只含原版内容时沿用原版格式。引用受管原型或带有私有块时，原版主体省略模组建筑、断开相关连接，并清空受影响的图标、配方和过滤项。GZip 内的扩展记录只带用到的身份、被省略建筑、发生变化的参数和连接。完整分享字符串交给装有对应模组的 DSPCore 后会按本机编号恢复。身份缺失、校验失败或回调抛错时保留原版主体并记日志。用原版重新导出会丢失扩展。

私有块里含有原型编号时，可在配置回调中设置 `options => options.RemapIds = (data, map) => data[0] = map(ProtoKind.Item, data[0])`（假设首项始终是物品编号）。请只转换已知编号字段。导出时回调在副本上收集引用，导入时写回转换结果。回调应保持数组长度和字段布局，不操作外部状态。没有回调的私有块按原值保留。严格编号映射器报告缺失身份时会中止当前导入，分享蓝图保留原版主体。若只是模组自身的 `RemapIds` 回调抛错，DSPCore 会报告错误并保留该块原始数据，其他模组的块和自定义建筑仍会继续导出或导入。
