# 3 · 哪个错误会让测试失败？

[作者调用](DESIGN.md) · [运行与兼容](RUNTIME.md) · **先读反例，再看证据层级。** 表中写的是用例内容，具体构建的通过记录随交付提供。没有对应版本的实机记录时，实机结论一律待验。

## 先检查预期从哪里来

物品的 `Name` 是键。给 `machine.key` 配上中文“交互塔”和英文“Interaction Tower”，先后切到中文、英文、中文。这三次显示名应随语言变化，键始终保留。若测试只断言 `Name == name`，直接把键复制给显示名就会通过，玩家却只能看到键。

[原版托管方法用例](../tests/DSPCore.LogicTests/InstalledContentTests.cs) 在独立环境中运行安装版 `RefreshTranslation`，用预设语言表分别核对物品、配方、科技和缺翻回退。它也调用游戏的文本图标解析，验证大小写、带名称和纯图标、超过六位及缺终止符。语言设置界面能否刷新已打开的窗口，要进游戏观察。

## 重点场景

从 [逻辑测试入口](../tests/DSPCore.LogicTests/Program.cs) 或 [UI 布局入口](../tests/DSPCore.UiLayoutTests/Program.cs) 按首列定位。逻辑桩模拟游戏对象，布局工程运行布局实现并模拟 Unity 控件。每行末列标明证据和最容易漏掉的下一步。

| 用例 | 正向结果 | 反例与不应发生的副作用 | 证据及边界 |
| --- | --- | --- | --- |
| `RecipeExampleRegistration` `TutorialExampleRegistration` `ProtoPipelinePhaseTests` | Data 后能查回示例配方与指引，更新阶段能读到执行数据 | 迟注册不占编号，过期构建器不能改堆叠，下个回调仍执行 | 逻辑桩，真实缓存刷新另验 |
| `CompleteRecipeOrNothing` `ProtoPipelineInvalidUnlockTests` | 合法科技保留正确的解锁对象 | 错误引用不能留下残缺配方或破坏相邻科技 | 逻辑桩，核对最终 LDB |
| `RecipeContentFileTests` `TabOwnershipAndPosition` | 限定分页引用指向对方，本地分页指向自己 | 文件创建失败后不得继续改原版格位 | 逻辑桩，未覆盖任意 C# 往返 |
| `RecipeCategoryTests` `RecipeTypeAuthoringTests` | 机器接受自己声明的类别，普通制造保留 | 同为 20 的另一个类别不能混用，空熔炉不能覆盖制造台或预建筑 | 逻辑桩，类别兼容路径与作者入口分开验证 |
| `GroupedBuildBarTests` `BuildBarConflictsAndOverrides` | 两个模组正反序注册，5+2、8+8、12+8 按组排布 | 占位不覆盖玩家清空或重绑，旧提供者不能注销新提供者 | 逻辑桩，热键实操另验 |
| `BlueprintOtherPaste` `BlueprintVetoAndCount` | 同物品 Other 显式批准后应用块，预建筑按有效长度读取 | 类型不符或取消不写入，缓冲区尾部旧数据不能复活 | 逻辑桩，实机复制和建造另验 |
| `EntityUpgrades` `ParallelFactoryTicks` | 升级后按新原型匹配组件，主线程按阶段更新 | 防止保留错误组件、工作线程重复分派 | 逻辑桩加任务表 IL，等待成本未测 |
| `ProliferatorStackBoundaryTests.Run` | 卸载后背包容量恢复 100，150 件和 333 点仍在 | 不能截断超量或改写第三方燃料容器 | 逻辑桩，真实后期档另验 |
| `SaveContextRegistrations` `StrictSaveImports` `GlobalSaveOverview` | 读写按所属模组分开，旧全局块可以迁移 | 导入拒绝不能当作缺块继续 | 逻辑桩，真实存档跨整合包另验 |
| `VirtualStatsPendingRoundTrip` `VirtualStatsMutationBoundary` | 缺少提供者时再保存，重新登记能取回历史 | 帧中注销不能移走邻居，损坏数据不能抹掉待恢复历史 | 逻辑桩，工作线程压力另验 |
| `MegaReceiverAuthority` `MegaTickIsolation` | 主机切换只退一次 3 件，客户端重放不重复支付 | 重复同步保留新产出，回调抛错不中断其他订阅 | 逻辑桩，球壳部分写入另验 |
| `MenuWindowUpdateAndDialogEscape` `ReleaseOnlyOwnedInputFocus` `ReinspectClosedBuildingWindow` | 关闭后重选同一建筑能再开窗，顶层对话框先处理 Esc | 释放输入焦点不得清掉别人的选中项 | 逻辑桩，原版窗和输入法另验 |
| `UI.PublicLayoutApiRoundTrip` `UI.PreviewFailureRestoresPreviousStateAndCleansPartialControls` | 布局通过公开入口往返 | 预览中途失败要恢复原状态并清掉半成品 | UI 布局，像素、遮挡与命中另验 |
| `LegacyTabRouting` `ProtoPipelineLegacyLifecycleTests` `LegacyBuildBarRouting` `LegacySaveRouting` | 分页保留槽位，前后队列、编辑、建造栏依次执行 | 重复插入、重复回调或接管失败留下半批结果均需检查 | 逻辑桩加旧库 DLL 契约，混装另验 |
| `MultiplayerDeliveryOwnership` `NebulaScopedClientDelivery` | 入账、退款与排队合计 40 件、16 点 | 换人复用编号不能结算旧请求，重复回执不能重复退款 | 逻辑桩，真实网络断线与重连另验 |

