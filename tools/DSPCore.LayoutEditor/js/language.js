/* Localize the editor shell before any project, snapshot or user text is displayed. */
(function (root) {
  'use strict';
  const ns = root.DSPLayoutEditor = root.DSPLayoutEditor || {};
  const english = new URLSearchParams(root.location?.search).get('lang') === 'en';
  const labels = {
    '工作区切换':'Workspaces', '配方网格':'Recipes', '物品网格':'Items', '科技树画布':'Tech tree',
    '信号图标':'Signals', 'UI 设计器':'UI designer', '工程管理':'Projects', '撤销':'Undo', '重做':'Redo',
    '撤销 (Ctrl+Z)':'Undo (Ctrl+Z)', '重做 (Ctrl+Y)':'Redo (Ctrl+Y)', '载入快照 JSON':'Load JSON',
    '载入图集 PNG':'Load atlas', '载入 dspcore-layout-snapshot.json':'Open dspcore-layout-snapshot.json',
    '载入 layout-iconset.png 图标图集':'Load layout-iconset.png', '重置演示':'Reset demo',
    '重新加载内置演示数据':'Reload the demo', '导出代码 / JSON':'Export', '演示冲突: 关':'Conflicts off',
    '演示冲突: 开':'Conflicts on', 'Y翻转: 开':'Flip Y on', 'Y翻转: 关':'Flip Y off',
    '切换 Unity Texture2D 左下角原点 Y 轴翻转':'Toggle the Unity texture origin',
    '在演示数据中切换预置冲突与科技树循环依赖示例':'Toggle sample conflicts and cycles',
    '导出 DSPCore C# 代码、增量 JSON Patch 或完整修订表':'Export C#, JSON changes or the complete tables',
    '提示：支持直接将 dspcore-layout-snapshot.json 与 layout-iconset.png 拖入窗口载入':'Drop the snapshot JSON and atlas PNG here to load them.',
    'ATLAS: 未载入 (使用 ID/名称徽章)':'No atlas loaded', 'ATLAS: 未载入 (使用矢量/编号徽章)':'No atlas loaded',
    '释放以载入快照或图标图集':'Drop to load snapshot or atlas', '支持同时拖入 dspcore-layout-snapshot.json + layout-iconset.png':'You can drop both files together.',
    '新建自定义分页 (AddTab)':'Create a tab', '关闭':'Close', '分页槽位编号 (Tab Slot)':'Tab slot',
    '原版占用 1 (物品) 与 2 (建筑)，自定义分页通常从 3 起':'Vanilla uses slots 1 and 2. Custom tabs start at 3.',
    '分页稳定键 (Tab Key / ID)':'Stable tab key', '例如: quantum 或 com.example.mod:quantum':'Example: quantum',
    '分页显示标题 / 翻译 Key':'Title or translation key', '例如: 量子工业':'Quantum industry',
    '所属模组 GUID (ownerModGuid)':'Owner GUID', '例如: com.example.quantum':'com.example.quantum',
    '分页图标虚拟路径 (可选)':'Optional icon path', '例如: Assets/quantum/tab':'Assets/quantum/tab', '取消':'Cancel',
    '确认创建分页':'Create tab', '导出修改 · 代码与数据补丁':'Export changes', '1. DSPCore C# 代码':'1. DSPCore C#',
    '2. 增量 JSON Patch':'2. JSON patch', '3. 完整修订表 JSON':'3. Revised tables', '4. 模组内容 JSON':'4. Mod content JSON',
    '变更明细 Diff':'Changes', '阶段:':'Phase', '范围过滤:':'Filter', '仅已修改条目':'Changes only', '全部条目':'All entries',
    '复制到剪贴板':'Copy', '下载文件':'Download', '导出失败，请修正后重试。':'Export failed. Correct the content and retry. ',
    '物品列表 / 未排布':'Items / unplaced', '配方列表 / 未排布':'Recipes / unplaced', '物品属性检视器':'Item details',
    '配方属性检视器':'Recipe details', '搜索名称 / ID / 模组...':'Name, ID or mod', '全部来源模组':'All mods',
    '将右侧网格单元格拖回此列表可移除排布 (GridIndex = 0)':'Drop here to remove placement (GridIndex = 0)',
    '网格列数':'Grid columns', '14×8 标准':'14×8', '17×8 扩展':'17×8', '原版':'Vanilla', '模组 / 已修改角标':'Mod / changed',
    'GridIndex 冲突':'Cell conflict', '拖拽单元格互换位置 · 按住 Alt 拖放可叠放 · 拖到分页标签可跨页移动':'Drag to swap, Alt to stack, or drop on another tab to move.',
    '+ 新建自定义页签':'+ New tab', '科技树分页':'Tech pages', '科技页 (Technology)':'Technology', '升级页 (Upgrades)':'Upgrades',
    '科技来源':'Sources', '科技聚焦':'Focus', '全部显示':'Show all', '聚焦直接关联':'Neighbors', '聚焦完整依赖链':'Dependencies',
    '显示隐式连线':'Implicit links', '连线: 显式前置 PreTechs':'PreTechs', '删除选中连线 (Del)':'Delete link (Del)',
    '+ 新建科技':'+ Technology', '快速定位到指定科技节点':'Jump to a technology', '快速定位科技...':'Jump to...', '吸附:':'Snap',
    '缩小':'Zoom out', '放大':'Zoom in', '适应视图':'Fit', '科技节点检视器':'Tech details', '信号来源':'Signal sources',
    '信号图标排布区':'Signals', '已载入信号总数 (signals)':'Loaded', '模组自定义信号':'Custom', '计划能力':'Planned',
    '快照信号只读预览':'Read-only snapshot preview', '新建窗口':'New window', '载入 UI 快照':'Load UI', '适合面板':'Fit panel',
    '翻译预览':'Translation preview', '8px 吸附':'Snap 8px', '预览':'Preview', '恢复原布局':'Reset', '导出 C#':'Export C#',
    '导出 UI JSON':'Export UI JSON', '控件层级':'Hierarchy', '文本':'Text', '按钮':'Button', '输入框':'Input', '面板':'Panel',
    '新增':'Add', '复制':'Duplicate', '删除':'Delete', '属性':'Properties', '按住 Ctrl 或 Shift 多选。拖右下角缩放。':'Ctrl or Shift to select multiple. Drag a corner to resize.',
    '添加本地工程':'Add local project', '分支（默认 HEAD）':'Branch (HEAD)', '添加 GitHub':'Add GitHub', '载入纯原版快照':'Load vanilla snapshot',
    '清除原版对照':'Clear baseline', '名称、编号、文件或修改方':'Name, ID, file or mod', '编号 / 名称':'ID / name',
    '来源（点击修正）':'Source (click to edit)', '修改方 / 候选与源码位置':'Mods and source locations', '物品':'Items', '配方':'Recipes', '科技':'Techs', '信号':'Signals'
  };
  ns.uiText = text => english && Object.hasOwn(labels, text) ? labels[text] : text;
  ns.localizeShell = function (doc) {
    if (!english) return;
    doc.documentElement.lang = 'en';
    doc.title = 'DSPCore Layout Editor';
    const link = doc.getElementById('editorLanguage');
    link.href = '?lang=zh';
    link.textContent = '中文';
    for (const element of doc.body.querySelectorAll('*')) {
      for (const attr of ['title', 'aria-label', 'placeholder']) {
        if (element.hasAttribute(attr)) element.setAttribute(attr, ns.uiText(element.getAttribute(attr)));
      }
      for (const child of element.childNodes) {
        if (child.nodeType !== 3) continue;
        const key = child.data.trim();
        if (key && Object.hasOwn(labels, key)) child.data = child.data.replace(key, labels[key]);
      }
    }
  };
})(window);
