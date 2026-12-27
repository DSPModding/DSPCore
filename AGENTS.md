# AGENTS.md - DSPCore Development Guide

This file is the long-term workflow source for AI agents working in this repository.

本文档是 AI agent 在本仓库工作的长期工作流事实源。

## Project Overview / 项目概览

- Project name: `DSPCore`
- 项目名：`DSPCore`

- Thunderstore package target: `DSPModding-DSPCore`
- Thunderstore 包名目标：`DSPModding-DSPCore`

- Root namespace: `DSPCore`
- 根命名空间：`DSPCore`

- DLL name: `DSPCore.dll`
- DLL 名称：`DSPCore.dll`

DSPCore is a new common framework standard for Dyson Sphere Program mods. It is not a personal namespace library and must not use `MLJ` in new public namespaces.

DSPCore 是戴森球计划模组的新通用底层标准。它不是个人命名空间库，新公开命名空间不得使用 `MLJ`。

- Code projects: `DSPCore`, `DSPCore.Preloader`, `DSPCore.NebulaAdapter`, and `DSPCore.Packaging`.
- 代码项目：`DSPCore`、`DSPCore.Preloader`、`DSPCore.NebulaAdapter` 和 `DSPCore.Packaging`。

## Design Principles / 设计原则

- **Choose the best design regardless of its source.** Compare vanilla, existing mods and DSPCore on the same real author task. Check the actual calls, compatibility, runtime cost and maintenance burden. Adopt the better design even when it replaces DSPCore’s approach. Remove redundant layers and entry points. Prior code, tests and time spent never justify keeping an inferior design or adding workarounds to preserve it.
- **谁的设计更好就用谁的。** 用同一个真实作者场景对照原版、现有模组和 DSPCore，核对实际写法、兼容性、运行开销和维护成本。其他方案更好就直接采用，替换原设计并删去多余的封装和入口。严禁因已经写了代码、做了测试或投入了时间，就保留劣势设计或继续给它打补丁。

Read [AI-WORKFLOW](docs/AI-WORKFLOW.md) before API design, new capabilities or architecture reviews. Enforce vanilla ownership, automatic scoping, composability, gameplay boundaries and idle-cost checks. Before changing public APIs, show the user the half-page contract in [AI-WORKFLOW](docs/AI-WORKFLOW.md). Reuse an approved contract. Keep the interactive human review workbench ([docs/review/index.html](docs/review/index.html), sourced from [docs/review/modules.json](docs/review/modules.json) + real compiled examples + `DSPCore.dll`/`DSPCore.xml`) free of AI process boilerplate and synced with implementation; record independent blind trials and in-game evidence separately.
设计接口、新增能力或复盘架构前先读 [AI 开发准绳](docs/AI-WORKFLOW.md)，沿用原版机制，核对自动归属、四类组合、玩法边界与空闲开销。公开 API 变更先给用户看半页契约，已有明确批准的同一契约沿用。同步维护面向人类作者的交互式审阅台（[docs/review/index.html](docs/review/index.html)，由真实已编译示例与 `DSPCore.dll` 自动生成数据，严禁塞入 AI 流程废话），交付时单列外部盲测、混装、双端和性能的实际证据或缺口。

- Keep the interactive review site data verified via `tests/verify-public-api.ps1` in both configurations. For every change, update `docs/review/modules.json` as needed, refresh `docs/review/index.html` with `powershell -NoProfile -File tests/verify-public-api.ps1 -Configuration Release -UpdateReview`, inspect the embedded examples in the refreshed page and review the diff, then re-run both Debug and Release checks.
- 双配置 `tests/verify-public-api.ps1` 强制校验单文件交互式审阅台 `docs/review/index.html` 内嵌数据与 `DSPCore.dll`、示例、补丁及测试入口一致；每次改动都必须用 Release 的 `-UpdateReview` 刷新 `docs/review/index.html`，核对页面内嵌示例和差异，再复跑双配置校验。
- Discuss feedback and confirm API changes in chat. Keep the review page read-only, with normal text selection and code copying. Do not add web feedback, ratings, approval controls or selection popups.
- 用户直接在对话中粘贴问题并确认接口方案。审阅台只供浏览、选中文本和复制代码，不添加网页意见、评分、审批或选中弹窗。
- Keep local discussion and progress in one personal task draft under `.codex/drafts/`. Archive finished drafts and temporary output under `.codex/trash/<timestamp>/`. Keep recoverable evidence and migration plans. Never use drafts as authoritative API lists or build inputs.
- 每人每个任务在 `.codex/drafts/` 续记讨论、决定、进度和证据。临时产物放 `.codex/tmp/`，收尾把已完成草稿和临时文件移至 `.codex/trash/<timestamp>/`，标明证据位置和待办。保留有效迁移计划。长期规则回到所属正式文件，禁止在草稿维护接口快照、复制手册或让构建依赖本机草稿。永久删除需明确授权。

## Mandatory self-review and audits / 强制自审与审计

Apply these checks to every feature, fix and refactor before committing. A later audit is no substitute for self-review.
每次开发、修复和重构都必须在提交前完成以下适用检查，日常自审由实现者负责，不留到专项审计。

**When feedback covers only part of a proposed task, treat the other items in that proposal as accepted. Implement and verify independent, undisputed items first without asking again. Then investigate and discuss only the points the user raised. Pause only work that actually depends on an unresolved decision.**
**多项任务中，用户只纠正或质疑其中几项时，原方案里未提异议的其余事项视为已同意。先直接修改并验证无争议、可独立完成的部分，无需重复确认；完成后再查证、讨论用户指出的问题。只有确实依赖未决事项的部分才暂停。**

1. **Define the contract.** Before coding, identify input limits, call order, state ownership, lifecycle, failure behavior and observable acceptance criteria. Include existing behavior that must survive the change.
   **编写前明确契约。** 确定输入范围、调用顺序、状态归属、生命周期、失败时的行为和可观察的验收结果，列清需要保留的既有行为。
2. **Enforce invariants.** Make each public entry initialize what it needs or explicitly enforce its prerequisites. Validate declarations and imports before values drive allocation, iteration or indexing. Keep valid values distinct from lookup failure codes.
   **实现时消除非法状态。** 每个公开入口自行完成必要初始化，或显式校验前置条件。作者声明和导入数据用于分配、循环或索引前先校验范围。区分合法值与查找失败码，避免依赖隐含的调用顺序。
3. **Challenge the implementation.** Reread the final diff, complete affected routines and direct call chains. For each affected public entry, trace a normal call and a concrete counterexample. Check direct, repeated and out-of-order calls, empty or extreme inputs and interactions with other mods as applicable.
   **写完主动找反例。** 重读最终 diff、受影响的完整实现及直接调用链。逐个从受影响的公开入口推演正常用法和具体反例，按场景检查直接调用、重复或乱序调用、空值、极端值及多模组组合。
4. **Trace state across modules.** In self-review and audits, follow data from entry to final use and cleanup, including Harmony and vanilla execution order. Check open/close/destruction, registration/override/removal, save/load/migration, failure exits and callback reentry. Verify old cleanup preserves new state. File checklists track reading coverage only.
   **跨模块追踪状态。** 自审和审计都要沿业务链从入口追到数据最终使用和清理，核对 Harmony 与原版执行顺序。按场景检查创建、打开、关闭、销毁，注册、覆盖、删除、恢复，存档、读档、迁移，以及异常退出和回调重入。确认旧会话清理保留新状态。逐文件清单只记录阅读覆盖范围。
5. **Fix the cause.** Identify the broken invariant, inspect all overloads, equivalent implementations and affected callers, then recheck the original failure and adjacent boundaries. Report out-of-scope findings with location and impact.
   **修复追到根因。** 找出被破坏的约束，排查全部重载、同类实现和受影响的调用方。修复后重新核对原故障和相邻边界，检查有无新回归。范围外问题记录位置和影响。
6. **Verify the evidence.** Run the applicable checks under Build Commands. Confirm regression cases reach the faulty path and would fail on the original defect; check observable results and side effects. Report the counterexample and outcome, separating static review, build, logic tests, IL checks and in-game verification. List missing or failed required checks as pending or blocked.
   **核实验证证据。** 按下文构建命令执行适用检查。确认回归用例走到故障分支，断言能在原缺陷下失败，并检查实际结果和副作用。交付时简述关键反例和核对结果，区分静态自审、编译、逻辑测试、IL 核对和实机验证。必验项缺失或失败时单列待验收项或阻塞原因。

## Cross-module regression gates / 跨模块回归验收

