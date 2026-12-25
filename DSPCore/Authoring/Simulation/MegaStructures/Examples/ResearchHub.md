# 科研枢纽

在依赖 DSPCore 的插件 `Awake` 调用 [ResearchHubExample.Register](ResearchHubExample.cs)。示例使用原版宇宙矩阵，热值仅供演示。先登记名称翻译，再从戴森球编辑器选择一颗没有球壳节点的恒星。全星系至多建造一座。切换后在射线接收器选择矩阵，已有其他产物时先清空。

调用 `Register(mod, alternateRocketId, alternateSailId)` 时传入已确定的备用火箭和太阳帆物品编号，分别与原版 1503、1501 不同。若编号由数据阶段分配，等编号确定后再注册。只给空发射井送备用火箭或只给空弹射器送备用太阳帆即可验证第二候选。装入后，分拣器只能继续补充同一物品，耗尽后可换回原版。

保留返回的 `hub`。玩家选择时调用 `mod.RequestMegaStructureAssignment(star.index, hub.Key)`，客户端等主机确认。只有迁移已有存档才在 `.Register()` 前加 `.LegacyTypeId(id)`，旧编号须为唯一正整数。

## Research hub

Call [ResearchHubExample.Register](ResearchHubExample.cs) in the plugin's `Awake` once both alternate IDs are known, or defer it to the data phase that assigns them. Use alternatives distinct from the vanilla rocket 1503 and sail 1501. Register the name translation before opening the editor. Choose a star with no sphere nodes, then select the universe matrix on an empty receiver. The sample allows one hub per galaxy and uses an illustrative heat value.

Supply only the second candidate to an empty launcher. Once loaded it accepts the same item until depletion. Keep the returned `hub` and call `mod.RequestMegaStructureAssignment(star.index, hub.Key)` for player actions. Clients wait for host confirmation. Only for migration, add `.LegacyTypeId(id)` before `.Register()` with a unique positive historical ID.
