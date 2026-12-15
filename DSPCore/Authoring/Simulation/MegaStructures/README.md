# 恒星巨构

每颗恒星可以选择一种巨构。模组负责定义玩法，DSPCore 负责编辑器选择、分配检查、接收器、存档和联机同步。参见[科研枢纽示例](Examples/ResearchHub.md)。

## 注册与迁移

在插件 `Awake` 调用 `MegaStructures.Register(new MegaStructureDescriptor("example.mod:hub", "example.mod", "hub.name"))`。也可以用 `DspCore.Bind(this)` 返回的上下文调用 `RegisterMegaStructure`，传局部键时会自动补齐 GUID。显示名与 `DescriptionKey` 走本地化，`IconPath` 优先于物品 `IconId`。选择器按 `Order` 和稳定键排序。

原版戴森球的键是 `dsp:dyson_sphere`，旧编号为 0。键和非空 `LegacyTypeId` 在所有模组中唯一，冲突会抛出参数异常。迁移旧存档时，在星系载入完成后把已从旧模块读取的数组交给 `ImportLegacyTypes`。数组下标对应 `star.index`，未知编号跳过，数组超出当前星系的部分忽略。旧文件的解析仍由了解格式的模组负责。

## 分配与更新

`RequestAssign` 在单机直接切换，在客户端向主机发送请求。客户端的 `Allowed` 表示请求已发出，实际结果以主机广播为准。`Assign` 仅供单机或主机调用。重复选择当前类型不会重复触发事件。默认要求球壳没有节点，沙盒跳过此项。`AllowedStarTypes`、`MaxPerGalaxy` 和 `CanAssign` 依次限制恒星类型、数量和额外条件。数量为 0 表示不限。`force` 可用于恢复已验证的数据。

`GetAssigned` 缺省返回原版类型。`TryGetAssigned` 可分辨越界或缺失的类型，`GetAssignedKey` 会保留缺失模组的键。`GetAll` 和 `GetStarsWith` 供低频枚举使用。首次分配会按当前星系大小建立索引表。移除旧类型后再通知新类型，清理存档时通过 `OnReset` 释放每颗星的状态。描述对象和全局事件都能收到球体更新。`OnGalaxyTick` 每种登记类型每步调用一次。逐帧回调应避免分配和访问 Unity 界面。

## 能量、发射物与接收器

自定义巨构默认只计球壳发电。`CountSwarmEnergy` 控制帆群贡献，发电总量、黑雾扣减和编辑器读数共用此规则。`RegisterSiloAmmoOverride` 与 `RegisterEjectorAmmoOverride` 按优先级从高到低尝试，同级按 ID 排序。同 ID 再登记会替换。回调接收球体和实体编号。需要区分同一恒星下不同星球的同号实体时，使用额外接收星球编号的重载。返回 0 表示继续。随后查询描述对象的 `ResolveRocketItemId` 或 `ResolveSailItemId`，最后使用建筑预制体的物品。已有库存用完后才切换。

`AllowPowerMode` 默认开启。`ReceiverProducts` 中每个产品指定物品和正数 `ProductHeat`，动态 `ResolveItemId` 优先。产品不匹配时停止申请功率。`AllowAutoPile` 只影响传送带，按库存、物流站集装等级和四层上限出料。接收器面板和 `RequestReceiverProduct(planetId, generatorId, itemId)` 共用同一路径，生成器编号 0 表示全星球，物品编号 0 表示发电。已有整件库存的接收器会跳过换品，请先取走产物。复制粘贴与蓝图使用带标签的参数块，恢复时按当前注册的产品热值校验。

## 编辑器、星图与保存

`FormatOverview`、`FormatSphereInfo` 和 `FormatPowerDesc` 在选择器建立时提供文字。遥测变化后调用 `RefreshEditor` 请求刷新。`OnEditorStarChanged` 提供目标和侧栏可见性。`RegisterStarmapToggle` 与 `RegisterStarmapCursorInfo` 分别添加独立开关和恒星悬停信息，请使用唯一 ID。

首次注册自动接入 DSPCore 存档和联机。只有非原版分配写入侧车，加入房间时交换完整分配表，加载星球时同步接收器模式。联机需要双方安装相同的玩法模组、Nebula 和 DSPCore.NebulaAdapter。单机无需安装适配器。