## 证据能支持哪些结论？

| 层级 | 核对方法 | 证据失效或尚缺的条件 |
| --- | --- | --- |
| 接口与文档 | [双配置检查](../tests/verify-public-api.ps1) 编译模板、示例和编辑器导出，检查公开面与 XML。[审查脚本](../tests/verify-review-docs.ps1) 比对精选签名、示例正文、插件安装调用、特性分布、本页用例登记和三页文件链接 | 只列精选入口。新增场景要扩充检查列表，人工对照实际断言与原版依据，不能靠刷新标记区放行。 |
| 逻辑与布局 | [正序、逆序与布局](../tests/run-logic-tests.sh) 检查结果和残留状态 | 桩无法证明 Unity 调度、资源加载和输入命中。 |
| 本机 DLL | [游戏与 IL](../tests/verify-proto-id-il.ps1) 检查真实托管方法、屏障顺序和选择器改写。制造器与掉落筛选的绘制和命中四处都要各替换一个行边界，保留其他常量和标签。另核对 [Nebula](../tests/verify-nebula-delivery-il.ps1)、[旧库](../tests/verify-legacy-il.ps1) 和 [注入](../tests/verify-preloader.ps1) | DLL 或补丁变化须重跑。第九行能否看到并点击要实测。 |
| 实机与性能 | [单机记录](../tests/verify-smoke-evidence.sh)、[双端记录](../tests/verify-nebula-smoke-evidence.sh) 配合混装对照，核对数量、次数、旧档、真实画面和帧耗时 | 缺同版日志、旧证据早于相关改动或只有插件编译时均标待验。特别关注两个屏障的空闲开销。 |

**待实测**　工厂同步等待、第九行可见与命中、真实旧档迁移、旧库混装、巨构预设失败后的几何、双端重连和外部盲测均需对应构建的证据。复审时在交付记录中逐项标明已验、过期或未验。

## 外部盲测与交付记录

从 [六类任务](DESIGN.md) 选与改动相关的场景。外部 AI 用全新会话，只给玩家需求、同版发布包和正常开发依赖。不给本仓源码、历史会话、方法提示、测试答案或内部规则。先封存首次生成、编译与运行结果，再允许查错。两位作者分开做同名键任务，交叉换序验收。盲测若缺依赖，单列环境阻塞。不要把无法启动记为接口失败。

每次交付记录构建提交与包哈希、游戏和依赖版本、用例与对照、实际结果、日志位置、未验原因。双端记录两端实际加载版本。外部盲测另记首次成功数与总数、求助、猜错的方法、额外补丁、耗时和消耗。保留未经提示的首版代码，排查复现问题后再判断应改接口、示例还是说明。
