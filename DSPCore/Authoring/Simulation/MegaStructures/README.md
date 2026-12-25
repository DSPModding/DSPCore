# 恒星巨构

每颗恒星可以选择一种巨构。模组负责定义玩法，DSPCore 负责编辑器选择、分配检查、接收器、存档和联机同步。参见[科研枢纽示例](Examples/ResearchHub.md)。

## 注册与迁移

在插件 `Awake` 绑定模组。物品编号由数据阶段分配时，等编号确定后再登记。

```csharp
var mod = DspCore.Bind(this);
var hub = mod.CreateMegaStructure("hub", "hub.name")
    .Description("hub.desc").Icon(6006).Order(10)
    .MaxPerGalaxy(1).RequireEmptySphere()
    .Rockets(1503).Sails(1501)
    .AllowPowerMode(false).AddReceiverProduct(6006, 1200000000L)
    .Register();
```

`mod.CreateMegaStructure` 只建立草稿。传入非空的本地键和名称翻译键，框架自动补齐所属模组。`Register()` 发布并返回只读的 `MegaStructureDescriptor` 快照，稍后可把 `hub.Key` 传给 `mod.RequestMegaStructureAssignment(star.index, hub.Key)`。修改草稿不会改变已登记快照。同一选项或回调以最后一次设置为准，`AddReceiverProduct` 则按调用顺序追加产品。名称与 `.Description(key)` 走本地化，可同时设置 `.Icon(path)` 和 `.Icon(itemId)`，路径优先，物品图标备用。选择器按 `.Order(value)` 从小到大排列，同值按稳定键排序。

原版戴森球的键是 `dsp:dyson_sphere`，旧编号为 0。`.LegacyTypeId(id)` 仅用于迁移，编号必须为正。重复登记同键或重复使用旧编号会抛出参数异常。迁移旧存档时，在星系载入完成后把已从旧模块读取的数组交给 `mod.ImportLegacyMegaStructureTypes`。数组下标对应 `star.index`，未知编号跳过，数组超出当前星系的部分忽略。单机和主机按读档语义迁移，不逐星广播；客机以主机快照为准。

## 分配与更新

全局监听用 `mod.OnMegaStructureAssigned(callback)`、`OnMegaStructureRemoved`、`OnMegaStructureBeforeGameTick`、`OnMegaStructureGameTick`、`OnMegaStructureGalaxyTick`、`OnMegaStructureReset`。各方法都返回独立的 `IDisposable`，卸载时释放。只关注某个类型时在创建巨构时配置对应阶段的回调。

`mod.RequestMegaStructureAssignment` 在单机直接切换，在客户端向主机发送请求。客户端的 `Allowed` 表示请求已发出，实际结果以主机广播为准。`mod.AssignMegaStructure` 仅供单机或主机调用。重复选择当前类型不会重复触发事件。默认要求球壳没有节点，沙盒跳过此项。`.AllowedStars(...)`、`.MaxPerGalaxy(limit)` 和 `.CanAssign(star => ...)` 分别限制恒星类型、数量和额外条件。省略恒星限制时允许所有类型，传空数组则没有类型符合。数量为 0 表示不限。`force` 可用于恢复已验证的数据。

用 `MegaStructures.GetAssigned(star.index)` 读取分配，缺省返回原版类型。`MegaStructures.TryGetAssigned` 可分辨越界或缺失的类型，`MegaStructures.GetAssignedKey` 会保留缺失模组的键。`MegaStructures.GetAll` 返回全部类型的只读快照。`MegaStructures.GetStarsWith` 返回使用指定键的恒星下标只读快照，分配、读档、重置或联机同步后请重新查询。逐帧或定期逻辑里判断某键是否存在用 `MegaStructures.HasStarsWith`，它不分配内存，缓存有效时直接读取快照。遍历快照用下标 `for` 循环，通过 `IReadOnlyList<int>` 做 `foreach` 会为枚举器装箱。首次分配会按当前星系大小建立索引表。移除旧类型后再通知新类型，清理存档时通过 `OnReset` 释放每颗星的状态。`.OnRemoved`、`.OnAssigned` 依次接收移除与分配通知，`.OnBeforeGameTick` 在发电计算前执行，`.OnGameTick` 在球体更新后执行。`OnGalaxyTick` 每种登记类型每步调用一次。逐帧回调应避免分配和访问 Unity 界面。单个类型或订阅者抛错时，框架按归属报告，其他回调继续。读取恒星列表取得只读快照，变更后重新查询。销毁当前游戏时清理编辑器、接收器和星图面板引用。

## 预设建造、渲染与可选入口

在登记前调用 `.BuildPreset(sphere => ...)`，玩家选中该类型即可提交原版建造计划，见[两节点预设](Examples/FramePreset.md)。单机或主机在分配条件通过后、旧类型移除前调用一次，回调收到目标 `DysonSphere`，此时查询仍返回旧类型。作者根据恒星校验半径、位置、解锁条件和原型号，创建层、节点、框架和需要的球壳。`.Rockets(...)` 和 `.Sails(...)` 复用下方补给规则，实际施工进度、火箭消耗和吸帆由游戏管理。

