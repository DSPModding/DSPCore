# 虚拟工厂统计

轨道工厂、星际组装厂和科研枢纽可以使用游戏原生统计曲线。DSPCore 在真实工厂容量之后分配统计槽，把虚拟来源加入生产和研究页面、星系与恒星汇总、图表、库存和参考速度提示。模组只需登记来源并写入本步增量。参见[轨道工厂示例](Examples/OrbitalFactory.md)。

## 来源与生命周期

用 `mod.RegisterVirtualStatSource("orbit.0", 0, "orbit.name", o => o.IncludeTraffic = true)` 一次登记。每个来源使用独立的本地键，重复键会抛出 `ArgumentException`。注册时复制 `ItemIds`，库存与速率由回调实时提供。`StarIndex` 从 0 开始，当前星系范围外的来源保留声明，不分配统计对象。固定来源可在启动时登记。动态来源可在巨构的 `OnAssigned` 或模组读档回调中登记，在 `OnRemoved` 和 `OnReset` 中调用 `mod.UnregisterVirtualStatSource("orbit.0")`。逻辑帧内登记或注销时，声明立即更新。DSPCore 等串行或并行统计全部结束后再调整两个池和释放对象。新来源从下一步开始写入，注销后立即停止写入。帧外请在游戏主线程操作，避免后台任务持有原生统计对象。

`VirtualStats.IsRegistered(sourceKey)` 用完整键查询声明，包括当前星系中未挂载的来源。`mod.UnregisterVirtualStatSource(key)` 只移除当前模组的来源。不同模组可以复用局部键。查询和注销遇到空键均返回 `false`。注销成功返回 `true`，释放该来源的生产和运输统计，后续槽位左移。未注册的键返回 `false`。注销后可用同一键重新登记，请重新查询统计对象，避免缓存槽位编号。固定声明会随下一份存档重新挂载，动态声明由模组在重置时注销。

如果统计块先于来源声明读入，DSPCore 会暂存该键的历史，来源挂载时恢复一次。注销来源、卸载统计池或切换到没有该块的存档都会清除相应的暂存数据。单个来源的暂存或活动历史损坏时会记入错误报告并丢弃该份历史，该来源以空统计继续挂载，不影响其他来源。

`mod.TryGetVirtualFactoryStat("orbit.0", out var stat)` 按局部键返回当前的 `FactoryProductionStat`。静态查询 `VirtualStats.TryGetFactoryStat`、`VirtualStats.TryGetTrafficStat` 使用描述的完整 `SourceKey`，可跨模组读取。`TryGetVirtualAstroId` 和 `TryGetFactoryStatByVirtualAstroId` 用于界面关联。虚拟编号只在统计界面使用，跨存档引用请保存稳定键。`IncludeTraffic` 默认关闭，开启后可用 `mod.TryGetVirtualTrafficStat("orbit.0", out var traffic)` 取得独立运输统计。工厂与运输历史按来源键写入 DSPCore 侧车，只有活动来源和待恢复历史都为空时才省略该块。来源暂时缺席时再次保存仍保留其历史，图表在使用时按当前来源验证筛选编号。来源上限为 65536，完整键最多 4096 个 UTF-8 字节，单份历史最多 64 MiB。重复键或长度越界会使整块导入失败。退出游戏会释放统计对象，读档后重新查询。

## 写入与显示

在原版 `PrepareTick` 完成后、统计 `GameTick` 开始前写入 `productRegister`、`consumeRegister` 或 `hashRegister`。串行和并行结算由游戏负责。每项增量只写一次，多线程生产者需协调同一物品的写入。每个来源都分配原版统计数组，按实际需要声明来源。

`GetStorageCount` 返回库存件数。`GetReferenceSpeed` 与 `GetConsumeReferenceSpeed` 返回每分钟参考产量与消耗，统计刷新时读取；`NaN`、无穷大和负值按 0 处理，不会写入原版统计面板。单个来源的回调异常会记入错误报告，其他来源继续刷新。`ItemIds` 可列出尚未生产就有库存的物品。`FacilityItemId` 为参考速度提示指定设施图标，默认显示产品。星图跟踪指向所属恒星。真实工厂、供电网络和星系行星表保持原样。

虚拟来源的 `DisplayNameKey` 按 DSPCore 本地化实时解析并用于统计页面的行星筛选选项；切换语言或本地化修订变化时刷新已有选项文本，不重复添加虚拟选项，也不改变稳定编号和统计曲线。
