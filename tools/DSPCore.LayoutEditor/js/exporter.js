/* DSPCore Layout Editor — C# Code, Incremental JSON Patch & Full Revised Table Exporter */
(function (root) {
  'use strict';

  var NS = root.DSPLayoutEditor = root.DSPLayoutEditor || {};

  function csString(str) {
    return JSON.stringify(String(str == null ? '' : str)).replace(/[\u0085\u2028\u2029]/g, function (ch) {
      return '\\u' + ch.charCodeAt(0).toString(16).padStart(4, '0');
    });
  }

  function commentText(str) {
    return String(str || '').replace(/[\r\n\u0085\u2028\u2029]+/g, ' ');
  }

  function formatFloatCs(n) {
    var s = Number(n || 0).toString();
    if (s.indexOf('.') === -1) return s + 'f';
    return s + 'f';
  }

  function arraysEqual(a, b) {
    var aa = a || [];
    var bb = b || [];
    if (aa.length !== bb.length) return false;
    for (var i = 0; i < aa.length; i++) {
      if (aa[i] !== bb[i]) return false;
    }
    return true;
  }

  function Exporter(store, onToast) {
    this.store = store;
    this.onToast = onToast || function () {};
    this.activeTab = 'csharp'; // csharp | patch | full | diff
    this.csharpPhase = 'DataUpdates'; // DataUpdates | DataFinalFixes
    this.modFilter = '__modified__'; // __modified__ | __all__ | <modGuid>

    this.el = {
      modal: document.getElementById('modalExport'),
      summaryBadges: document.getElementById('exportSummaryBadges'),
      phaseSelect: document.getElementById('exportCSharpPhase'),
      modSelect: document.getElementById('exportModFilter'),
      codeWrap: document.getElementById('exportCodeWrap'),
      codeOutput: document.getElementById('exportCodeOutput'),
      diffWrap: document.getElementById('exportDiffWrap'),
      diffList: document.getElementById('exportDiffList'),
      fileHint: document.getElementById('exportFileHint'),
      btnCopy: document.getElementById('btnCopyExport'),
      btnDownload: document.getElementById('btnDownloadExport')
    };

    this._bindEvents();
  }

  Exporter.prototype._bindEvents = function () {
    var self = this;

    this.el.modal.querySelectorAll('[data-export-tab]').forEach(function (btn) {
      btn.addEventListener('click', function () {
        self.activeTab = btn.getAttribute('data-export-tab');
        self.el.modal.querySelectorAll('[data-export-tab]').forEach(function (b) {
          b.classList.toggle('active', b === btn);
        });
        self.render();
      });
    });

    this.el.phaseSelect.addEventListener('change', function () {
      self.csharpPhase = self.el.phaseSelect.value;
      self.render();
    });

    this.el.modSelect.addEventListener('change', function () {
      self.modFilter = self.el.modSelect.value;
      self.render();
    });

    this.el.btnCopy.addEventListener('click', function () {
      var text = self._getCurrentText();
      if (!text) return;
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).then(function () {
          self.onToast('已复制导出内容到剪贴板', 'ok');
        }, function () {
          self._fallbackCopy(text);
        });
      } else {
        self._fallbackCopy(text);
      }
    });

    this.el.btnDownload.addEventListener('click', function () {
      var text = self._getCurrentText();
      if (!text) return;
      var filename = self._getFilename();
      var blob = new Blob([text], { type: 'text/plain;charset=utf-8' });
      var url = URL.createObjectURL(blob);
      var a = document.createElement('a');
      a.href = url;
      a.download = filename;
      document.body.appendChild(a);
      a.click();
      document.body.removeChild(a);
      setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
      self.onToast('已下载文件: ' + filename, 'ok');
    });
  };

  Exporter.prototype._fallbackCopy = function (text) {
    var ta = document.createElement('textarea');
    ta.value = text;
    ta.style.position = 'fixed';
    ta.style.left = '-9999px';
    document.body.appendChild(ta);
    ta.select();
    try {
      if (!document.execCommand('copy')) throw new Error();
      this.onToast('已复制导出内容到剪贴板', 'ok');
    } catch (e) {
      this.onToast('复制失败，请手动选中代码复制', 'error');
    }
    document.body.removeChild(ta);
  };

  Exporter.prototype.open = function () {
    this._populateModFilter();
    this.render();
    this.el.modal.classList.remove('hidden');
  };

  Exporter.prototype.close = function () {
    this.el.modal.classList.add('hidden');
  };

  Exporter.prototype._populateModFilter = function () {
    var mods = this.store.getAllModGuids();
    var prev = this.modFilter;
    var html =
      '<option value="__modified__">仅已修改条目</option>' +
      '<option value="__all__">全部条目</option>';
    for (var i = 0; i < mods.length; i++) {
      html += '<option value="' + NS.escapeHtml(mods[i]) + '">按模组: ' + NS.escapeHtml(mods[i]) + '</option>';
    }
    this.el.modSelect.innerHTML = html;
    if (prev === '__modified__' || prev === '__all__' || mods.indexOf(prev) !== -1) {
      this.el.modSelect.value = prev;
    } else {
      this.modFilter = '__modified__';
      this.el.modSelect.value = '__modified__';
    }
  };

  Exporter.prototype._getFilename = function () {
    if (this.activeTab === 'csharp') return 'LayoutOverrides.cs';
    if (this.activeTab === 'content') return 'content.json';
    if (this.activeTab === 'patch') return 'layout-overrides.json';
    if (this.activeTab === 'full') return 'layout-revised-tables.json';
    return 'layout-diff.txt';
  };

  Exporter.prototype._filterDiffsByMod = function (diffs) {
    var mod = this.modFilter;
    if (mod === '__modified__' || mod === '__all__') return diffs;
    return {
      addedTabs: diffs.addedTabs.filter(function (t) { return t.ownerModGuid === mod; }),
      items: diffs.items.filter(function (x) { return x.current.sourceModGuid === mod; }),
      recipes: diffs.recipes.filter(function (x) { return x.current.sourceModGuid === mod; }),
      techs: diffs.techs.filter(function (x) { return x.current.sourceModGuid === mod; })
    };
  };

  Exporter.prototype.generateCSharp = function () {
    var rawDiffs = this.store.computeDiffs();
    var diffs = this._filterDiffsByMod(rawDiffs);
    var phase = this.csharpPhase;

    var lines = [];
    lines.push('// Generated by DSPCore Layout Editor · ' + new Date().toISOString());
    lines.push('// 在插件 Awake() 中调用 LayoutOverrides.ApplyLayoutOverrides(mod);');
    lines.push('using DSPCore;');
    lines.push('using UnityEngine;');
    lines.push('');
    lines.push('internal static class LayoutOverrides');
    lines.push('{');
    var methodStart = lines.length;
    function finish() {
      for (var i = methodStart; i < lines.length; i++) if (lines[i]) lines[i] = '    ' + lines[i];
      return lines.join('\n') + '\n}\n';
    }
    lines.push('public static void ApplyLayoutOverrides(ModContext mod)');
    lines.push('{');

    var addedTabVars = new Map();
    if (diffs.addedTabs.length > 0) {
      lines.push('    // 1. 注册新建自定义分页');
      for (var ti = 0; ti < diffs.addedTabs.length; ti++) {
        var t = diffs.addedTabs[ti];
        var varName = 'tab' + t.slot;
        addedTabVars.set(t.slot, varName);
        var tabKey = t.id || ('tab-' + t.slot);
        var ownerPrefix = t.ownerModGuid && t.ownerModGuid + ':';
        if (ownerPrefix && tabKey.startsWith(ownerPrefix)) tabKey = tabKey.slice(ownerPrefix.length);
        var iconArg = t.iconPath ? csString(t.iconPath) : '"Icons/ItemRecipe/iron-ingot" /* TODO: 替换为分页图标路径 */';
        lines.push('    TabSlot ' + varName + ' = mod.RegisterTab(' + csString(tabKey) + ', ' + csString(t.title || tabKey) + ', ' + iconArg + '); // 期望槽位: ' + t.slot);
      }
      lines.push('');
    }

    var newTechs = diffs.techs.filter(function (x) { return x.isNew; });
    var editedTechs = diffs.techs.filter(function (x) { return !x.isNew; });

    var newKeys = new Map();
    rawDiffs.techs.forEach(function (entry) {
      if (!entry.isNew) return;
      var tech = entry.current;
      var prefix = newTechs.indexOf(entry) < 0 ? tech.sourceModGuid + ':' : '';
      newKeys.set(tech.id, prefix + 'tech-' + tech.id);
    });
    function builderRef(id) {
      return newKeys.has(id) ? csString(newKeys.get(id)) : id;
    }

    var hasPhaseBody = diffs.items.length > 0 || diffs.recipes.length > 0 || editedTechs.length > 0;
    if (!hasPhaseBody && diffs.addedTabs.length === 0 && newTechs.length === 0) {
      lines.push('    // 当前筛选范围内没有已修改的布局或科技树变更。');
      lines.push('}');
      return finish();
    }

    var tabs = new Map(this.store.state.tabs.map(function (tab) { return [tab.slot, tab.id]; }));
    function writeGrid(target, gi) {
      if (!gi || gi <= 0) {
        lines.push('            ' + target + '.GridIndex = 0;');
        return;
      }
      var d = NS.GridUtil.decode(gi);
      var slot = addedTabVars.get(d.tab);
      var indent = '            ';
      if (!slot && d.tab > 2 && tabs.get(d.tab)) {
        slot = target + 'Tab';
        lines.push(indent + 'if (TabSlot.TryGet(' + csString(tabs.get(d.tab)) + ', out var ' + slot + '))');
        indent += '    ';
      }
      lines.push(indent + target + '.GridIndex = ' + (slot || 'TabSlot.Vanilla(' + d.tab + ')') + '.GridIndex(row: ' + d.row + ', index: ' + d.col + ');');
    }

    if (hasPhaseBody) {
      lines.push('    mod.' + phase + '(data =>');
      lines.push('    {');

      if (diffs.items.length > 0) {
        lines.push('        // --- 物品排布调整 (Items) ---');
        for (var i = 0; i < diffs.items.length; i++) {
          var it = diffs.items[i].current;
          var baseIt = diffs.items[i].baseline;
          lines.push('        if (data.TryGetItem(' + it.id + ', out var item' + it.id + ')) // ' + commentText(it.name));
          lines.push('        {');
          if (!baseIt || it.gridIndex !== baseIt.gridIndex) {
            writeGrid('item' + it.id, it.gridIndex);
          }
          if (!baseIt || it.buildIndex !== baseIt.buildIndex) {
            lines.push('            item' + it.id + '.BuildIndex = ' + it.buildIndex + ';');
          }
          lines.push('        }');
        }
        lines.push('');
      }

      if (diffs.recipes.length > 0) {
        lines.push('        // --- 配方排布调整 (Recipes) ---');
        for (var r = 0; r < diffs.recipes.length; r++) {
          var rec = diffs.recipes[r].current;
          lines.push('        if (data.TryGetRecipe(' + rec.id + ', out var recipe' + rec.id + ')) // ' + commentText(rec.name));
          lines.push('        {');
          writeGrid('recipe' + rec.id, rec.gridIndex);
          lines.push('        }');
        }
        lines.push('');
      }

      if (editedTechs.length > 0) {
        lines.push('        // --- 科技树坐标与依赖调整 (Techs) ---');
        for (var k = 0; k < editedTechs.length; k++) {
          var cur = editedTechs[k].current;
          var base = editedTechs[k].baseline;
          var condition = 'data.TryGetTech(' + cur.id + ', out var tech' + cur.id + ')';
          var refs = new Map();
          function runtimeRef(id) {
            if (!newKeys.has(id)) return id;
            if (!refs.has(id)) {
              var variable = 'pre' + cur.id + '_' + id;
              condition += ' && data.TryGetTechId(' + csString(newKeys.get(id)) + ', out int ' + variable + ')';
              refs.set(id, variable);
            }
            return refs.get(id);
          }
          var preChanged = !arraysEqual(cur.preTechs, base.preTechs);
          var implicitChanged = !arraysEqual(cur.preTechsImplicit, base.preTechsImplicit);
          var preArgs = preChanged ? cur.preTechs.map(runtimeRef).join(', ') : '';
          var impArgs = implicitChanged ? cur.preTechsImplicit.map(runtimeRef).join(', ') : '';
          lines.push('        if (' + condition + ') // ' + commentText(cur.name));
          lines.push('        {');
          if (cur.name !== base.name) {
            lines.push('            tech' + cur.id + '.Name = ' + csString(cur.name) + ';');
            lines.push('            tech' + cur.id + '.RefreshTranslation();');
          }
          if (cur.x !== base.x || cur.y !== base.y) {
            lines.push('            tech' + cur.id + '.Position = new Vector2(' + formatFloatCs(cur.x) + ', ' + formatFloatCs(cur.y) + ');');
          }
          if (cur.page !== base.page) {
            lines.push('            tech' + cur.id + '.SetPage(' + (cur.page === 1 ? 'TechPage.Upgrade' : 'TechPage.Technology') + ');');
          }
          if (cur.isHidden !== base.isHidden) {
            lines.push('            tech' + cur.id + '.SetHidden(' + (cur.isHidden ? 'true' : 'false') + ');');
          }
          if (preChanged) {
            var preArr = preArgs ? ('new[] { ' + preArgs + ' }') : 'System.Array.Empty<int>()';
            lines.push('            tech' + cur.id + '.PreTechs = ' + preArr + ';');
          }
          if (implicitChanged) {
            lines.push('            tech' + cur.id + '.SetPreTechsImplicit(' + impArgs + ');');
          }
          if (!arraysEqual(cur.unlockRecipes, base.unlockRecipes)) {
            var unlockArr = cur.unlockRecipes.length ? ('new[] { ' + cur.unlockRecipes.join(', ') + ' }') : 'System.Array.Empty<int>()';
            lines.push('            tech' + cur.id + '.UnlockRecipes = ' + unlockArr + ';');
          }
          if (cur.hashNeeded !== base.hashNeeded) {
            lines.push('            tech' + cur.id + '.HashNeeded = ' + cur.hashNeeded + ';');
          }
          lines.push('        }');
        }
      }

      lines.push('    });');
    }

    if (newTechs.length > 0) {
      lines.push('');
      lines.push('    // --- 新建科技节点模板（建议放在 mod.Data(...) 阶段并补充本地化 Key）---');
      lines.push('    mod.Data(data =>');
      lines.push('    {');
      for (var nt = 0; nt < newTechs.length; nt++) {
        var c = newTechs[nt].current;
        var key = 'tech-' + c.id;
        if (!c.items.length || c.items.length !== c.itemPoints.length || !Number.isSafeInteger(c.hashNeeded) || c.hashNeeded < 1)
          throw new Error('Invalid research cost for ' + key);
        var costs = c.items.map(function (id, i) {
          if (!Number.isInteger(id) || id < 1 || id >= 12000 || !Number.isInteger(c.itemPoints[i]) || c.itemPoints[i] < 1 || c.itemPoints[i] > 2147483647)
            throw new Error('Invalid research item for ' + key);
          return 'new ItemAmount(' + id + ', ' + c.itemPoints[i] + ')';
        });
        lines.push('        data.CreateTech(' + csString(key) + ', ResearchCost.Hash(' + c.hashNeeded + ', ' + costs.join(', ') + ')).Name(' + csString(c.name) + ')');
        lines.push('            .Position(' + formatFloatCs(c.x) + ', ' + formatFloatCs(c.y) + ')');
        if (c.page === 1) lines.push('            .Page(TechPage.Upgrade)');
        if (c.isHidden) lines.push('            .Hidden(true)');
        for (var p = 0; p < c.preTechs.length; p++) {
          lines.push('            .PreTech(' + builderRef(c.preTechs[p]) + ')');
        }
        for (var ip = 0; ip < c.preTechsImplicit.length; ip++) {
          lines.push('            .PreTechImplicit(' + builderRef(c.preTechsImplicit[ip]) + ')');
        }
        for (var ur = 0; ur < c.unlockRecipes.length; ur++) {
          lines.push('            .UnlockRecipe(' + c.unlockRecipes[ur] + ')');
        }
        lines[lines.length - 1] += ';';
      }
      lines.push('    });');
    }

    lines.push('}');
    return finish();
  };

  Exporter.prototype.generateIncrementalPatch = function () {
    var rawDiffs = this.store.computeDiffs();
    var diffs = this._filterDiffsByMod(rawDiffs);

    var patch = {
      schemaVersion: 1,
      format: 'dspcore-layout-overrides',
      generatedAt: new Date().toISOString(),
      addedTabs: diffs.addedTabs,
      items: diffs.items.map(function (entry) {
        var o = { id: entry.current.id, name: entry.current.name, sourceModGuid: entry.current.sourceModGuid };
        if (!entry.baseline || entry.current.gridIndex !== entry.baseline.gridIndex) {
          o.gridIndex = entry.current.gridIndex;
        }
        if (!entry.baseline || entry.current.buildIndex !== entry.baseline.buildIndex) {
          o.buildIndex = entry.current.buildIndex;
        }
        return o;
      }),
      recipes: diffs.recipes.map(function (entry) {
        return {
          id: entry.current.id,
          name: entry.current.name,
          sourceModGuid: entry.current.sourceModGuid,
          gridIndex: entry.current.gridIndex
        };
      }),
      techs: diffs.techs.map(function (entry) {
        var cur = entry.current;
        var base = entry.baseline;
        var o = { id: cur.id, name: cur.name, sourceModGuid: cur.sourceModGuid };
        if (entry.isNew) {
          o.isNew = true;
          o.page = cur.page;
          o.x = cur.x;
          o.y = cur.y;
          o.isHidden = cur.isHidden;
          o.preTechs = cur.preTechs;
          o.preTechsImplicit = cur.preTechsImplicit;
          o.unlockRecipes = cur.unlockRecipes;
          o.hashNeeded = cur.hashNeeded;
          o.items = cur.items;
          o.itemPoints = cur.itemPoints;
          return o;
        }
        if (cur.x !== base.x || cur.y !== base.y) { o.x = cur.x; o.y = cur.y; }
        if (cur.page !== base.page) o.page = cur.page;
        if (cur.isHidden !== base.isHidden) o.isHidden = cur.isHidden;
        if (!arraysEqual(cur.preTechs, base.preTechs)) o.preTechs = cur.preTechs;
        if (!arraysEqual(cur.preTechsImplicit, base.preTechsImplicit)) o.preTechsImplicit = cur.preTechsImplicit;
        if (!arraysEqual(cur.unlockRecipes, base.unlockRecipes)) o.unlockRecipes = cur.unlockRecipes;
        if (cur.hashNeeded !== base.hashNeeded) o.hashNeeded = cur.hashNeeded;
        return o;
      })
    };

    return JSON.stringify(patch, null, 2);
  };

  // A content file belongs to one importing mod. Keep the original declarations, including
  // fields the visual editor does not edit. Snapshot exports only include changed fields.
  Exporter.prototype.generateContent = function () {
    const st = this.store.state;
    const diffs = this.store.computeDiffs();
    const out = { format: 'dspcore-content', schemaVersion: 1, tabs: [], items: [], recipes: [], techs: [] };
    const usedSlots = new Set();
    const refs = {items: new Set(), recipes: new Set(), techs: new Set()};
    const file = st.format === out.format;
    for (const type of ['items', 'recipes', 'techs']) {
      const changed = new Map(diffs[type].map(e => [e.current.id, e]));
      const fields = type === 'items' ? ['gridIndex', 'buildIndex'] : type === 'recipes' ? ['gridIndex'] :
        ['name', 'x', 'y', 'page', 'isHidden', 'preTechs', 'preTechsImplicit', 'unlockRecipes', 'hashNeeded', 'items', 'itemPoints'];
      for (const row of st[type]) {
        const change = changed.get(row.id);
        if (!file && !change) continue;
        const original = row.contentRow;
        const value = original ? { ...original } : { id: row.id };
        if (row.target) value.target = row.target;
        if (change) {
          const base = change.baseline;
          if (!base && type === 'techs') value.key = 'tech-' + row.id;
          for (const field of fields) {
            if (!base || JSON.stringify(row[field]) !== JSON.stringify(base[field])) value[field] = row[field];
          }
          if (value.x != null || value.y != null) { value.x = row.x; value.y = row.y; }
        }
        if (value.gridIndex >= 3000) usedSlots.add(Math.floor(value.gridIndex / 1000));
        for (const id of [...(value.items || []), ...(value.results || [])]) refs.items.add(id);
        for (const id of value.unlockRecipes || []) refs.recipes.add(id);
        for (const id of [...(value.preTechs || []), ...(value.preTechsImplicit || [])]) refs.techs.add(id);
        out[type].push(value);
      }
    }
    for (const type of Object.keys(refs)) {
      const seen = new Set(out[type].map(r => r.id));
      for (const row of st[type]) {
        if (refs[type].has(row.id) && !seen.has(row.id) && row.target) out[type].push({id:row.id, target:row.target});
      }
    }
    for (const tab of st.tabs) {
      if (tab.slot <= 2) continue;
      const prefix = tab.ownerModGuid && tab.ownerModGuid + ':';
      const local = prefix && tab.id.startsWith(prefix) ? tab.id.slice(prefix.length) : tab.id;
      if (this.store.isTabAdded(tab.slot)) {
        out.tabs.push({slot:tab.slot, id:local, title:tab.title || local, iconPath:tab.iconPath});
      } else if (file) out.tabs.push(tab);
      else if (usedSlots.has(tab.slot)) out.tabs.push({slot:tab.slot, id:prefix ? prefix + local : tab.id});
    }
    return JSON.stringify(out, null, 2);
  };

  Exporter.prototype.generateFullRevisedTables = function () {
    var st = this.store.state;
    var filter = this.modFilter;
    var self = this;

    var filterItems = function (it) {
      if (filter === '__all__') return true;
      if (filter === '__modified__') return self.store.isItemDirty(it.id);
      return it.sourceModGuid === filter;
    };
    var filterRecipes = function (r) {
      if (filter === '__all__') return true;
      if (filter === '__modified__') return self.store.isRecipeDirty(r.id);
      return r.sourceModGuid === filter;
    };
    var filterTechs = function (t) {
      if (filter === '__all__') return true;
      if (filter === '__modified__') return self.store.isTechDirty(t.id);
      return t.sourceModGuid === filter;
    };
    var filterTabs = function (tab) {
      if (filter === '__all__') return true;
      if (filter === '__modified__') return self.store.isTabAdded(tab.slot);
      return tab.ownerModGuid === filter;
    };

    var out = {
      schemaVersion: st.schemaVersion || 1,
      exportedAt: new Date().toISOString(),
      filterScope: filter,
      tabs: st.tabs.filter(filterTabs),
      items: st.items.filter(filterItems),
      recipes: st.recipes.filter(filterRecipes),
      techs: st.techs.filter(filterTechs),
      signals: st.signals.filter(s => filter === '__all__' || s.sourceModGuid === filter),
      iconSet: st.iconSet,
      gameVersion: st.gameVersion
    };

    return JSON.stringify(out, null, 2);
  };

  Exporter.prototype._getCurrentText = function () {
    if (this.activeTab === 'content') return this.generateContent();
    if (this.activeTab === 'csharp') return this.generateCSharp();
    if (this.activeTab === 'patch') return this.generateIncrementalPatch();
    if (this.activeTab === 'full') return this.generateFullRevisedTables();
    return this.el.diffList.innerText;
  };

  Exporter.prototype.render = function () {
    var diffs = this._filterDiffsByMod(this.store.computeDiffs());
    this.el.summaryBadges.textContent =
      '新增分页 ' + diffs.addedTabs.length +
      ' · 物品 ' + diffs.items.length +
      ' · 配方 ' + diffs.recipes.length +
      ' · 科技 ' + diffs.techs.length;

    this.el.phaseSelect.closest('label').style.display = this.activeTab === 'csharp' ? 'inline-flex' : 'none';
    this.el.modSelect.disabled = this.activeTab === 'content';
    this.el.fileHint.textContent = this._getFilename() + (this.activeTab === 'content' ? ' · 包含本文件声明和全部布局修改，交给 mod.ImportContent 读取' : '');

    if (this.activeTab === 'diff') {
      this.el.codeWrap.classList.add('hidden');
      this.el.diffWrap.classList.remove('hidden');
      this._renderDiffView(diffs);
    } else {
      this.el.diffWrap.classList.add('hidden');
      this.el.codeWrap.classList.remove('hidden');
      this.el.codeOutput.textContent = this._getCurrentText();
    }
  };

  Exporter.prototype._renderDiffView = function (diffs) {
    var rows = [];
    diffs.addedTabs.forEach(function (t) {
      rows.push({
        kind: '新增分页',
        title: 'Slot ' + t.slot + ' · ' + (t.title || t.id),
        mod: t.ownerModGuid,
        changes: [{ field: 'tab', from: '无', to: t.id + ' (Slot ' + t.slot + ')' }]
      });
    });
    diffs.items.forEach(function (x) {
      rows.push({
        kind: '物品',
        title: '#' + x.current.id + ' ' + x.current.name,
        mod: x.current.sourceModGuid,
        changes: x.changes
      });
    });
    diffs.recipes.forEach(function (x) {
      rows.push({
        kind: '配方',
        title: '#' + x.current.id + ' ' + x.current.name,
        mod: x.current.sourceModGuid,
        changes: x.changes
      });
    });
    diffs.techs.forEach(function (x) {
      rows.push({
        kind: x.isNew ? '新建科技' : '科技',
        title: '#' + x.current.id + ' ' + x.current.name,
        mod: x.current.sourceModGuid,
        changes: x.changes
      });
    });

    if (rows.length === 0) {
      this.el.diffList.innerHTML = '<div class="inspector-empty">当前筛选范围内暂无修改记录。</div>';
      return;
    }

    var html = '';
    for (var i = 0; i < rows.length; i++) {
      var r = rows[i];
      var chHtml = '';
      for (var j = 0; j < r.changes.length; j++) {
        var ch = r.changes[j];
        chHtml += '<div class="diff-change mono">' +
          '<span class="accent-cyan">' + NS.escapeHtml(ch.field) + ':</span>' +
          (ch.from != null ? '<span class="diff-old">' + NS.escapeHtml(String(ch.from)) + '</span><span>→</span>' : '') +
          '<span class="diff-new">' + NS.escapeHtml(String(ch.to)) + '</span>' +
        '</div>';
      }
      html +=
        '<div class="diff-row">' +
          '<div class="diff-row-head">' +
            '<span><span class="tag tag-mod mono" style="margin-right:6px;">' + NS.escapeHtml(r.kind) + '</span>' + NS.escapeHtml(r.title) + '</span>' +
            '<span class="mono" style="font-size:11px;color:var(--text-secondary);">' + NS.escapeHtml(r.mod || '') + '</span>' +
          '</div>' +
          chHtml +
        '</div>';
    }
    this.el.diffList.innerHTML = html;
  };

  NS.Exporter = Exporter;
})(window);
