# 迁移建筑编号 / Migrating building IDs

[示例](BuildingMigrationExample.cs)用稳定键登记建筑和模型。请预先登记翻译并确保预制体可加载。原物品编号只作为优先候选，旧模型规则只匹配这座建筑。读档时确认来源为 `factory-v1` 后再调用 `mod.Save.ActivateLegacyProtoIds("factory-v1")`。

The [example](BuildingMigrationExample.cs) registers a building and model with stable keys. Register translations and make the prefab available before loading. The old item ID is a preference. The model rule applies only to this building. Activate the rules with `mod.Save.ActivateLegacyProtoIds("factory-v1")` only after identifying that save format.