- Derive assertions from the caller's contract. Audit existing expectations first. For fixes, reproduce the failure before editing production code, then rerun the same case. Record blocked checks separately.
- 从调用方需要的结果推导断言，先核对旧测试的预期。修复前先复现，修复后重跑同一用例；受阻项单列。
- Exercise sequences across public APIs, runtime hooks and cleanup. Include two independent mods and an unaffected vanilla control where applicable. Check final state, callback order and counts, data conservation and resource release under cancellation, exception, reentry, duplicate, late and out-of-order calls.
- 测试贯穿公开入口、运行时挂点和清理。适用时组合两个独立模组并保留原版对照；故意取消、抛错、重入、重复、延迟和乱序调用，核对最终状态、回调顺序与次数、数据守恒和资源释放。
- Identify one authority per state and pair every acquisition with all release paths. Inspect every implementer of shared mechanisms and every producer and consumer of expanded vanilla limits. Verify game ordering and unmodified branches against installed IL; stubs alone cover only simulated behavior.
- 每项状态明确权威来源，逐一核对资源获取和全部释放路径。统一机制查全体实现，扩展原版上限查全部生产者与消费者。游戏调用顺序与保留分支核对本机 IL，桩测试只证明模拟行为。
- For audits, track each issue in a task draft by scenario, counterexample, result and evidence. Append new findings. Check off only after the applicable checks pass; distinguish disproved reports from fixes.
- 审计用任务草稿逐项记录场景、反例、结果和证据。新问题追加，适用验证通过才勾选；证伪与修复分开记录。

- Each test must identify the observable contract, an independent source for its expected result and a plausible defect it catches. Exercise real entry points. Verify persisted, displayed or dispatched results and unaffected controls. Never mirror production assignments, teach a stub the answer or change expectations solely to turn a failure green. Recheck existing tests and keep every valid counterexample when rewriting.
- 每个测试必须能说明可观察契约、独立的预期依据和能抓住的真实反例。从真实入口验证落盘、显示或回调结果及不受影响的对照。禁止复述实现赋值、用桩直接制造预期、为通过测试而改断言。重写时逐项核实旧预期并保留有效反例。

## Public API acceptance / 公开接口验收

- Infer current and future modding scenarios from game data structures, execution order and lifecycles. Use existing mods to check assumptions. A scenario grounded in source needs no existing caller. Start with a minimal compilable example. Separate advanced, cross-mod and diagnostic examples. Chain optional policies on the returned context and inherit the assembly, configuration, resource root and object identity. Keep lifecycle ordering and cleanup inside the framework.
- 从游戏源码的数据结构、执行顺序和生命周期推导当前及潜在的模组需求。用已有模组验证判断，不能因暂无模组使用就否决有源码依据的场景。先写最小可编译示例，进阶、跨模组和诊断另列。启动策略在绑定后的上下文上按需链式声明，自动继承程序集、配置、资源根和已有对象身份。初始化、输入隔离和清理由框架负责，默认保留原版行为。
- Start from the final call. Hide definitions and comments and check that the action, object, every argument and timing are clear. Use game names. Discover mod-owned registration and configuration through `mod.`, extend existing game objects directly and reserve static calls for owner-independent global queries. Select owner and source once and collect required inputs together. Keep one path per operation. Use direct calls for simple tasks. Chain optional settings on that operation. Reserve callbacks for work that will run. Keep options lambdas, nested dictionaries and internal IDs out of ordinary calls. Examples explain when, why and what changes. Keep unrelated concepts and optional policies out of introductory examples. Explain overrides separately with the scenario that needs them.
- 从作者最终调用反推，遮住定义和注释也应看懂动作、对象、每个实参和时机。沿用游戏原名。模组主动注册和配置从 `mod.` 发现，已有游戏对象直接用对象扩展，只有无归属的全局查询才走静态。归属和来源只选一次，必需信息一次收齐。同一操作只留一个入口，简单调用不强行链式。可选项直接链到本次操作，回调留给真正要执行的工作。普通路径不塞 options Lambda、嵌套字典或内部 ID。示例讲清时机、原因和结果。入门只写完成任务所需的内容，不引入无关概念或可选策略。需要覆盖默认行为时，另列适用场景。
- Generalize feedback by cause across related calls, scenarios, examples, docs and the review page. Fix all approved instances together. For breaking changes outside the approved scope, report representative calls and recommendations for discussion.
- 用户指出一点，就按原因横查同族调用、同类场景、示例、文档和审阅台，一次处理已批准范围内的同类问题。跨域或超出已批准契约的破坏性变更只汇总代表性实际调用和建议，留在对话中确认。
- Name the observable action and its scope. A source alone (`FromXxx`) cannot tell authors whether a call loads data or registers it for game-wide use. For every API proposal or revision, first write and review a complete mod author example from entry point to observable result. Present that code to the user before explaining tradeoffs. Label proposed calls and distinguish them from compiled examples. Remove steps that require no author decision and objects the caller has no reason to keep. Use disposable handles for subscriptions. Use Create for construction, Load for reading, Register for submission, Bind for association, On for subscription, TryGet for optional lookup and Resolve for computed results.
- 方法名要说清执行什么动作、结果对谁生效。禁止只用来源名 `FromXxx` 让作者猜调用后是仅加载供自己读取，还是已注册给游戏使用。每次提出或调整接口方案，都先以模组作者身份写完从实际入口到可观察结果的完整用例，自审并删去无需作者决策的步骤和无须持有的对象。向用户先展示这段代码，再解释取舍，标明哪些是拟议写法、哪些已经编译验证。订阅返回可释放句柄。构造用 Create，读取用 Load，提交用 Register，关联用 Bind，订阅用 On，可缺失查询用 TryGet，计算结果用 Resolve。隐藏内部设施。
- Minimize the public surface for complete author workflows. Maintain a task-oriented summary of the shortest working calls, inferred data and exceptional overrides. Before adding an entry, show which step existing calls cannot express naturally. Check that an author or AI can choose the right call from names and task docs, avoid unnecessary adapter classes and verify the result in game terms. Compile the examples and run tests/verify-public-api.ps1 in both configurations.
- 以最少的公开入口覆盖完整作者场景。汇总表按任务写最短可用调用、自动推导项及特殊覆盖方式。新增入口先说明现有调用在哪一步难以表达需求。核对作者和 AI 能否凭名称与任务文档选对调用、避免多写适配类，并按游戏中的可观察结果验证。两种构建均须通过 tests/verify-public-api.ps1 和示例编译。
- Create must receive enough information for usable content. Chain only optional choices. Keep parameter order consistent and use typed inputs. Never split a required group just to shorten a signature. Avoid positional nulls, adjacent switches and optional arguments before params.
- Create 一次收齐正常使用所需的数据，只有可选项才链式追加。类型明确、同族顺序一致，禁止为缩短签名拆散必填信息，禁止占位 null、相邻布尔开关与可选参数紧邻 params。
- Resolve only the current or explicitly requested language. Preserve same-language player overrides and existing game text, and show the original key on a miss. Do not infer a mod language or add language-order settings.
- 翻译只查当前或明确指定的语言，保留同语言玩家覆盖及已有游戏文本。缺译显示原键，不推断模组原生语言，不设置跨语言回退顺序。
- Validate visible items including identity, display, icon, text tag, type, stack and layout. Accept reliable inheritance or an explicit file source. Validate hidden items separately. Building creation combines item and model registration. Models remain independent for megastructures and other consumers.
- 普通可见物品核对稳定身份、显示信息、图标、文本标签、类型、堆叠和位置。允许可靠继承和文件提供，隐藏物品单独校验。建筑组合物品和模型，模型可独立供巨构等对象使用。
- Use named input and output arrays for recipes. Declare unlocks once. Check vanilla initialization order and cache invalidation against installed IL before writing derived data. Vanilla owns maincraft, preTech, empty-path recipe icon fallback and translation of Name into name. TextIconMapping accepts 1–6 ASCII letters or digits, case-insensitively. Test both text forms and boundary lengths.
- 配方按原料、产物两组数组声明，解锁关系只声明一次。写入派生数据前核对本机原版 IL、初始化顺序和缓存失效。主配方、前置科技、空路径配方图标及 Name 到 name 的翻译交由原版。文本 IconTag 限 1 至 6 位 ASCII 字母或数字，大小写等效，覆盖纯图标和带名称两种写法及长度边界。
- Verify a complete building, two components, three recipes and one shared technology from declaration through load. Separate human task guidance from AI integration instructions. Use the same validation for code and file input, stable identities in editor exports and explicit research cost units.
- 按一个建筑、两个组件、三个配方、同一科技的完整场景验证声明到加载。人用任务说明与 AI 接入规范分开。代码与文件输入共用校验，编辑器导出使用稳定身份，研究成本写清单位。

