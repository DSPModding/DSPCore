# DSPCore Layout Editor（排布与科技树可视化编辑器）

**直接导入游戏**　选择“模组内容 JSON”保存 `content.json`。此模式保留原文件声明并导出全部布局改动，不按来源过滤。将文件放在模组资源目录，绑定后调用一次 `mod.ImportContentFile("content.json")`。嵌入资源用 `mod.ImportEmbeddedContent(name, assembly)`。JSON 中的数字编号与模板语言无关，只有写 C# 时才需要从 [Vanilla 模板](../../Templates/Vanilla/)选一份复制到工程。其他导出模式各自独立。[字段与示例](../../DSPCore/Authoring/Content/DataPhases/README.md)。

**简体中文** | [English](README-EN.md)

**DSPCore Layout Editor** 是面向《戴森球计划》（Dyson Sphere Program）模组作者的**零安装、离线纯前端**可视化排布工具。无需 Node.js、无需本地服务器、无需编译构建，直接双击打开 `index.html` 即可在 Chrome / Edge 浏览器中使用。

## 编辑器语言与内容错误

默认使用简体中文。顶部 English 在新标签打开英文导航、工具栏与导出面板，原标签保留未导出的内容。部分动态检查提示仍用中文。“载入快照 JSON”可打开游戏快照或模组内容文件，从“导出代码 / JSON”选择“模组内容 JSON”即可下载可导入文件。UI 设计器的“翻译预览”只按快照中的翻译切换面板预览，编辑器按钮和 JSON 字段名保持不变。

导出失败时，预览区显示出错字段并停用复制和下载。关闭弹窗、修正数值后重新导出。属性栏未提供的字段可在源 JSON 中修正后重新载入。导入声明校验失败抛出 `InvalidDataException`，按错误中的行编号、键和字段定位。CreateProtos 阶段找不到引用的分页或声明被拒时，该文件的布局更新会跳过。

| 字段 | 检查方法 |
| --- | --- |
| `tabs`、`gridIndex` | 1、2 为原版页。其他页新建时填写本地 ID 和标题。引用其他模组时只写如 `{"slot":7,"id":"other:line"}`，省略标题。格位 `7103` 指文件第 7 页第 1 行第 3 列。 |
| 物品 `type`、`buildIndex` | 填游戏 `EItemType` 的整数值，例如物流类 Logistics 为 5。填写 `prefabPath` 的建筑默认 Production。建造栏索引限 0–1599。 |
| `iconPath`、`iconTag` | 仅普通隐藏物品（`gridIndex = 0`）可省略两者。隐藏建筑仍需同时填写。标签限 1–6 位 ASCII 字母或数字。配方省略标签时沿用首产物标签。 |
| 配方 `type` | 原版 `ERecipeType` 填整数 1–8 或 15，例如组装 Assemble 为 4、分馏 Fractionate 为 8。自定义类别只填已登记的 `recipeType` 键。建筑的 `assemblerRecipeTypes` 可混用 `Assemble` 等枚举名称和已登记键。时间二选一，正秒数或 `timeSpend` 1–21474 帧。 |
| 科技 `page`、`hashNeeded`、`itemPoints` | 0 为科技页，1 为升级页。新科技填正整数总哈希，每个研究物品对应一个正整数每哈希点数。总计 3600 哈希、每哈希 10 点消耗 10 件物品。编辑器要求数值为 JavaScript 安全整数，单项总点数不能溢出有符号 64 位整数。 |

---

## 核心能力

1. **配方网格排布（Recipe Grid）**：
   - 支持原版分页（`1 物品`、`2 建筑`）及所有自定义分页，并可点击 `+ 新建自定义页签` 预规划 `mod.RegisterTab(...)`。
   - 支持 `14×8` 标准网格与 `17×8` 扩展网格切换。
   - 拖拽单元格自动互换位置（按住 `Alt` 拖放可叠放测试冲突）；拖回左侧列表移除排布（`GridIndex = 0`）；拖到顶部分页标签可跨页移动。
   - 当 2 个及以上配方占用同一 `GridIndex` 时自动红框高亮并显示 `×N` 徽章，检视器支持一键切换冲突项或自动移至本页空位。
2. **物品网格排布（Item Grid）**：
   - 面向 `ItemProto.GridIndex` 的同款可视化网格与冲突排查，支持显示并编辑 `BuildIndex`（建造栏索引），并可点击关联配方直接跳转到配方网格。
