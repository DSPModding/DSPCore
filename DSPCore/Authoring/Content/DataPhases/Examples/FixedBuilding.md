# 使用已有编号注册建筑 / Register a building with existing IDs

[示例](FixedBuildingExample.cs)适用于旧存档已经保存物品和模型编号的建筑。先登记名称和描述的翻译，再在启动时传入未冲突的原编号、预制体路径、图标路径和格位。物品与模型各有独立编号。`descFields` 按建筑实际属性选择，建造栏占用冲突时默认保留已有绑定。

The [example](FixedBuildingExample.cs) preserves item and model IDs referenced by saves. Register both localization keys first. Supply the original non-conflicting IDs, prefab path, icon path and grid position at startup. Choose description fields appropriate for the building. An existing quick bar binding wins by default.