## Architecture Rules / 架构规则

- **Bind the author's own GUID exactly once.** `DspCore.Bind(this)` reads BepInEx metadata. Only the initial binding may accept the author's own GUID. Give every binding policy a default. Total conversions chain `mod.AsVanillaOverhaul()`. Additional exclusive domains are optional. Every later author operation must inherit ownership from `ModContext` or a scoped object it creates. Provide `mod.Xxx(...)` via `this ModContext mod` extensions in the owning capability. Never ask authors to pass their GUID again, including through `mod.Guid`, constants, descriptor fields, overloads, or manually qualified local keys. Only external targets use another mod's identity. Check all affected APIs, examples, documentation and two-mod isolation before committing. If a scoped entry is missing, add it first.
- **作者本模组的 GUID 只声明一次。** `DspCore.Bind(this)` 自动读取 BepInEx 元数据，只有首次绑定允许显式传入本模组 GUID。所有绑定策略都要有默认值，整体重制按需调用 `mod.AsVanillaOverhaul()`，可同时声明附加排他域。此后所有作者操作由 `ModContext` 或其派生对象自动携带归属，在能力所属模块以 `this ModContext mod` 扩展提供 `mod.Xxx(...)`。**绝对禁止要求作者再次手填、传递或拼接自己的 GUID**，包括 `mod.Guid`、常量、描述对象字段、重载参数和本地键前缀。跨模组引用只指定对方身份。缺少上下文入口就先补入口。提交前核对涉及的全部 API、示例、文档及双模组归属隔离。

- Detect exclusive resource conflicts automatically, independently of registration order. An explicit total conversion claim excludes all other total conversions even when resources differ. Report owners and targets and block new games, continuation and loading on confirmed conflicts. Ordinary diagnostics stay advisory.
- 资源排他冲突由底层自动识别，与注册先后无关。原版整体重制即使修改范围不同也互斥。确认冲突后明确提示双方模组和冲突对象，阻止新游戏、继续游戏和读档。普通诊断只提示。

- New code uses `namespace DSPCore;`. Directory moves preserve existing public namespaces and signatures.
- 新代码使用 `namespace DSPCore;`。目录调整须保留现有公开命名空间与签名。

- Design DSPCore for new mods. Keep CommonAPI, LDBTool, DSPModSave and BuildBarTool loadable for hard dependencies. Limit intervention to overlapping framework functions. Maintaining individual legacy mods, reproducing entire legacy APIs and restoring deleted namespace shims are out of scope. Keep DSPCore independent of DSPModCompat.
- DSPCore 面向新模组设计。允许 CommonAPI、LDBTool、DSPModSave、BuildBarTool 正常加载，满足旧模组的硬前置依赖。只处理底层功能重叠，不维护单个旧模组、不复刻整套旧 API、不恢复已删除的旧命名空间转发层。DSPCore 独立于 DSPModCompat。

- **Runtime ownership target:** DSPCore owns each overlapping function. Route necessary legacy calls into the same DSPCore implementation and suppress only the corresponding duplicate work. Keep unrelated legacy behavior intact. Isolate detection in `DSPCore/Compatibility/Coexistence/` and routing and patch suppression in `DSPCore/Compatibility/Takeover/`. Keep legacy types out of author APIs and domain logic.
- **运行时接管目标：** 每项重叠能力由 DSPCore 统一管理。将必要的旧库调用路由到同一份 DSPCore 实现，只停用旧库中对应的重复处理，保留无关功能。旧库检测放在 `DSPCore/Compatibility/Coexistence/`，入口路由和重复补丁抑制放在 `DSPCore/Compatibility/Takeover/`。作者 API 和业务模块保持独立于旧库类型。

- Verify takeover per capability before suppressing legacy work. Check DSPCore alone and both libraries together, including legacy registration, lookup and exactly one game-side effect. Report actual routing and failures in diagnostics. Detection, slot reservation and policy flags alone do not establish takeover.
- 逐项核实路由生效后再停用对应的旧库处理。分别验证 DSPCore 单独运行和两库共存，检查旧入口注册、查询结果一致，游戏侧只执行一次。诊断报告实际路由状态与失败原因。仅检测到插件、预留槽位或设置策略标记时，仍按未接管处理。

- Public API must include bilingual XML summary: one Chinese sentence and one English sentence.
- 公开 API 必须包含中英文 XML summary：一句中文，一句英文。

- Author-facing API names must be checked against the source mod ecosystem before promotion in examples or README. When the caller already has a domain object, prefer a concise object extension method over a registry-style static call.
- 面向作者的 API 命名在写入示例或 README 前必须对照来源模组生态复查。调用方已经持有领域对象时，优先提供简洁的对象扩展方法，而不是要求作者绕到 registry 风格静态调用。

## Runtime & Performance Rules / 运行时与性能规则

- Never inject fields into `EntityData` in `DSPCore.Preloader`. Vanilla `EntityData` is 100% pure value types and `PlanetFactory.entityPool[]` can scale past 1M entities; adding fields bloats every belt/building, and adding any reference field forces GC scans over the entire pool. Per-entity component storage belongs in lazily allocated per-planet sparse arrays (`EntityLifecycleRuntime`).
- 禁止在 `DSPCore.Preloader` 中向 `EntityData` 注入字段。原版 `EntityData` 全部为纯值类型且 `PlanetFactory.entityPool[]` 后期可达百万级实体；加字段会放大全星区内存，加任何引用字段还会迫使 GC 扫描整块数组。实体组件存储必须放在按星球按需分配的稀疏表中（`EntityLifecycleRuntime`）。

- Keep items, recipes, techs and tutorials below 12000. Prefer recipes below 10000 to avoid overlapping history keys. Model ranges end at 2047 and prefer 1000..1499 because AstroKillStat loops through maxModelIndex. Standalone SignalProto IDs are below 1000. Encoded signals go up to 59999. Use `modGuid:key` across mods.
- 物品、配方、科技和教程编号低于 12000。配方优先低于 10000，避免历史计数键重叠。模型连续段最大到 2047，优先使用 1000..1499，因为 AstroKillStat 每帧遍历至 maxModelIndex。独立 SignalProto 编号低于 1000，编码后的通用信号最大为 59999。跨模组使用 `modGuid:key`。

- Preserve vanilla bytes for saves without active mappings and blueprints without managed references or tagged data. Keep blueprint projections private to sharing. Validate the embedded snapshot before any load callbacks and fall back to the sidecar only when the footer is absent.
- 无生效映射的存档、无受管引用及参数块的蓝图保留原版字节。蓝图投影只作用于分享副本。读档回调前先校验内嵌快照，缺少尾块才回退到侧车。
- Check model capacity, blueprint serialization and save hook changes against the installed game with `powershell -NoProfile -File tests/verify-proto-id-il.ps1`.
- 模型容量、蓝图序列化或存档挂点变化时，运行 `powershell -NoProfile -File tests/verify-proto-id-il.ps1` 核对本机游戏 IL。

- Map each saved proto reference once, before its first database lookup or inventory check. Rebuild indexed collections from their original slots. Keep load state out of header previews and clear it on every exit. Block changed loads if any required import patch fails. Validate import structure and preserved branches with the IL guard after building.
- 每个存档原型引用只转换一次，在首次查库或库存校验前完成。按原槽位重建索引集合，隔离存档列表预览，读档退出时清理上下文。任一必要导入补丁失效时阻止跨编号读档。构建后用 IL 脚本核对导入结构和跳转标签。

- Keep per-frame hooks (`DSPCorePlugin.Update`, `UIBuildMenu._OnUpdate`, `UI*Picker.TestMouseIndex`) and 60Hz × N-planet hooks (`PowerSystem.GameTick`, `FactorySystem.GameTick`, `FactorySystem.GameTickLabOutputToNext`, `SpaceSector.GameTick`) zero-allocation on the steady path: avoid per-frame LINQ, `GameObject.Find`, string concatenation, `Dictionary` copies, or uncached reflection boxing. Prefer versioned snapshots, dirty checks, active-hook counters, `factory.index` fast tables, and `DynamicMethod` field accessors.
- 每帧钩子（`DSPCorePlugin.Update`、`UIBuildMenu._OnUpdate`、`UI*Picker.TestMouseIndex`）与 60Hz × N 星球钩子（`PowerSystem.GameTick`、`FactorySystem.GameTick`、`FactorySystem.GameTickLabOutputToNext`、`SpaceSector.GameTick`）稳态路径必须保持零分配：禁止在每帧热路径做 LINQ、`GameObject.Find`、字符串拼接、`Dictionary` 拷贝或无缓存反射装箱；优先使用带版本号的快照、脏比对、活跃钩子计数、`factory.index` 直达表和 `DynamicMethod` 字段访问器。