预设要求球体没有节点，沙盒、`force` 和 `.RequireEmptySphere(false)` 也不能覆盖已有节点。回调内不能再次分配。建造函数失败请抛错，框架拒绝切换并记录异常，不自动重试。原版几何可能已部分写入，作者负责清理。成功后按原有顺序触发移除和分配事件。同键重选不重建，切走后再分配属于新一轮建造。

存档、旧编号迁移、延迟注册、入房和实时状态都用分配键恢复类型，不重放预设。旧存档也不会自动补画。原版保存几何和施工进度，联机依赖 Nebula 同步球体，作者须验证具体建造入口支持同步。DSPCore 只同步分配键和接收器状态。

`OnDraw` 在当前球体的 `DrawModel` 后调用，可配合下文网格工具。按 `DysonSphere.renderPlace` 筛选渲染场景，在 `OnRemoved` 和 `OnReset` 释放资源。只有配置 `OpenEditor` 才在选择器显示带 ↗ 的类型名，点击后由作者打开界面。

右上角功率栏每次执行 `UIDEPowerDesc.UpdateUI` 后，`FormatPowerValues` 可返回 `MegaStructurePowerValues`，`Value1` 至 `Value4` 对应需求、帆群、球壳、黑雾扣减，`SupplyRatio` 对应供电比例。传入含单位的显示文本，空引用保留原值。它只改文字，原版计算、图形和行可见性不变。`MegaStructurePowerLabels`  可用对象初始化器指定 `Label1`、`Label2`、`Label3`、`Label4`、`CircleLabel`、`ShowLegend4`。省略的属性沿用原版设置。标题变化后调用 `mod.RefreshMegaStructureEditor()`。

## 能量、发射物与接收器

自定义巨构默认只计球壳发电。`CountSwarmEnergy` 控制帆群贡献，发电总量、黑雾扣减和编辑器读数共用此规则。

### 发射井和弹射器

调用 `.Rockets(...)` 和 `.Sails(...)` 分别传入现有火箭和太阳帆物品编号。每类默认空，最多六个互不重复的 1 到 11999 的编号。调用时复制列表，空引用、重复、越界或超限会抛出参数异常。使用原版机器与发射效果，无需另加分拣器补丁。

`mod.RegisterSiloAmmoOverride` 和 `mod.RegisterEjectorAmmoOverride` 的回调接收球体、星球编号、实体编号。按优先级从高到低、同级按完整键排序，同一模组重复登记局部键会替换。其次尝试 `.ResolveRocket(...)` 或 `.ResolveSail(...)`。有效返回值只请求该物品。返回 0、越界或抛错则继续，异常会记录。最后查询候选列表，保留列表内的当前物品，否则首项优先。`sphere.ResolveSiloAmmo(planetId, entityId, currentItemId)` 与 `sphere.ResolveEjectorAmmo` 只查询首选项，无匹配时返回当前物品。

空仓时分拣器还能送入其他候选，按声明顺序填充剩余空槽，第三方占用的槽位会减少可用数量。首批入仓后只补同种，耗尽后重新开放选择。切换到不接受库存物品的规则时先停补，耗尽后再换。规则退出时只恢复本局由 DSPCore 改写且仍由它管理的物品。普通恒星没有覆盖规则时保留第三方选择。

### 接收器

`AllowPowerMode` 默认开启。用 `.AddReceiverProduct(itemId, productHeat, allowAutoPile)` 追加产品，热值必须为正。静态物品编号范围为 1 到 11999。动态编号用 `.AddReceiverProduct(resolveItemId, productHeat)`，两种写法默认关闭自动堆叠。产品不匹配时停止申请功率。`AllowAutoPile` 只影响传送带，按库存、物流站集装等级和四层上限出料。接收器面板和 `mod.RequestReceiverProduct(planetId, generatorId, itemId)` 共用同一路径，生成器编号 0 表示全星球，物品编号 0 表示发电。单机玩家或主机本人切换单台接收器时，整件产物先退回背包，放不下的留在原机，腾出空间后可重试。批量切换、远端请求和蓝图粘贴会跳过仍有整件库存的接收器，远端请求不会把产物退给主机。客户端按主机确认的模式切换，清除旧模式的本地库存副本，不再退款。重复同步相同模式会保留新产物。复制粘贴与蓝图使用带标签的参数块，恢复时按当前注册的产品热值校验。

## 编辑器、星图与保存

`FormatOverview`、`FormatSphereInfo` 和 `FormatPowerDesc` 在选择器建立时提供文字。遥测变化后调用 `mod.RefreshMegaStructureEditor()` 请求刷新。`.OnEditorStarChanged` 提供目标和侧栏可见性。`mod.RegisterStarmapToggle` 与 `mod.RegisterStarmapCursorInfo` 分别添加独立开关和恒星悬停信息，请使用唯一 ID。

