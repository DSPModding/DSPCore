# 轨道工厂

在插件初始化时调用 [OrbitalFactoryExample.Register](OrbitalFactoryExample.cs)，为第 0 颗恒星登记一个轨道来源。示例库存由模组维护，参考产量按分钟计算。生产逻辑在本步实际产出后调用 `Produced(mod, count)`，其中 `count` 是新增数量。处于主菜单或切换存档时查找可能失败，下一步重新查询即可。卸载时用 `Unregister(mod)` 注销来源。

Register once during initialization. Pass the bound mod and only the new units to `Produced(mod, count)` after production. Lookups may fail while switching saves. Call `Unregister(mod)` on unload.