- Keep batch proto registration (`BeginBatch`/`EndBatch`) and cross-mod `TryResolveId` at `O(N)` / `O(1)` using indexed sets rather than per-item `LDB` rescans; keep `InteropRegistry.Publish` and `TryInvoke` lock-free and zero-allocation using `ConcurrentDictionary` and copy-on-write subscriber arrays.
- 批量原型注册（`BeginBatch`/`EndBatch`）与跨模组 `TryResolveId` 必须通过索引集合保持 `O(N)` / `O(1)`，避免逐条重扫 `LDB`；`InteropRegistry.Publish` 与 `TryInvoke` 必须通过 `ConcurrentDictionary` 与写时复制订阅数组保持无锁、零分配。

- Verify stack-routing and Cargo-table changes against the installed `Assembly-CSharp.dll` IL. Keep stack routing on per-scope array lookups and preserve counts and spray points when capacity drops. Refresh all seven Cargo numeric arrays at lifecycle or settings boundaries and keep simulation ticks free of new work.
- 修改堆叠路由或增产表时，用已安装的 `Assembly-CSharp.dll` 核对 IL。堆叠按容器查数组，降容量时保留数量和增产点数。七张 Cargo 数值表在生命周期或设置变化时同步刷新，模拟 Tick 保持原有查表路径。