3. **科技树可视化排布与连线（Tech Tree Canvas）**：
   - 支持**科技页（Technology, `page=0`）**与**升级页（Upgrades, `page=1`）**切换。
   - 平移缩放无限画布 + 戴森球原生坐标系（`X` 向右为正、`Y` 向上为正）与可调步长坐标吸附（`1.0 / 0.5 / 2.0 / 关闭`）。
   - 支持单选、`Ctrl/Shift+点击` 多选、`Shift+框选` 批量拖拽平移，以及全链路 `Ctrl+Z` / `Ctrl+Y` 撤销重做。
   - **可视化前置连线**：从节点右侧端口拖到另一节点即可创建 `PreTechs` 显式实线；切换模式或拖拽时按住 `Shift` 可创建 `PreTechsImplicit` 隐式虚线；点击连线按 `Delete` 删除。
   - 取消勾选 **显示隐式连线** 可隐藏虚线。隐式前置仍可在右侧编辑，照常参与校验和导出。
   - **实时图校验栏**：自动检测**循环依赖**、**同页坐标重叠**、**断链前置 ID** 与**已修改的原版科技**，点击任一问题项可自动切页并居中定位。
4. **信号图标区（Signal Icons）**：
   - 展示快照中已载入的信号条目预览，为后续信号网格编辑预留工作区。
5. **一键导出代码与补丁**：
   - **DSPCore C# 代码**：生成可直接编译的 `LayoutOverrides.cs`，包含 `mod.RegisterTab(...)` + `mod.ModifyProtos(...)` / `mod.FinalizeProtos(...)` 代码片段（自动使用 `tab.GridIndex(row, index)`、`Position`、`PreTechs`、`SetPreTechsImplicit`、`SetHidden`、`SetPage` 等官方 API）。
   - **增量 JSON Patch（`layout-overrides.json`）**：适合数据驱动型大型模组（如创世之书 / 轨道环等）按补丁加载。
   - **完整修订表 JSON**：按模组 GUID 或仅修改项导出修订后的完整 `tabs / items / recipes / techs` 表。

---

## 快速使用流程

### 第一步：从游戏导出快照（可选，直接打开也有内置演示数据）

在游戏「设置 → 模组设置 → DSPCore」点击「导出布局快照」。快照立即写入当前配置的 `BepInEx/config/DSPCore/` 并打开该目录。重复导出会覆盖同名文件。

若要每次启动游戏自动导出，在 `BepInEx/config/org.dspmodding.dspcore.cfg` 的 `[Developer]` 节设置 `ExportLayoutSnapshot = true`。默认关闭，不影响手动导出。

导出文件：
   - `dspcore-layout-snapshot.json`（必填：物品、配方、科技、分页与图集元数据）
   - `layout-iconset.png`（可选：运行时真实图标图集；未载入时编辑器会显示清晰的 ID/名称徽章）

> **关于图集 Y 轴方向**：Unity `Texture2D` 默认原点在左下角（`originBottomLeft: true`）。如果载入自定义 PNG 图集后发现图标上下错行，可点击顶部栏的 **`Y翻转: 开/关`** 按钮一键切换。

### 第二步：打开编辑器并载入文件

