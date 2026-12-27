# 旧库重叠功能接管

保留旧库及其依赖。DSPCore 在 `Awake` 安装自身游戏补丁后检查已加载的插件，`Start` 再检查一次。版本、方法、字段或游戏挂点不符合下表时，原库继续工作。调用发生在接线之前时，已完成的写入不会重放。

| 已核对的旧库 | DSPCore 处理的调用 | 仍由旧库处理的情况 |
| --- | --- | --- |
| CommonAPI 1.6.7 翻译 | `LocalizationModule.RegisterTranslation` 的两个或四个字符串参数重载将英语、中文和法语译文登记到 `Resources`。可立即用 `ModResources.Translate` 查询。游戏在语言表加载或刷新时写入对应槽位。重复提交相同译文复用已有记录。 | 旧库已排队的键、已有原版键、冲突文本、字典重载和 `EditTranslation`。 |
| CommonAPI 1.6.7 分页 | `TabSystem.RegisterTab` 保留首次登记的对象和编号，`GetTabId` 与 `TabSlot.TryGet` 共用该槽位。物品、配方和制造器界面各自确认按钮已创建后，才从本次旧按钮列表中隐藏对应页。 | 冲突、未投射的页、普通 `GetAllTabs` 查询、旧按钮选择和配方选择逻辑。 |
| CommonAPI 1.6.7 按键 | 两个泛型注册入口共用 `PressKeyBind.Init`。DSPCore 按原 `BuiltinKey` 名称、编号和组合键登记，接线前的声明也会在安装或创建按键页时检查。已显示的行不再追加。 | `GetKeyBind` 返回原对象。自定义轮询、旧键位文件和编号迁移保留。键冲突或数组未就绪时保留旧行。 |
| LDBTool 3.0.3 原型 | `CreateProtos` 调度 `PreAddDataAction` 和前置队列。`FinalizeProtos` 依次调度 `PostAddDataAction`、后置队列和 `EditDataAction`。`AddProtos` 的物品、配方、科技、教程、信号分组经 `Select` 确认对象一致后才略过旧插入。最终缓存刷新后调用原 `SetBuildBar` 并设置 `Finshed`。 | 保留原编号配置、`GridIndex`、队列和浏览器。不支持或冲突的组保留原插入。无法排队或读取数据表时保留原挂点。 |
| LDBTool 3.0.3 建造栏 | `SetBuildBar` 在加载前沿用原队列的最后一次写入。清队列时和加载后的直接调用通过 `BuildBar.GetAll()` 可查的第一行默认绑定投射，玩家覆盖继续优先。BuildBarTool 下排也经此入口。 | 静态表尚未就绪、越界、缺失物品、分类 9 的迁移槽和隐式上排索引。绑定冲突时本批新增默认值回滚，队列交回旧库。 |
| BuildBarTool 1.0.4 | `PostLoadData` 按分类检查上排 `protoIds`。分类 1–9、按钮 1–10 中整类可用的声明进入第二行，旧投射期间只隐藏这些编号，结束后恢复原声明供判重。 | 已有旧上排、`BuildIndex` 隐式上排、缺失或冲突的格子使整类保留原处理。强制显示及旧的重绑兼容模式也保留原处理。 |
| DSPModSave 1.2.2 | 同一个插件实例同时实现 `IModCanSave` 和 `ICoreSaveHandler`，三个接口方法指向相同实现，且框架内部登记的旧存档导入使用相同旧键、导入方法及加载阶段时，只由 DSPCore 执行这些回调。缺失原生块时按已声明选项读取 `.moddsv`，后续写入 `.dspcore`。 | 未明确选择旧块导入、改名、不同方法或实例，以及只有旧接口的插件继续使用原流程。其余 `.moddsv` 块由旧库读写。没有全局迁移。 |

旧接口没有提供调用方身份，接管的分页、按键和翻译归入 CommonAPI，原型及编辑回调归入 LDBTool。分页短名重名时可用 `dsp.common-api.CommonAPI:分页ID` 查询。


已接管的存档块不再同步写入 `.moddsv`。移除 DSPCore 后，旧文件里可能缺少该块或保留旧值。撤销或替换 DSPCore 注册、退出框架时恢复仍然有效的旧处理器。旧库手动移除的处理器不会复活。

错误诊断文本的 `Legacy Plugin Takeover & Coexistence` 段显示本次会话中每项能力最近的路由和回落原因。安装失败时只撤销该能力本次新增的补丁。`Pending` 表示尚无路由结果，`Routed` 表示存在实际接管调用，`Fallback` 表示只观察到回落，`Partial` 表示两者都发生过。状态仅覆盖上表中的入口。

`LegacyTakeoverTests.cs` 和 `LegacyRoutesTests.cs` 用逻辑桩覆盖登记、查询、重复调用、回落及清理。实机验收需分别单独加载 DSPCore 和搭配上述旧库。核对每个译文键一个槽位、每页一个可点击按钮、每个按键一行且重绑重启后仍生效、每个原型一次插入和编辑、每个建造栏格一个按钮、每次存读一次对应回调，并检查另一旧模组仍可读写自己的块。