- Use Unity `Resources.Load<T>(path)` for all registered game resources regardless of source. Read JSON and binary data through `TextAsset.text` and `TextAsset.bytes`. Do not introduce parallel mod-specific readers. Domain APIs may interpret the data.
- 已注册的游戏资源统一用原版 `Resources.Load<T>(path)` 读取，与资源来源无关。JSON 取 `TextAsset.text`，二进制取 `TextAsset.bytes`。禁止另设模组专用读取入口。翻译等领域接口负责解释和使用数据。
- Index virtual icon prefixes without allocations in `Resources.Load(string, Type)` and normalize decoded PNGs to mipmapped ARGB32 before exposing them to proto icon atlases. See [Resources](DSPCore/Authoring/Foundation/Resources/README-EN.md#virtual-icon-paths).
- `Resources.Load(string, Type)` 查询虚拟图标前缀时保持零分配。PNG 解码后先统一为带 mipmap 的 ARGB32，再交给原型图标图集。见[资源文档](DSPCore/Authoring/Foundation/Resources/README.md#虚拟图标路径)。

## Build Commands / 构建命令

Primary verification:

```bash
dotnet build DSPCore.sln
```

Run the logic tests for changes to StableIds, fluent Builders, Interop, topological ordering, ModContext, BuildBar conflicts/caching, KeyBind caching, Options import/export or reactive entries, save blocks, automatic/collection or global saves, localization lookup, resource roots, icon loading or binding, virtual icon mounts, stack capacities, Cargo table modifiers, item or recipe types, cross-planet assembler recipe filtering, picker layout, blueprint parameter blocks, entity/planet/star/galaxy lifecycle or sparse lookup, model deep-clone projection, or legacy takeover policies:

Run the same tests for Production contract, provider, rate formula, machine matching or cache invalidation changes. Verify vanilla formulas against the installed game IL.
修改 Production 契约、提供器、速率公式、建筑匹配或缓存失效逻辑时运行同一套逻辑测试。原版公式须核对本机游戏 IL。

```bash
tests/run-logic-tests.sh
# Windows PowerShell direct alternative:
dotnet run --project tests/DSPCore.LogicTests/DSPCore.LogicTests.csproj
```

Runtime wiring guard for changes that touch startup assembly, Harmony patch targets, vanilla option/key-bind entries, GlobalData save bridge behavior, BuildBar hotkey binding, BuildBar extended rows, picker dynamic layout, error window buttons, entity/planet/galaxy lifecycle, blueprint parameters, model projection, virtual icon loading, simulation modifier startup, or save bridge:

```bash
tests/verify-runtime-wiring.sh
```

Use only the latest local build of `MengLeiFudge/nebula`'s default branch (`master`) for Nebula tests. It integrates upstream `master` and PRs #800–#803. Verify the loaded commit on both peers before accepting results.
联机测试只用 `MengLeiFudge/nebula` 本地主分支 `master` 的最新构建，当前包含上游 `master` 和 #800 至 #803。验收前核对主客机日志中的实际提交号。

Keep regression tests focused on a few important failure scenarios. Reuse existing cases where possible.
回归测试只覆盖少数重要故障，优先复用已有用例，保持代码简洁。

Smoke-mod guard for changes that touch manual in-game verification coverage, Options / KeyBinds / GlobalData / BuildBar / Errors / Multiplayer player-facing entry points, or Thunderstore packaging exclusions:

```bash
tests/verify-smoke-mod.sh
dotnet build tests/DSPCore.SmokeMod/DSPCore.SmokeMod.csproj
```

`tests/DSPCore.SmokeMod` is a manual in-game verification plugin and must not be added to Thunderstore packaging. It is allowed in `DSPCore.sln` so normal solution builds catch public API drift, but release packaging scripts must keep excluding it. Use `tests/install-smoke-mod.sh` to copy built DLLs into a test BepInEx profile and `tests/verify-smoke-evidence.sh` to check single-end BepInEx logs after a real game run, including UI pages, opt-in icon binding, opt-in recipe type projection, error reporting, offline multiplayer behavior, and opt-in automatic Nebula host/client behavior. The content projection smoke option is disabled by default and should only be enabled in a dedicated smoke profile. Use `tests/prepare-nebula-smoke-profiles.sh <source> <host> <client>` to copy isolated Nebula smoke profiles without overwriting existing targets. Use `tests/update-nebula-smoke-profile.sh <profile> <Host|Client|Off> [address]` to refresh an existing isolated profile with current DLLs and automatic Nebula mode. Use `tests/start-dsp-profile.sh <profile> [game-dir] [-- extra args]` to temporarily point the game Doorstop config at one profile, start DSP, restore the original config after launch, and pass Nebula dedicated arguments such as `-nebula-server -batchmode -newgame ...` when needed. Use `tests/verify-nebula-profile-ready.sh <profile>` before Nebula room tests to confirm the profile has the real Nebula mod enabled, not only `.old` files, and that its dependency DLLs are not disabled as `.dll.old`. Use `tests/verify-nebula-smoke-evidence.sh <host-log> <client-log>` for real two-client room evidence.

Packaging verification when release artifacts, project list, manifest, or Thunderstore contents change. Build Release first. The packaging helper consumes existing DLLs and checks their versions.

```bash
dotnet build DSPCore.sln -c Release
powershell -NoProfile -File tests/verify-preloader.ps1
powershell -NoProfile -File tests/verify-legacy-il.ps1
powershell -NoProfile -File tests/verify-nebula-delivery-il.ps1
node tests/verify-layout-editor.js
dotnet run -c Release --no-build --project DSPCore.Packaging/DSPCore.Packaging.csproj -- Release
powershell -NoProfile -File tests/verify-packaged-starter.ps1
tests/verify-thunderstore-packages.sh
tests/verify-multiplayer-adapter-boundaries.sh
```

Expected result:

```text
Build succeeded.
0 Warning(s)
0 Error(s)
```

The packaging command should produce the single package `artifacts/thunderstore/DSPModding-DSPCore-<version>.zip` with `plugins/DSPCore/DSPCore.dll`, `plugins/DSPCore/bridges/DSPCore.NebulaAdapter.bridge` (lazy-loaded only when Nebula is installed), and `patchers/DSPCore.Preloader.dll`. Do not emit a separate `DSPCore_NebulaAdapter` package or a BepInEx-scanned `DSPCore.NebulaAdapter.dll`. The package verification script asserts the single-package layout and that no standalone adapter zip exists. The multiplayer adapter boundary script asserts that the main DSPCore project stays free of NebulaAPI references while DSPCore conditionally lazy-loads the bridge and the adapter registers its transport and packet processor.

涉及发布产物、项目列表、manifest、联机适配器边界或 Thunderstore 包内容变化时，还要运行打包验证命令、`tests/verify-thunderstore-packages.sh` 和 `tests/verify-multiplayer-adapter-boundaries.sh`。先运行 `dotnet build DSPCore.sln -c Release`，因为打包 helper 只打包已有 DLL 产物，不重新构建引用项目。打包命令只生成单一基础包 `artifacts/thunderstore/DSPModding-DSPCore-<version>.zip`，其中包含 `plugins/DSPCore/DSPCore.dll`、`plugins/DSPCore/bridges/DSPCore.NebulaAdapter.bridge`（仅在检测到 Nebula 时由 DSPCore 条件懒加载）和 `patchers/DSPCore.Preloader.dll`，不得生成独立的 `DSPCore_NebulaAdapter` 包或会被 BepInEx 直接扫描的 `DSPCore.NebulaAdapter.dll`。联机边界测试会检查主 DSPCore 项目不硬引用 NebulaAPI，同时检查条件懒加载器与适配器的 transport/packet processor 注册。

构建要求：

- Target framework is `net472`.
- 目标框架是 `net472`。

- Build output is fixed under `bin/` and `obj/`; do not commit build outputs.
- 构建产物固定在 `bin/` 和 `obj/`；不要提交构建产物。

- `Directory.Build.props` owns shared build settings.
- `Directory.Build.props` 管理共享构建设置。

- `DefaultPath.props` is local-only and ignored by Git. Update `DefaultPath.props.example` when shared path variables change.
- `DefaultPath.props` 只用于本机，并被 Git 忽略。共享路径变量变化时更新 `DefaultPath.props.example`。

## Documentation Rules / 文档规则

- README.md is the Chinese document for users and mod authors; README-EN.md is the matching English document.
- README.md 是面向玩家和模组作者的中文说明；README-EN.md 是对应英文说明。

- AGENTS.md is for repository workflow, validation, and AI rules.
- AGENTS.md 面向仓库工作流、验证要求和 AI 规则。

- Legacy API migration notes belong in `README.md`, `README-EN.md`, or the owning authoring capability README until a real cross-capability documentation need appears.
- 旧 API 迁移说明先放在 `README.md`、`README-EN.md` 或所属作者能力 README；只有出现真实跨能力长文档需求时才恢复根 `docs/`。

- Explain the entry point and timing in Chinese example comments. Separate immediate setup from deferred work and show only the phases used, in execution order. Refresh and inspect the embedded review examples with each change.
- 示例用中文注释写清调用入口、当场执行的操作、回调何时执行及关键参数的效果。按执行顺序分阶段，只写用到的阶段。改动后同步刷新并核对审阅台内嵌示例。
- For plugin examples bind a private static `ModContext mod = null!;` once in `Awake` and call parameterless setup methods. Pass context explicitly to reusable utilities. Never share the field across plugins or store a callback's phase context.
- 插件示例在类内声明 `private static ModContext mod = null!;`，在 `Awake` 绑定一次，调用无参初始化方法。复用工具按需显式接收上下文，禁止跨插件共享或静态保存阶段回调的 data。
- Provide a concrete `.cs` example in the owning authoring capability’s `Examples/` directory when there is a runnable author scenario. Shared build targets exclude these examples from compilation.
- 有可演示的作者场景时，在所属作者能力的 `Examples/` 目录提供具体 `.cs` 示例。共享构建规则会把示例排除在编译之外。

- Capability-specific examples should use paired scenario files when practical: `Examples/<Scenario>.md` explains when to use the API, key parameters, runtime prerequisites, and common mistakes; `Examples/<Scenario>Example.cs` provides the small demo code. The `.md` explanation does not replace the authoring capability README, and the `.cs` demo remains excluded from compilation.
- 能力专属示例在可行时应使用成对场景文件：`Examples/<Scenario>.md` 说明适用时机、关键参数、运行时前提和常见误用；`Examples/<Scenario>Example.cs` 提供小型 demo 代码。`.md` 说明不替代作者能力 README，`.cs` demo 仍必须排除编译。

- Every authoring capability directory under `DSPCore/Authoring/` must have `README.md` for Chinese documentation and `README-EN.md` for English documentation, excluding project-only or metadata directories. System integration directories under `DSPCore/Systems/` need README files only when they expose durable lifecycle, projection, persistence, or compatibility rules that are not already covered by the owning authoring capability.
- `DSPCore/Authoring/` 下每个作者能力目录都必须有中文 `README.md` 和英文 `README-EN.md`，但纯项目或元数据目录除外。`DSPCore/Systems/` 下的系统集成目录只有在暴露长期生命周期、投射、持久化或兼容规则，且这些规则没有被所属作者能力文档覆盖时，才需要 README。

- User-visible behavior or public API changes require README/docs review in the same task.
- 用户可见行为或公开 API 变更，必须在同一任务检查 README/docs。

- Authoring capability README files target mod authors who understand DSP modding concepts but have not used DSPCore before. They must explain what the capability does, what author-side work it removes, what repeated patching or compatibility problems it avoids, what happens after the author calls each public API, which runtime/game behaviors are affected, and the important defaults, conflicts, repeated calls, and unsupported boundaries.
- 作者能力 README 的目标读者是了解 DSP 模组语境、但第一次接触 DSPCore 的模组作者。文档必须说明该能力能做什么、减少作者哪些重复劳动、避免哪些 patch 或兼容问题、作者调用公开 API 后 DSPCore 会怎么处理、会影响哪些运行时/游戏行为，以及重要的默认值、冲突处理、重复调用结果和不支持边界。

- When one authoring directory contains multiple author-facing capabilities, its README must introduce them in separate sections instead of compressing them into one generic responsibility statement. Simple single-capability directories may use a shorter structure, but still need author-facing behavior and boundary explanations.
- 当一个作者目录包含多个作者侧能力时，README 必须按功能分区块分别介绍，不能压缩成一句泛泛职责说明。简单的单能力目录可以使用更短结构，但仍必须说明作者侧行为和边界。

- Put author APIs, descriptors, registries, models, and examples under the corresponding `DSPCore/Authoring/` domain. Use `Api/` and `Examples/` within a capability as needed.
- 作者 API、描述对象、注册表、模型和示例放在 `DSPCore/Authoring/` 的相应领域内。能力目录可按需设置 `Api/` 和 `Examples/`。

- Put runtime bridges, projections, and Harmony patches under the matching `DSPCore/Systems/` domain. Keep their types `internal`. `DSPCorePlugin` stays public for its existing BepInEx dependency constants. Use `InternalsVisibleTo` for required access from DSPCore.LogicTests and DSPCore.NebulaAdapter.
- 运行时桥接、投射和 Harmony 补丁放在 `DSPCore/Systems/` 的对应领域内，相关类型使用 `internal`。`DSPCorePlugin` 继续提供公开的 BepInEx 依赖常量。LogicTests 和 NebulaAdapter 所需的内部访问通过 `InternalsVisibleTo` 提供。

## Git Rules / Git 规则

- Work directly on the `main` branch; keep `main` as the single long-lived branch and do not create extra refactor branches unless explicitly requested.
- 直接在 `main` 分支上开发，只保留 `main` 一个分支，除非用户明确要求，否则不要新建额外分支。

- Use simplified Chinese conventional-style commit messages.
- 提交信息使用简体中文 conventional 风格。

- Recommended prefixes: `功能：`, `调整：`, `修复：`, `优化：`, `重构：`, `构建：`, `文档：`, `测试：`, `杂项：`。
- 推荐前缀：`功能：`, `调整：`, `修复：`, `优化：`, `重构：`, `构建：`, `文档：`, `测试：`, `杂项：`。

- Run `dotnet build DSPCore.sln` before commits that touch code, project files, or public API docs.
- 修改代码、项目文件或公开 API 文档后，提交前运行 `dotnet build DSPCore.sln`。

## Required delivery / 交付前强制同步

- The user grants standing approval for both steps below on every DSPCore change, unless explicitly instructed otherwise for the task. Complete both before reporting delivery. If either fails or lacks confirmation, report the blocker and the last verified step.
- 用户已长期授权：每次 DSPCore 改动交付前必须完成以下两步，无需逐次请示。用户当轮另有明确指示时按当轮要求执行。任一步失败或缺少确认时，报告阻塞原因和已完成的步骤，交付保持待完成。

1. After required checks and local commit, inspect outgoing commits, push `main` to `DSPModding/DSPCore` on GitHub and verify the remote commit. Never force-push.
   必验项通过并本地提交后，核对待推送提交，执行 `git push origin main`，确认 GitHub `DSPModding/DSPCore` 的 `main` 已包含交付提交。禁止强推。
2. Publish only the matching DSPCore Release ZIP with `qqbot publish <Release.zip> --group 319567534 --folder "戴森球模组"`. Follow `qqbot-publish` to verify the receipt and report it alongside the GitHub commit. If the official command is unavailable, stop and report the blocker.
   只将同一提交构建的 DSPCore Release ZIP 发到 QQ 群 `319567534` 的「戴森球模组」目录。使用 `qqbot publish <Release.zip> --group 319567534 --folder "戴森球模组"`，按 `qqbot-publish` 核对群号、目录、文件名和哈希，一并报告 GitHub 提交号和群文件结果。正式命令不可用时停止发布并报告阻塞。

## Release & Thunderstore Rules / 发布与雷霆商店规则

- Every Thunderstore update for `DSPModding-DSPCore` requires platform manual review, so Thunderstore releases must stay conservative and batched rather than pushed on every incremental fix.
- `DSPModding-DSPCore` 每次更新雷霆商店都需要经过平台人工审批，因此商店发版必须谨慎、合并验证后的稳定版本再发，避免高频小改动频繁推送商店。

- Required GitHub and QQ deliveries are independent of Thunderstore releases.
- GitHub 和 QQ 群交付独立于雷霆商店发布，按上面的交付要求执行。

- **Strict Thunderstore authorization boundary:** NEVER upload or publish any package to Thunderstore without explicit, per-release authorization from the user naming the target package and version. Code edits, builds, `DSPCore.Packaging`, commits, GitHub pushes, or group/test distributions NEVER count as authorization to publish to Thunderstore.
- **严格的雷霆商店授权边界：** 未经用户针对本次具体包名和版本号的亲自明确授权，严禁执行任何雷霆商店上传或发布操作。代码修改、构建、运行 `DSPCore.Packaging` 打包、提交、推送 GitHub 或分发测试/群文件，均不得视为已授权推送雷霆商店。

- Before an authorized Thunderstore upload, verify the exact package name, version number, manifest dependencies, and Release ZIP contents; never auto-bump versions or blindly retry uploads after a failure. Use the fixed machine-installed official CLI at `%USERPROFILE%\.dotnet\tools\tcli.exe` (`dotnet tool install -g tcli --version 0.2.4`) with `thunderstore.toml` (`publish --config-path thunderstore.toml --file artifacts/thunderstore/DSPModding-DSPCore-<version>.zip`). Keep credentials strictly in the local Windows environment variable `THUNDERSTORE_TOKEN_DSPModding` (injected only as child-process `TCLI_AUTH_TOKEN`) and never log, write to disk, or commit tokens.
- 获得用户明确授权准备上传商店前，先核对包名、版本号、manifest 依赖与 Release ZIP 内容；不得擅自递增版本号，失败后也不得盲目重传。统一调用本机固定路径的官方 CLI `%USERPROFILE%\.dotnet\tools\tcli.exe`（`dotnet tool install -g tcli --version 0.2.4`）配合仓库根目录 `thunderstore.toml` 执行上传（`publish --config-path thunderstore.toml --file artifacts/thunderstore/DSPModding-DSPCore-<version>.zip`）。鉴权密钥仅保留在本机环境变量 `THUNDERSTORE_TOKEN_DSPModding` 中（仅向 `tcli` 子进程注入 `TCLI_AUTH_TOKEN`），严禁打印、落盘或提交进仓库。

## Patch Rules / 补丁规则

- Harmony patches must use `typeof(TargetType)` plus `nameof(TargetType.Method)` whenever the target method is accessible to the compiler.
- Harmony 补丁在目标方法可被编译器访问时，必须使用 `typeof(TargetType)` + `nameof(TargetType.Method)`。

- Use a string method name only when `nameof` cannot compile, such as private game methods or underscore lifecycle hooks.
- 只有 `nameof` 无法编译时才使用字符串方法名，例如游戏私有方法或下划线生命周期钩子。

## Directory Map / 目录说明

```text
DSPCore/
├── Authoring/
│   ├── Foundation/     # Core, Interop, Resources, Diagnostics, Errors, Achievements
│   ├── Content/        # Builders, DataPhases, ProtoAccess, ProtoRegistration, Items, Recipes, Techs, Tutorials, GameEnums, Models, Icons
│   ├── Simulation/     # Components, Planets, Galaxy, Blueprints, Networks, Saves, Stacks, Proliferators, Production
│   ├── Interface/      # Tabs, Pickers, BuildBar, KeyBinds, Options, UI
│   └── Multiplayer/
├── Systems/
│   ├── Foundation/     # Lifecycle, PatchPlatform, ResourceLoading, Diagnostics, ErrorWindow, AchievementPolicy
│   ├── Content/        # ProtoPipeline, GameEnumProjection, ModelProjection, IconProjection
│   ├── Simulation/     # EntityLifecycle, PlanetLifecycle, GalaxyLifecycle, BlueprintParameters, SaveBridge, Stacks, Proliferators, Production
│   ├── Interface/      # TabProjection, PickerSurfaces, QuickBarProjection, KeyBindProjection, Options, UiRuntime
│   └── Multiplayer/
├── Compatibility/
│   ├── Coexistence/
│   └── Takeover/
└── Internal/           # Compiler polyfills / 编译器 polyfill
```

## Current Limitations / 当前限制

- The current implementation includes P0/P1 runtime bridges, not just author-facing API skeletons.
- 当前实现已包含 P0/P1 运行时桥接，不再只是作者可见 API 骨架。

- Implemented runtime bridges: BepInEx/Harmony startup, real preloader field injection for `PrefabDesc` (`customData`, with zero `EntityData` struct bloat) plus reserved enum members `ERecipeType.Custom` / `EItemType.Custom` (deferring CommonAPI-owned fields when active `CommonAPIPreloader.dll` is present), Factorio-like `CreateProtos` / `ModifyProtos` / `FinalizeProtos` proto phase callbacks and proto insertion near `VFPreload.InvokeOnLoadWorkEnded`, multi-row build bar binding, DSPCore-owned player build-bar overrides through vanilla build-bar hotkey interactions, RebindBuildBar `CustomBarBind.cfg` import, resource root resolution and file reads, resource/icon loading including Resources, PNG, embedded resources, and AssetBundles, item/recipe/replicator/signal/tag-icon tab projection, item/recipe/signal picker popups, live filtering, duplicate `GridIndex` fallback, dynamic picker row/column expansion, custom recipe type guards and pre-selection assembler recipe filtering, custom item type declarations mapped to the reserved item-type slot, key binding short registration, key callbacks, vanilla option-window DSPCore tab, vanilla key-binding page injection through `BuiltinKey` / `overrideKeys`, `.dspcore` sidecar saves, cross-save global save storage without a player window, save-chain lifecycle callbacks, opt-in import of missing blocks from DSPModSave `.moddsv` files, entity component lifecycle, planet/star/galaxy lifecycle, blueprint parameter blocks, model/prefab cloning, option binding with page/section context, bool/string/number/enum/range controls, `OptionUi` presentation/order/reset metadata, and option snapshot import/export, author declaration diagnostics, optional multiplayer detection, packet declarations and send abstractions, standalone Nebula transport adapter, network query adapters, conditional patch platform, achievement abnormality-check and competitive-upload policy patches, error logging, error reports and copyable diagnostic text with game/entity context, fatal-window buttons, localization entries plus player locale-file overrides, and common UI window lifecycle forwarding.
- 已实现运行时桥接：BepInEx/Harmony 启动、面向 `PrefabDesc`（`customData`，不对 `EntityData` 结构体增加任何字节开销）的真实 Preloader 字段注入，以及 `ERecipeType.Custom` / `EItemType.Custom` 预留枚举成员注入（存在未禁用的 `CommonAPIPreloader.dll` 时自动避让其负责的字段以防重复注入）、类似 Factorio `CreateProtos` / `ModifyProtos` / `FinalizeProtos` 的 Proto 阶段回调和 `VFPreload.InvokeOnLoadWorkEnded` 附近的 Proto 写入、多行建造栏绑定、DSPCore 自有玩家建造栏覆盖、通过原版建造栏热键完成的玩家重绑交互、RebindBuildBar `CustomBarBind.cfg` 导入、资源根解析与文件读取、包含 Resources、PNG、嵌入资源和 AssetBundle 的资源/图标加载、物品/配方/制造器/信号/标签图标分页投射、物品/配方/信号选择器弹窗、实时过滤、重复 `GridIndex` 兜底、选择器动态行列扩容、自定义配方类型限制与制作器配方选择前过滤、映射到预留物品类型槽的自定义物品类型声明、按键短注册、按键回调、原版设置窗口 DSPCore 分页、通过 `BuiltinKey` / `overrideKeys` 注入原版按键页、`.dspcore` 独立存档、无玩家窗口的跨存档全局保存、存档链路生命周期回调、按需从旧 DSPModSave `.moddsv` 文件导入缺失存档块、实体组件生命周期、星球/恒星/银河生命周期、蓝图参数块、模型/预制体克隆、带页面/分区上下文、bool/string/number/enum/range 控件、`OptionUi` 展示/排序/重置元数据和配置快照导入导出的配置项绑定、作者声明诊断、可选联机检测和 packet 声明/发送抽象、独立 Nebula transport adapter、网络查询适配器、条件补丁平台、成就异常检查和竞争性上传策略补丁、错误日志、带游戏/实体上下文的错误报告和可复制诊断文本、错误窗口按钮、本地化条目与玩家 locale 文件覆盖，以及通用 UI 窗口生命周期转发。

- UI owns common framework pieces only: descriptors, Unity window lifecycle helpers, reusable controls, declarative grid layout, theme/card helpers, and standard form/list/detail/status scaffolds. Concrete feature pages, business navigation, unlock logic, save state, and mod-specific panels stay in the owning authoring capability, owning system, or mod.
- UI 只负责通用框架件：描述对象、Unity 窗口生命周期辅助、可复用控件、声明式网格布局、主题/卡片辅助，以及标准表单/列表/详情/状态脚手架。具体功能页面、业务导航、解锁逻辑、存档状态和模组专属面板留在所属作者能力、所属系统或业务模组中。

- BuildBar groups `mod.RegisterBuildBarItem(category, item)` and `ItemProtoBuilder.BuildBar(category)` by owner at load time. Preserve explicit slots, deferred item IDs, player overrides, vanilla hotkey rebinding and RebindBuildBar import. Use `builder.BuildBar(category, row, index)` or `mod.BindBuildBar(...)` for explicit coordinates. Only `BuildBarConflictPolicy.ReplaceExisting` may replace another default. Keep proto creation in the content pipeline.
- 建造栏在加载时按模组分组排布 `mod.RegisterBuildBarItem(category, item)` 与 `ItemProtoBuilder.BuildBar(category)` 声明。保留固定槽位、延迟物品编号、玩家覆盖、原版热键重绑和 RebindBuildBar 导入。指定坐标时用 `builder.BuildBar(category, row, index)` 或 `mod.BindBuildBar(...)`，仅 `BuildBarConflictPolicy.ReplaceExisting` 可替换其他默认绑定。原型创建仍由内容管线负责。

- `Systems/Foundation/Lifecycle/` owns BepInEx startup and assembles the built-in runtime patches by default. Individual bridges live in their owning domains.
- `Systems/Foundation/Lifecycle/` 负责 BepInEx 启动，默认装配内置运行时补丁。具体桥接放在各自领域内。

- Keep `ModContext` limited to identity, scoped properties, display name and domain declarations. Put author extensions in the owning capability. Call setup methods directly. Order cross-mod proto callbacks within their data phase. Prefer vanilla object names and apply the public API acceptance rules above. Lifecycle, tech and multiplayer subscriptions return disposable handles. Check the built assembly and bilingual XML with `powershell -NoProfile -File tests/verify-public-api.ps1` and `-Configuration Release`.
- `ModContext` 本体只保留身份、子上下文属性、显示名和排他域声明。作者扩展放入所属能力目录。普通初始化直接调用。跨模组原型回调在所属数据阶段排序。优先沿用游戏对象名称，新增公开接口按上文的公开接口验收规则执行。生命周期、科技和联机订阅返回可释放句柄。用 `powershell -NoProfile -File tests/verify-public-api.ps1` 及 `-Configuration Release` 核对构建后的公开接口和双语 XML。

- Use lambdas for small examples and named methods in `Awake` for larger ones. Register phase callbacks with `mod.CreateProtos`, `mod.ModifyProtos`, `mod.FinalizeProtos` and `mod.OnProtosLoaded`. Use stable keys and fluent builders for new protos, typed `data.RegisterItem` / `RegisterRecipe` / `RegisterTech` / `RegisterTutorial` for prepared objects, and `ProtoIds` for cross-mod identity queries.
- 小例直接传带中文时机注释的 lambda，大例在 `Awake` 里按任务传具名方法。用 `mod.CreateProtos`、`mod.ModifyProtos`、`mod.FinalizeProtos` 和 `mod.OnProtosLoaded` 注册阶段回调。新原型用稳定键和流式构建器，已有对象用类型化的 `data.RegisterItem` / `RegisterRecipe` / `RegisterTech` / `RegisterTutorial`，跨模组身份查询用 `ProtoIds`。

- ProtoAccess owns phase-aware lookup and mutation of visible protos through `ProtoPhaseContext.GetItem(...)`, `GetRecipe(...)`, `GetTech(...)`, `GetTutorial(...)`, and `data.CanMutate`. Cross-mod mutation belongs in `ModifyProtos` or `FinalizeProtos`; `CreateProtos` remains for initial declarations.
- ProtoAccess 负责通过 `ProtoPhaseContext.GetItem(...)`、`GetRecipe(...)`、`GetTech(...)`、`GetTutorial(...)` 和 `data.CanMutate` 进行阶段感知的可见 Proto 查询与修改。跨模组修改应放在 `ModifyProtos` 或 `FinalizeProtos`；`CreateProtos` 仍用于初始声明。

- Use `mod.RegisterTab` and `TabSlot.TryGet` for pages. Write the native item or recipe `GridIndex` with `tab.GridIndex(row, index)`.
- 分页使用 `mod.RegisterTab` 注册、`TabSlot.TryGet` 查询，通过 `tab.GridIndex(row, index)` 写入物品或配方的原生格位。

- P2/P3 framework blocks now include custom entity components, planet/star/galaxy systems, blueprint parameter blocks, model/prefab cloning, option descriptors, optional multiplayer declarations and adapter dispatch entries, network query adapters, and a conditional patch platform. Use `mod.RegisterComponent<TComponent>(...)` for a component with a parameterless constructor. Subscribe via `mod.OnFactoryTick`, `mod.OnStarTick` or `mod.OnGalaxyTick` and keep state in the mod. Register per-world callbacks with `mod.Save.Register(Load, Save)` and use `mod.GlobalData.Load` and `mod.GlobalData.Save` explicitly. Prepared state and model cloning must also inherit the bound owner; option examples with several rows on one settings page should prefer `mod.OptionsSection(...)`, and buttons/key binds that open framework option surfaces should use `Options.OpenWindow()` to select the DSPCore tab in the vanilla option window; GlobalData has no player-facing window; mount icons once and use the same `Assets/...` paths in builders, `IconPath` and UI; network adapters must inherit the bound owner; conditional patches should prefer `mod.Patch(...)` with optional `p.RequirePlugin(...)`, and late patch registration is expected to apply immediately once DSPCore already owns its Harmony instance. Player convenience modules such as RecipeFinder, FreeMechaCustom, and AssemblerUI-style panels are still outside core.
- P2/P3 框架块当前已包含自定义实体组件、星球/恒星/银河系统、蓝图参数块、模型/预制体克隆、配置项描述、可选联机声明和 adapter dispatch 入口、网络查询适配器和条件补丁平台。托管类型有无参构造函数时使用 `mod.RegisterComponent<TComponent>(...)`。模拟阶段用 `mod.OnFactoryTick`、`mod.OnStarTick`、`mod.OnGalaxyTick` 订阅，业务状态留给模组。游戏存档用 `mod.Save.Register(Load, Save)`，跨档数据由作者显式调用 `mod.GlobalData.Load` 和 `mod.GlobalData.Save`。传入已有状态和克隆模型也必须沿用绑定身份；同一设置页有多行配置时，配置项示例应优先使用 `mod.OptionsSection(...)`，按钮或快捷键需要打开框架配置界面时使用 `Options.OpenWindow()` 切到原版设置窗口的 DSPCore 分页；GlobalData 没有玩家窗口；图标挂载一次后，构建器、`IconPath` 和界面使用统一的 `Assets/...` 路径；网络适配器必须沿用绑定身份；条件补丁应优先使用 `mod.Patch(...)`，插件条件用 `p.RequirePlugin(...)`，并且 DSPCore 已持有 Harmony 实例后，晚注册补丁应立即尝试应用。RecipeFinder、FreeMechaCustom、AssemblerUI 风格面板等玩家便利模块仍未进入核心。

- Bind initial policies with `mod.SetCompetitiveUploadBlocked(true)` and `mod.SetVanillaAchievementsEnabled(false, reason)` independently. Runtime settings may change only their own restrictions. Keep local and platform vanilla writes together, preserve earned records and independent mod achievements.
- 在绑定后的上下文上分别用 `mod.SetCompetitiveUploadBlocked(true)` 和 `mod.SetVanillaAchievementsEnabled(false, reason)` 声明初始策略。运行时设置只能改变本模组的限制。本地和平台原版成就同步开关，保留已获记录和独立模组成就。

- Diagnostics owns author declaration quality checks. Post-`VFPreload` checks (`DiagnosticRuntime.RunPostLoadChecks()`) run after all mods finish registering protos/tabs/options and inspect registered proto IDs, item/recipe GridIndex reuse, custom tab references, tab icons, option pages, and basic localization language pairs. New mod-specific checks should use `mod.Warn(...)`, `mod.Error(...)`, or `mod.Info(...)` so reports appear in logs and `Errors.BuildDiagnosticText(...)`. Only the conflict gate controls game entry.
- Diagnostics 负责作者声明质量检查。内置检查在 `VFPreload` 后置阶段（`DiagnosticRuntime.RunPostLoadChecks()`）运行，等全部下游模组完成注册后再统一检查已注册 Proto ID、物品/配方 GridIndex 复用、自定义分页引用、分页图标、配置页和本地化基础语言配对。新的模组专属检查应使用 `mod.Warn(...)`、`mod.Error(...)` 或 `mod.Info(...)`，让报告进入日志和 `Errors.BuildDiagnosticText(...)`。游戏准入由冲突检查统一处理。

- Preloader-injected fields are auxiliary interoperability markers. Runtime code must not compile directly against those injected fields because the referenced dumped `Assembly-CSharp.dll` may not contain them; use `InjectedFieldAccess` or reflection helpers instead.
- Preloader 注入字段是辅助互操作 marker。运行时代码不能直接编译期访问这些注入字段，因为当前引用的 dumped `Assembly-CSharp.dll` 可能没有对应字段；必须使用 `InjectedFieldAccess` 或反射辅助层。

- Keep the `DSPCore.Preloader.dll` name so it sorts after `CommonAPIPreloader.dll`. Preserve the existing field/enum duplicate checks, never inject fields into `EntityData` (keep vanilla `entityPool[]` zero-bloat and pointer-free for GC), and defer `PrefabDesc.customData` / `ERecipeType.Custom` when an active `CommonAPIPreloader.dll` is present in `BepInEx/patchers`.
- 保留 `DSPCore.Preloader.dll` 文件名，使其按字母序排在 `CommonAPIPreloader.dll` 之后。保留字段和枚举已有的判重逻辑，不向 `EntityData` 注入字段（保持原版 `entityPool[]` 零膨胀且对 GC 零引用扫描），并在 `BepInEx/patchers` 存在未禁用的 `CommonAPIPreloader.dll` 时自动避让 `PrefabDesc.customData` / `ERecipeType.Custom`。

- Preloader-injected enum members are reserved compatibility markers. Runtime code should use numeric constants such as `GameEnums.CustomRecipeTypeValue` and `GameEnums.CustomItemTypeValue` instead of compiling directly against injected enum names.
- Preloader 注入的枚举成员是预留兼容 marker。运行时代码应使用 `GameEnums.CustomRecipeTypeValue`、`GameEnums.CustomItemTypeValue` 等数值常量，不要直接编译期访问注入枚举名。

- GameEnums owns stable author-layer recipe/item type declarations that map onto DSPCore reserved enum values. Do not describe runtime author calls as arbitrary CLR enum literal extension; new enum literals can only be injected by the Preloader before the game assembly loads.
- GameEnums 负责映射到 DSPCore 预留枚举值的作者层稳定配方/物品类型声明。不要把运行时作者调用描述成任意 CLR enum literal 扩展；新的 enum literal 只能由 Preloader 在游戏程序集加载前注入。

- Blueprint parameter extensions must use DSPCore tagged blocks appended to `BuildingParameters.parameters`; do not reserve fixed vanilla parameter slots for a mod-specific feature. New examples should prefer the integer-payload `mod.RegisterBlueprint(blockId, copy, paste, ...)` overload for ordinary settings and use `BuildingParameterDescriptor` only when full block control is needed.
- 蓝图参数扩展必须使用追加到 `BuildingParameters.parameters` 的 DSPCore tagged block；不要为单个模组功能预留固定原版参数槽位。普通设置的新示例应优先使用整数负载版 `mod.RegisterBlueprint(blockId, copy, paste, ...)` 重载；只有需要完整 block 控制时才使用 `BuildingParameterDescriptor`。

- Keep Nebula optional. The core project must have no Nebula references. Register through `mod.RegisterPacket`, `mod.RegisterHostRelay` and `mod.RegisterPlanetData`. Keep transport interfaces and adapter dispatch internal. The adapter uses `Multiplayer.DispatchPacket`, `DispatchHostRelay`, `TryExportPlanetData` and `ImportPlanetData` to preserve validation and lifecycle ordering.
- 主库保持零 Nebula 引用。作者用 `mod.RegisterPacket`、`mod.RegisterHostRelay` 和 `mod.RegisterPlanetData` 注册。传输接口与适配器分发入口仅限内部。适配器通过 `Multiplayer.DispatchPacket`、`DispatchHostRelay`、`TryExportPlanetData` 和 `ImportPlanetData` 执行校验和生命周期调度。

- RebindBuildBar compatibility imports `BuildBarBinds` from `CustomBarBind.cfg` into DSPCore row-1 player overrides when no DSPCore BuildBar save data exists. DSPCore does not take over RebindBuildBar's rebinding UI, hotkeys, or later config writes.
- RebindBuildBar 兼容会在没有 DSPCore BuildBar 存档数据时，把 `CustomBarBind.cfg` 里的 `BuildBarBinds` 导入 DSPCore 第 1 行玩家覆盖层。DSPCore 不接管 RebindBuildBar 自己的重绑 UI、快捷键或后续配置写回。

- Picker runtime owns vanilla UI surface adapters. DSPCore does not skip signal/tag picker tab injection based on GenesisBook, OrbitalRing, FE, or other plugin GUIDs. Vanilla picker surfaces remain covered through `UIItemPicker`, `UIRecipePicker`, `UIReplicatorWindow`, `UISignalPicker`, and `UISignalTagPicker`; truly rebuilt third-party picker surfaces still need dedicated adapters.
- Picker runtime 负责原版 UI surface adapter。DSPCore 不按 GenesisBook、OrbitalRing、FE 或其他插件 GUID 跳过 signal/tag picker 分页按钮注入。原版 picker surface 仍通过 `UIItemPicker`、`UIRecipePicker`、`UIReplicatorWindow`、`UISignalPicker` 和 `UISignalTagPicker` 覆盖；真正自建、不复用原版 picker 的第三方界面仍需要专门 adapter。

- Picker row/column counts are not declared by mods. Runtime starts from the current UI surface's real dimensions, scans registered item/recipe/signal `GridIndex` data for the largest required row and column, and expands backing arrays, `ComputeBuffer`, material grid, mouse hit testing, and visible content size together.
- Picker 行列数不由模组声明。运行时会以当前 UI surface 的实际尺寸为基准，扫描已注册物品、配方和信号 `GridIndex` 数据得到需要的最大行列，并同步扩展后备数组、`ComputeBuffer`、材质网格、鼠标命中和可见内容尺寸。

- **Tab design target:** Use one DSPCore registry for registration and lookup, including routed legacy calls. Author layouts and editor exports identify vanilla pages 1/2, a mod's own pages by local ordinal, or another mod's page by unique ID, plus row and column. Resolve the current `TabSlot` when writing native `GridIndex`. Proto ownership is independent of page ownership: mods may rearrange vanilla pages and move vanilla protos to custom pages.
- **分页设计目标：** 分页注册和查询统一使用 DSPCore 注册表，接管的旧入口也走同一张表。作者排布和编辑器导出使用“分页身份、行、列”：原版页 1/2、本模组第几页，或按唯一 ID 引用其他模组的分页。写入原生 `GridIndex` 时才解析本次运行的 `TabSlot`。原型归属与分页归属独立，允许模组重排原版页，也允许把原版原型移到自定义页。