1. [打开在线编辑器](https://dspmodding.github.io/DSPCore/)，或双击安装目录中的 `BepInEx/plugins/DSPCore/LayoutEditor/index.html` 离线使用。
2. 点击顶部 **`载入快照 JSON`** 与 **`载入图集 PNG`**，或**直接将两个文件同时拖入浏览器窗口**。
3. 如需体验冲突与校验效果，可点击顶部 **`演示冲突: 关`** 切换内置演示冲突。

### 识别其他 MOD 的来源

在「工程管理」选择本地源码目录，或填写公开 GitHub 仓库地址和分支（留空用默认分支）。确认每个工程的 BepInEx GUID，可逐个重扫或移除。源码在浏览器内只读分析，不上传本地文件；GitHub 需要联网。浏览器不支持直接重读目录时，重扫需重新选择。

DSPCore 注册记录优先。未登记条目按原版模板中的物品、配方和科技编号识别，缺少依据的条目标为 `unknown`。再载入一份**同版本、只装 DSPCore** 导出的快照作为原版对照，按类型和编号区分原版与新增条目。旧快照中缺省的 `vanilla` 也可以重新判定。`items_mod.json` 等新增表、简单 C# 注册及字面量常量可提供创建线索；`items_vanilla.json` 只表示修改。`recipes.json`、`techs.json` 等混合表需要原版对照。动态编号、复杂表达式和多个工程声明同一编号时，核对文件与行号，点击来源手动修正，留空恢复自动识别。运行时修改方仅覆盖 DSPCore 已审计的字段和阶段。

工程仅保留在当前页面，手动修正随重新载入快照清空。需要保留结果时选择全部来源导出完整修订表。来源更新不占用布局撤销记录。

### 查看科技关系

按来源筛选当前页，选中科技默认突出直接前置和后继。切到「聚焦完整依赖链」可分别追踪上游和下游；只追踪当前可见连线。点空白取消选择，或选「全部显示」关闭淡化。定位其他来源的科技会清除来源筛选。

### 第三步：调整排布并导出应用

1. 在配方网格、物品网格与科技树画布中完成排布与连线调整。
2. 点击右上角 **`导出代码 / JSON`**（按钮上的数字角标实时显示已修改项数）。
3. 根据你的模组开发方式复制或下载：
   - **代码驱动模组**：选择 **DSPCore C# 代码**，将 `LayoutOverrides.cs` 加入项目，在插件的 `Awake()` 中调用 `LayoutOverrides.ApplyLayoutOverrides(mod);`。
   - **配置/数据驱动模组**：选择 **增量 JSON Patch** 或 **完整修订表 JSON** 下载并合入你的数据表。

---

## 快捷键与操作速查

| 场景 | 操作 / 快捷键 | 说明 |
| --- | --- | --- |
| 全局 | `Ctrl + Z` / `Ctrl + Y`（或 `Ctrl + Shift + Z`） | 撤销 / 重做 |
| 全局 | `Esc` | 关闭弹窗 |
| 全局 | 拖入 `.json` / `.png` 文件 | 直接载入快照或图标图集 |
| 配方 / 物品网格 | 拖拽单元格到另一已占单元格 | 互换两项的 `GridIndex` |
| 配方 / 物品网格 | 按住 `Alt` 拖放单元格 | 叠放到目标格（可测试或合并位置） |
| 配方 / 物品网格 | 拖拽到顶部分页标签 | 跨分页自动落位并切换查看 |
| 配方 / 物品网格 | 拖拽单元格回左侧列表 | 移除排布（设置 `GridIndex = 0`） |
| 科技树画布 | 拖动空白背景 / 鼠标中键 / `Space + 拖拽` | 平移画布 |
| 科技树画布 | 鼠标滚轮 | 以指针为中心缩放画布 |
| 科技树画布 | `Shift + 拖拽` 空白区域 | 框选多个科技节点 |
| 科技树画布 | 拖节点右侧端口 → 另一节点 | 创建前置连线（按住 `Shift` 为隐式前置） |
| 科技树画布 | 点击连线后按 `Delete` / `Backspace` | 删除选中的前置依赖连线 |

---

## 快照数据契约（`dspcore-layout-snapshot.json` v1）

```json
{
  "schemaVersion": 1,
  "exportedAt": "2026-01-01T00:00:00.000Z",
  "gameVersion": "0.10.x",
  "iconSet": {
    "gridCount": 32,
    "iconSize": 80,
    "atlasFile": "layout-iconset.png",
    "originBottomLeft": true
  },
  "tabs": [
    { "slot": 1, "id": "vanilla:items", "title": "物品", "ownerModGuid": "vanilla" }
  ],
  "items": [
    { "id": 1101, "name": "铁块", "gridIndex": 1201, "type": 2, "buildIndex": 0, "iconIndex": 12, "iconPath": "...", "sourceModGuid": "vanilla", "isVanilla": true }
  ],
  "recipes": [
    { "id": 1, "name": "铁块", "gridIndex": 1101, "type": 2, "timeSpend": 60, "items": [1001], "itemCounts": [1], "results": [1101], "resultCounts": [1], "preTechId": 0, "iconIndex": 12, "iconPath": "...", "sourceModGuid": "vanilla", "isVanilla": true }
  ],
  "techs": [
    { "id": 1001, "name": "戴森球计划", "page": 0, "x": 0, "y": 0, "isHidden": false, "preTechs": [], "preTechsImplicit": [], "unlockRecipes": [1, 2], "hashNeeded": 60, "items": [], "itemPoints": [], "iconIndex": 400, "sourceModGuid": "vanilla", "isVanilla": true }
  ],
  "signals": []
}
```

## UI 设计器

1. 在游戏里打开要调整的窗口和懒加载页面，再点「导出布局快照」。把 `dspcore-ui-snapshot.json` 拖进在线或离线编辑器。也可以直接新建窗口，填写插件 GUID 和窗口编号。
2. 在层级树选择控件，拖动位置或拖右下角调整大小。坐标从父级左上角起算。按 Ctrl 或 Shift 多选可移动、左对齐、纵向等距。自动布局子项的位置由父级控制，请调整父级间距和网格。
3. 选择文本子控件修改文案、翻译键、字号和对齐。可以新建、复制文本、按钮、输入框和面板。已有业务控件用「显示」切换可见性，新控件可以删除。撤销和重做按窗口分别记录。
4. 按当前窗口导出 `ui-layout.json` 或 `ApplyUiLayout.cs`。把 C# 文件加入模组项目，创建窗口后调用 `var controls = UiLayoutOverrides.ApplyUiLayout(window);`，即可按编号取控件并绑定事件。开发时在 `[Developer]` 设置 `PreviewUiLayout = true`，启动后把 JSON 放入 `BepInEx/config/DSPCore/`，创建目标窗口后点「设置 → 模组设置 → DSPCore → 重载 UI 预览」。预览要求来源和窗口编号唯一匹配。正式接入见 [UI 框架](../../DSPCore/Authoring/Interface/UI/README.md)。

快照保留当时可见的普通文本，排除标准输入框实填值。分享前检查内容。预览使用最多 128 张缩略图和设计中已声明翻译键的本地化值。浏览器近似显示布局，实际字体、动态内容、材质和自动排版以游戏为准。单窗口设计上限为 8 MiB、4096 个节点、64 层子控件。