首次注册自动接入 DSPCore 存档和联机。只有非原版分配写入侧车，加入房间时交换完整分配表，加载星球时同步接收器模式。客户端会话激活后，入房快照会先应用，快照前与暂存期间收到的实时状态按到达顺序重放，快照完成后的实时状态立即生效；主机拒绝分配或接收器请求时，会向请求玩家定向发送 `DSPCore.MegaStructures.state` 拒绝回告并附带原因，客户端记录日志并保留最近一次拒绝原因。联机双方安装相同的玩法模组、DSPCore 和 Nebula。DSPCore 检测到 Nebula 后自动加载包内的 `bridges/DSPCore.NebulaAdapter.bridge`。

入房期间最多暂存 1024 条实时状态。超限后丢弃新包并警告一次；此时若收到新快照，客户端会丢弃不完整的队列，改用新快照。未收到新快照时仍会处理已接收的包，丢失的变化需重新同步。切换世界会中止旧快照的重放。

## 逐顶点映射

游戏会压缩距相机超过 10,000 米的深度。只缩放巨构中心会让内环穿到外壳前面，因为环上各点到相机的距离不同。长条网格也要沿长度细分，三角形内部的深度由顶点插值得出。

用 `StellarVirtualMapping.ComputeRelativePosition(star, GameMain.localPlanet)` 获取双精度原点。在行星上，框架会对恒星与行星的位置差做逆旋转。在太空中，框架会减去玩家的宇宙坐标。用 `GetDysonSphere(GameMain.data, star)` 按 `star.index` 查球体，越界或缺失时返回 `null`。`star.id` 从 1 开始，用它作下标会错取下一颗恒星。

### 方案 A · 自定义 Shader

初始化时调用 `StellarVirtualMapping.CreateOversizedBoundsClone(sourceMesh)`，用副本提交真实世界矩阵。这样 Unity 在执行顶点着色器之前就能保留远处的网格，共享的 `PrefabDesc.mesh` 也会保留原包围盒。释放时销毁副本。顶点动画和世界变换完成后，在投影前插入以下代码。

```hlsl
float3 delta = worldPos - _WorldSpaceCameraPos;
float r = length(delta);
if (r > 10000.0)
    worldPos = _WorldSpaceCameraPos + delta * ((log(r * 0.0001) + 1.0) * 10000.0 / r);
o.pos = mul(UNITY_MATRIX_VP, float4(worldPos, 1.0));
```

### 方案 B · 复用现有材质

如果 Shader 不做虚拟映射，为每个独立绘制的部件创建一个 `VirtualMappedMesh`，传入可读网格。每帧调用 `Draw`，传 `GameCamera.main.transform.position` 和缩放后相对原点的包围半径。包围球完全位于 10,000 米以内时直接提交静态副本。首次超出时创建动态网格和数组，以后复用。`TransformVertices` 只旋转法线和切线方向，保留切线 `w`，映射后的顶点按单位矩阵提交。`Draw` 绘制子网格 0，同一帧的不同位姿需要各自的实例。销毁部件时调用 `Dispose()`。

使用 `_VertaBuffer` 的材质会覆盖 CPU 写入的顶点。若模型要固定在展开状态，趁 `buffer.data` 仍在内存时用 `BakeVertaFrame(sourceMesh, buffer, buffer.frameCount - 1)` 烘焙末帧，再用 `CloneMaterialWithoutVertaAnim` 关闭材质副本的 `_ENABLE_ANIM`。帧号从 0 开始，顶点数须匹配。数组重载按 `frameStride` 和 `vertexSize` 读取位置、可用的法线与切线，颜色沿用网格。调用方负责销毁烘焙副本和材质副本。见[使用场景](Examples/StellarVirtualMapping.md)和[代码](Examples/StellarVirtualMappingExample.cs)。

虚拟映射接口会校验输入：`TransformVertices` 要求源和目标数组非空且各顶点通道长度一致；`NeedsVirtualMapping` 要求中心距离与包围半径为有限非负数；`CreateOversizedBoundsClone` 要求半边长是有限正数且不会溢出包围盒尺寸；`BakeVertaFrame(sourceMesh, ...)` 要求源网格可读。无效输入会抛出 `ArgumentNullException`、`ArgumentException` 或 `ArgumentOutOfRangeException`。

## 编辑器面板事件、功率栏标题覆写与跨模组接收器调整

- 监听戴森球编辑器恒星切换或面板显隐时，调用 `mod.OnMegaStructureEditorStarChanged(callback)` 并保留返回的句柄，卸载时释放。每次变化只触发一次。`.OnEditorStarChanged(callback)` 会按登记类型逐个触发。
- 如需在编辑器功率详情栏替换原版标题，用 `.FormatPowerLabels(...)` 返回 `MegaStructurePowerLabels` 即可，切回其他巨构或关闭编辑器时自动恢复原版文案。
- 跨模组调整已注册巨构的接收器产品或热值时，使用 `mod.UpdateReceiverProducts(key, transform)` 安全替换列表并刷新界面，更新后重新查询即可取得新快照，已有快照保持不变。
