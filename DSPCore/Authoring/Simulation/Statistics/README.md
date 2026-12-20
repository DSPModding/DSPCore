# 虚拟工厂统计

轨道工厂、星际组装厂和科研枢纽可以使用游戏原生统计曲线。DSPCore 在真实工厂容量之后分配统计槽，把虚拟来源加入生产和研究页面、星系与恒星汇总、图表、库存和参考速度提示。模组只需登记来源并写入本步增量。参见[轨道工厂示例](Examples/OrbitalFactory.md)。

## 来源与生命周期

在插件初始化时调用 `mod.RegisterVirtualStatSource("orbit.0", 0, "orbit.name")`。每个来源使用独立的局部键。需要设置 `ItemIds` 或 `IncludeTraffic` 时，用 `mod.CreateVirtualStatSource(...)` 创建描述，通过 `with` 设置选项，再用 `mod.RegisterVirtualStatSource(source)` 登记。重复登记或使用其他模组创建的描述会抛出 `ArgumentException`。`StarIndex` 从 0 开始，当前星系范围外的来源保留声明，不分配统计对象。`GetAll` 返回所有声明的快照，遍历期间增删声明不会改变已取得的列表。固定来源可在启动时登记。动态来源可在巨构的 `OnAssigned` 或模组读档回调中登记，在 `OnRemoved` 和 `OnReset` 中调用 `mod.UnregisterVirtualStatSource("orbit.0")`。请在模拟线程停止写入时增删来源。

`VirtualStats.IsRegistered(sourceKey)` 用完整键查询声明，包括当前星系中未挂载的来源。`mod.UnregisterVirtualStatSource(key)` 只移除当前模组的来源。不同模组可以复用局部键。查询和注销遇到空键均返回 `false`。注销成功返回 `true`，释放该来源的生产和运输统计，后续槽位左移。未注册的键返回 `false`。注销后可用同一键重新登记，请重新查询统计对象，避免缓存槽位编号。固定声明会随下一份存档重新挂载，动态声明由模组在重置时注销。

如果统计块先于来源声明读入，DSPCore 会暂存该键的历史，来源挂载时恢复一次。注销来源、卸载统计池或切换到没有该块的存档都会清除相应的暂存数据。单个来源的暂存或活动历史损坏时会记入错误报告并丢弃该份历史，该来源以空统计继续挂载，不影响其他来源。

`mod.TryGetVirtualFactoryStat("orbit.0", out var stat)` 按局部键返回当前的 `FactoryProductionStat`。静态查询 `VirtualStats.TryGetFactoryStat`、`VirtualStats.TryGetTrafficStat` 使用描述的完整 `SourceKey`，可跨模组读取。`TryGetVirtualAstroId` 和 `TryGetFactoryStatByVirtualAstroId` 用于界面关联。虚拟编号只在统计界面使用，跨存档引用请保存稳定键。`IncludeTraffic` 默认关闭，开启后可用 `mod.TryGetVirtualTrafficStat("orbit.0", out var traffic)` 取得独立运输统计。工厂与运输历史按来源键写入 DSPCore 侧车，没有活动来源时省略该块。退出游戏会释放统计对象，读档后重新查询。

## 写入与显示

在原版 `PrepareTick` 后、统计结算前写入 `productRegister`、`consumeRegister` 或 `hashRegister`。串行和并行结算由游戏负责。每项增量只写一次，多线程生产者需协调同一物品的写入。每个来源都分配原版统计数组，按实际需要声明来源。

`GetStorageCount` 返回库存件数。`GetReferenceSpeed` 与 `GetConsumeReferenceSpeed` 返回每分钟参考产量与消耗，统计刷新时读取；`NaN`、无穷大和负值按 0 处理，不会写入原版统计面板。单个来源的回调异常会记入错误报告，其他来源继续刷新。`ItemIds` 可列出尚未生产就有库存的物品。`FacilityItemId` 为参考速度提示指定设施图标，默认显示产品。星图跟踪指向所属恒星。真实工厂、供电网络和星系行星表保持原样。

虚拟来源的 `DisplayNameKey` 按 DSPCore 本地化实时解析并用于统计页面的行星筛选选项；切换语言或本地化修订变化时刷新已有选项文本，不重复添加虚拟选项，也不改变稳定编号和统计曲线。
