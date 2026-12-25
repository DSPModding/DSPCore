/* DSPCore Layout Editor — Reusable Grid Workspace (Recipes & Items) */
(function (root) {
  'use strict';

  var NS = root.DSPLayoutEditor = root.DSPLayoutEditor || {};

  var RECIPE_TYPES = {
    0: 'None',
    1: '熔炼 (Smelt)',
    2: '化工 (Chemical)',
    3: '精炼 (Refine)',
    4: '制造 (Assemble)',
    5: '粒子 (Particle)',
    6: '交换 (Exchange)',
    7: '光子 (PhotonStore)',
    8: '分馏 (Fractionate)',
    15: '科研 (Research)'
  };

  var ITEM_TYPES = {
    0: 'Unknown',
    1: '自然资源 (Resource)',
    2: '基础材料 (Material)',
    3: '工业组件 (Component)',
    4: '成品 (Product)',
    5: '物流设施 (Logistics)',
    6: '生产设施 (Production)',
    7: '装饰 (Decoration)',
    8: '炮塔 (Turret)',
    9: '防御 (Defense)',
    10: '黑雾 (DarkFog)',
    11: '研究矩阵 (Matrix)'
  };

  function GridWorkspace(options) {
    this.kind = options.kind; // 'recipes' or 'items'
    this.container = options.container;
    this.store = options.store;
    this.atlas = options.atlas;
    this.callbacks = options.callbacks || {};

    this.activeTab = 1;
    this.cols = 14; // 14 or 17
    this.selectedId = null;
    this.searchQuery = '';
    this.filterMode = 'all'; // all | unplaced | collision | dirty | mod | buildable
    this.modFilter = '__all__';
    this.dragPayload = null;

    this._buildSkeleton();
    this._bindEvents();
  }

  GridWorkspace.prototype._label = function () {
    return this.kind === 'items' ? '物品' : '配方';
  };

  GridWorkspace.prototype._isDirty = function (id) {
    return this.kind === 'items' ? this.store.isItemDirty(id) : this.store.isRecipeDirty(id);
  };

  GridWorkspace.prototype._getEntry = function (id) {
    return this.kind === 'items' ? this.store.getItem(id) : this.store.getRecipe(id);
  };

  GridWorkspace.prototype._getBaselineEntry = function (id) {
    return this.kind === 'items' ? this.store.getBaselineItem(id) : this.store.getBaselineRecipe(id);
  };

  GridWorkspace.prototype._buildSkeleton = function () {
    var title = this.kind === 'items' ? '物品列表 / 未排布' : '配方列表 / 未排布';
    var inspectorTitle = this.kind === 'items' ? '物品属性检视器' : '配方属性检视器';

    this.container.innerHTML =
      '<div class="grid-ws-layout">' +
        // Left Sidebar
        '<aside class="panel panel-left">' +
          '<div class="panel-header">' +
            '<span class="panel-title">' + title + '</span>' +
            '<span class="mono" style="font-size:11px;color:var(--text-secondary);" data-role="list-count">0</span>' +
          '</div>' +
          '<div class="sidebar-filters">' +
            '<input type="text" class="input" data-role="search" placeholder="搜索名称 / ID / 模组...">' +
            '<select class="select" style="width:100%;" data-role="mod-filter"><option value="__all__">全部来源模组</option></select>' +
            '<div class="filter-bar" data-role="filter-chips"></div>' +
          '</div>' +
          '<div class="sidebar-list" data-role="sidebar-list"></div>' +
          '<div class="unplace-banner">将右侧网格单元格拖回此列表可移除排布 (GridIndex = 0)</div>' +
        '</aside>' +
        // Center Grid Stage
        '<section class="grid-stage">' +
          '<div class="grid-toolbar">' +
            '<div class="tab-strip" data-role="tab-strip"></div>' +
            '<div class="grid-toolbar-right">' +
              '<span class="mono" style="font-size:11px;color:var(--amber);" data-role="overflow-warn"></span>' +
              '<div class="dim-switcher" role="group" aria-label="网格列数">' +
                '<button class="dim-btn mono active" data-cols="14">14×8 标准</button>' +
                '<button class="dim-btn mono" data-cols="17">17×8 扩展</button>' +
              '</div>' +
            '</div>' +
          '</div>' +
          '<div class="grid-scroll-area">' +
            '<div class="grid-frame">' +
              '<div class="grid-col-headers mono" data-role="col-headers"></div>' +
              '<div class="grid-body-wrap">' +
                '<div class="grid-row-headers mono" data-role="row-headers"></div>' +
                '<div class="grid-matrix cols-14" data-role="grid-matrix"></div>' +
              '</div>' +
            '</div>' +
            '<div class="grid-legend">' +
              '<div class="legend-items">' +
                '<span class="legend-entry"><span class="swatch" style="background:#5cd1ff;"></span>原版</span>' +
                '<span class="legend-entry"><span class="swatch" style="background:#f5a642;"></span>模组 / 已修改角标</span>' +
                '<span class="legend-entry"><span class="swatch" style="background:#ff4d5a;border-color:#ff4d5a;"></span>GridIndex 冲突</span>' +
              '</div>' +
              '<span class="mono">拖拽单元格互换位置 · 按住 Alt 拖放可叠放 · 拖到分页标签可跨页移动</span>' +
            '</div>' +
          '</div>' +
        '</section>' +
        // Right Inspector
        '<aside class="panel panel-right">' +
          '<div class="panel-header">' +
            '<span class="panel-title">' + inspectorTitle + '</span>' +
            '<span class="mono" style="font-size:11px;color:var(--text-muted);" data-role="inspector-id">—</span>' +
          '</div>' +
          '<div class="inspector-body" data-role="inspector-body"></div>' +
        '</aside>' +
      '</div>';

    this.el = {
      listCount: this.container.querySelector('[data-role="list-count"]'),
      search: this.container.querySelector('[data-role="search"]'),
      modFilter: this.container.querySelector('[data-role="mod-filter"]'),
      filterChips: this.container.querySelector('[data-role="filter-chips"]'),
      sidebarList: this.container.querySelector('[data-role="sidebar-list"]'),
      tabStrip: this.container.querySelector('[data-role="tab-strip"]'),
      overflowWarn: this.container.querySelector('[data-role="overflow-warn"]'),
      colHeaders: this.container.querySelector('[data-role="col-headers"]'),
      rowHeaders: this.container.querySelector('[data-role="row-headers"]'),
      gridMatrix: this.container.querySelector('[data-role="grid-matrix"]'),
      inspectorId: this.container.querySelector('[data-role="inspector-id"]'),
      inspectorBody: this.container.querySelector('[data-role="inspector-body"]')
    };

    // Row headers R1..R8 are static
    var rowHtml = '';
    for (var r = 1; r <= 8; r++) {
      rowHtml += '<div class="grid-row-label">R' + r + '</div>';
    }
    this.el.rowHeaders.innerHTML = rowHtml;
  };

  GridWorkspace.prototype._bindEvents = function () {
    var self = this;

    // Search
    this.el.search.addEventListener('input', function () {
      self.searchQuery = self.el.search.value.trim().toLowerCase();
      self._renderSidebar();
      self._renderGrid();
    });

    // Mod dropdown
    this.el.modFilter.addEventListener('change', function () {
      self.modFilter = self.el.modFilter.value;
      self._renderSidebar();
      self._renderGrid();
    });

    // Filter chips
    this.el.filterChips.addEventListener('click', function (ev) {
      var btn = ev.target.closest('.filter-chip');
      if (!btn) return;
      self.filterMode = btn.getAttribute('data-filter') || 'all';
      self._renderFilterChips();
      self._renderSidebar();
    });

    // Dimensions switcher
    this.container.querySelectorAll('.dim-btn').forEach(function (btn) {
      btn.addEventListener('click', function () {
        var c = parseInt(btn.getAttribute('data-cols'), 10) || 14;
        self.cols = c;
        self.container.querySelectorAll('.dim-btn').forEach(function (b) {
          b.classList.toggle('active', parseInt(b.getAttribute('data-cols'), 10) === c);
        });
        self._renderGrid();
      });
    });

    // Tab strip clicks & drop-to-move-across-tabs
    this.el.tabStrip.addEventListener('click', function (ev) {
      var addBtn = ev.target.closest('[data-action="add-tab"]');
      if (addBtn) {
        if (self.callbacks.onOpenAddTab) self.callbacks.onOpenAddTab();
        return;
      }
      var tabBtn = ev.target.closest('[data-tab-slot]');
      if (!tabBtn) return;
      self.activeTab = parseInt(tabBtn.getAttribute('data-tab-slot'), 10) || 1;
      self._renderTabs();
      self._renderGrid();
    });

    this.el.tabStrip.addEventListener('dragover', function (ev) {
      var tabBtn = ev.target.closest('[data-tab-slot]');
      if (!tabBtn || !self.dragPayload) return;
      ev.preventDefault();
      ev.dataTransfer.dropEffect = 'move';
      self.el.tabStrip.querySelectorAll('.drag-over-tab').forEach(function (el) {
        if (el !== tabBtn) el.classList.remove('drag-over-tab');
      });
      tabBtn.classList.add('drag-over-tab');
    });

    this.el.tabStrip.addEventListener('dragleave', function (ev) {
      var tabBtn = ev.target.closest('[data-tab-slot]');
      if (tabBtn) tabBtn.classList.remove('drag-over-tab');
    });

    this.el.tabStrip.addEventListener('drop', function (ev) {
      var tabBtn = ev.target.closest('[data-tab-slot]');
      self.el.tabStrip.querySelectorAll('.drag-over-tab').forEach(function (el) { el.classList.remove('drag-over-tab'); });
      if (!tabBtn || !self.dragPayload) return;
      ev.preventDefault();
      var targetTab = parseInt(tabBtn.getAttribute('data-tab-slot'), 10);
      var payload = self.dragPayload;
      self.dragPayload = null;
      self._moveEntryToTab(payload.id, targetTab);
    });

    // Sidebar click & dragstart & drop-to-unplace
    this.el.sidebarList.addEventListener('click', function (ev) {
      var itemEl = ev.target.closest('[data-entry-id]');
      if (!itemEl) return;
      var id = parseInt(itemEl.getAttribute('data-entry-id'), 10);
      self.selectEntry(id, true);
    });

    this.el.sidebarList.addEventListener('dragstart', function (ev) {
      var itemEl = ev.target.closest('[data-entry-id]');
      if (!itemEl) return;
      var id = parseInt(itemEl.getAttribute('data-entry-id'), 10);
      self.dragPayload = { kind: self.kind, id: id, from: 'sidebar' };
      ev.dataTransfer.effectAllowed = 'move';
      ev.dataTransfer.setData('text/plain', String(id));
    });

    this.el.sidebarList.addEventListener('dragend', function () {
      self.dragPayload = null;
      self._clearDragHighlights();
    });

    this.el.sidebarList.addEventListener('dragover', function (ev) {
      if (!self.dragPayload || self.dragPayload.from !== 'grid') return;
      ev.preventDefault();
      ev.dataTransfer.dropEffect = 'move';
      self.el.sidebarList.classList.add('drop-unplace-active');
    });

    this.el.sidebarList.addEventListener('dragleave', function () {
      self.el.sidebarList.classList.remove('drop-unplace-active');
    });

    this.el.sidebarList.addEventListener('drop', function (ev) {
      self.el.sidebarList.classList.remove('drop-unplace-active');
      if (!self.dragPayload || self.dragPayload.from !== 'grid') return;
      ev.preventDefault();
      var id = self.dragPayload.id;
      self.dragPayload = null;
      self._setEntryGridIndex(id, 0);
      if (self.callbacks.onToast) {
        self.callbacks.onToast('已移除 #' + id + ' 的排布 (GridIndex = 0)', 'warn');
      }
    });

    // Grid Matrix interactions
    this.el.gridMatrix.addEventListener('click', function (ev) {
      var cell = ev.target.closest('.grid-cell');
      if (!cell) return;
      var gi = parseInt(cell.getAttribute('data-grid-index'), 10);
      var map = self.store.getGridIndexMap(self.kind);
      var entries = map.get(gi);
      if (!entries || entries.length === 0) return;

      // Cycle through colliding items if already selected in this cell
      var curIdx = entries.findIndex(function (e) { return e.id === self.selectedId; });
      var nextEntry = entries[(curIdx + 1) % entries.length];
      self.selectEntry(nextEntry.id, false);
    });

    this.el.gridMatrix.addEventListener('dragstart', function (ev) {
      var cell = ev.target.closest('.grid-cell.occupied');
      if (!cell) {
        ev.preventDefault();
        return;
      }
      var gi = parseInt(cell.getAttribute('data-grid-index'), 10);
      var map = self.store.getGridIndexMap(self.kind);
      var entries = map.get(gi) || [];
      if (entries.length === 0) {
        ev.preventDefault();
        return;
      }
      // Prefer currently selected entry if it's in this cell, else first entry
      var entry = entries.find(function (e) { return e.id === self.selectedId; }) || entries[0];
      self.dragPayload = { kind: self.kind, id: entry.id, from: 'grid', sourceGridIndex: gi };
      ev.dataTransfer.effectAllowed = 'move';
      ev.dataTransfer.setData('text/plain', String(entry.id));
    });

    this.el.gridMatrix.addEventListener('dragend', function () {
      self.dragPayload = null;
      self._clearDragHighlights();
    });

    this.el.gridMatrix.addEventListener('dragover', function (ev) {
      if (!self.dragPayload || self.dragPayload.kind !== self.kind) return;
      var cell = ev.target.closest('.grid-cell');
      if (!cell) return;
      ev.preventDefault();
      ev.dataTransfer.dropEffect = 'move';
      self.el.gridMatrix.querySelectorAll('.grid-cell.drag-over').forEach(function (c) {
        if (c !== cell) c.classList.remove('drag-over');
      });
      cell.classList.add('drag-over');
    });

    this.el.gridMatrix.addEventListener('dragleave', function (ev) {
      var cell = ev.target.closest('.grid-cell');
      if (cell) cell.classList.remove('drag-over');
    });

    this.el.gridMatrix.addEventListener('drop', function (ev) {
      var cell = ev.target.closest('.grid-cell');
      self._clearDragHighlights();
      if (!cell || !self.dragPayload || self.dragPayload.kind !== self.kind) return;
      ev.preventDefault();

      var targetGi = parseInt(cell.getAttribute('data-grid-index'), 10);
      var payload = self.dragPayload;
      self.dragPayload = null;

      if (payload.from === 'grid' && payload.sourceGridIndex === targetGi) return;

      var forceStack = ev.altKey;
      var map = self.store.getGridIndexMap(self.kind);
      var targetEntries = map.get(targetGi) || [];

      if (targetEntries.some(function (entry) { return entry.id === payload.id; })) {
        self.selectEntry(payload.id, false);
        return;
      }
      self.selectedId = payload.id;
      if (payload.from === 'grid' && !forceStack && targetEntries.length === 1 && targetEntries[0].id !== payload.id) {
        // Clean swap between two occupied cells
        var swapTargetId = targetEntries[0].id;
        var sourceGi = payload.sourceGridIndex;
        self.store.mutate('grid-swap', function (st) {
          var col = self.kind === 'items' ? st.items : st.recipes;
          var a = col.find(function (x) { return x.id === payload.id; });
          var b = col.find(function (x) { return x.id === swapTargetId; });
          if (a && b) {
            a.gridIndex = targetGi;
            b.gridIndex = sourceGi;
          }
        });
        if (self.callbacks.onToast) {
          self.callbacks.onToast('已交换 #' + payload.id + ' 与 #' + swapTargetId + ' 的位置', 'ok');
        }
      } else {
        self._setEntryGridIndex(payload.id, targetGi);
      }
    });

    this.el.gridMatrix.addEventListener('mouseover', function (ev) {
      var cell = ev.target.closest('.grid-cell');
      if (!cell || !self.callbacks.onStatusHint) return;
      var gi = parseInt(cell.getAttribute('data-grid-index'), 10);
      var d = NS.GridUtil.decode(gi);
      self.callbacks.onStatusHint('网格坐标: Tab ' + d.tab + ' · Row ' + d.row + ' · Col ' + d.col + ' (GridIndex = ' + gi + ')');
    });

    // Inspector delegated interactions
    this.el.inspectorBody.addEventListener('click', function (ev) {
      var btn = ev.target.closest('[data-action]');
      if (!btn) return;
      var action = btn.getAttribute('data-action');
      var entry = self._getEntry(self.selectedId);
      if (!entry) return;

      if (action === 'select-collision') {
        var cid = parseInt(btn.getAttribute('data-id'), 10);
        self.selectEntry(cid, false);
      } else if (action === 'auto-relocate') {
        var rid = parseInt(btn.getAttribute('data-id'), 10) || entry.id;
        var targetSlot = self.store.findFirstEmptySlot(self.kind, self.activeTab, self.cols);
        if (targetSlot > 0) {
          self._setEntryGridIndex(rid, targetSlot);
          if (self.callbacks.onToast) {
            self.callbacks.onToast('已自动将 #' + rid + ' 移至空位 ' + NS.GridUtil.format(targetSlot), 'ok');
          }
        } else if (self.callbacks.onToast) {
          self.callbacks.onToast('当前分页已无空位，请切换分页或扩展至 17×8', 'warn');
        }
      } else if (action === 'unplace') {
        self._setEntryGridIndex(entry.id, 0);
      } else if (action === 'reset-entry') {
        var base = self._getBaselineEntry(entry.id);
        if (!base) return;
        self.store.mutate('reset-entry', function (st) {
          var col = self.kind === 'items' ? st.items : st.recipes;
          var cur = col.find(function (x) { return x.id === entry.id; });
          if (cur) {
            cur.gridIndex = base.gridIndex;
            if (self.kind === 'items') cur.buildIndex = base.buildIndex;
          }
        });
        if (base.gridIndex > 0) {
          self.activeTab = NS.GridUtil.decode(base.gridIndex).tab;
        }
        self.render();
      } else if (action === 'jump-tech') {
        var tid = parseInt(btn.getAttribute('data-tech-id'), 10);
        if (tid > 0 && self.callbacks.onJumpToTech) {
          self.callbacks.onJumpToTech(tid);
        }
      } else if (action === 'jump-recipe') {
        var recid = parseInt(btn.getAttribute('data-recipe-id'), 10);
        if (recid > 0 && self.callbacks.onJumpToRecipe) {
          self.callbacks.onJumpToRecipe(recid);
        }
      } else if (action === 'jump-item') {
        var itid = parseInt(btn.getAttribute('data-item-id'), 10);
        if (itid > 0 && self.callbacks.onJumpToItem) {
          self.callbacks.onJumpToItem(itid);
        }
      }
    });

    this.el.inspectorBody.addEventListener('change', function (ev) {
      var target = ev.target;
      var entry = self._getEntry(self.selectedId);
      if (!entry) return;

      if (target.type === 'number' && (!target.checkValidity() || !Number.isSafeInteger(target.valueAsNumber))) {
        self.callbacks.onToast?.('请输入范围内的整数', 'error');
        self._renderInspector();
        return;
      }
      if (target.matches('[data-field="raw-grid"]')) {
        var val = target.valueAsNumber;
        self._setEntryGridIndex(entry.id, val);
        if (val > 0) {
          var d = NS.GridUtil.decode(val);
          if (self.store.state.tabs.some(function (t) { return t.slot === d.tab; })) {
            self.activeTab = d.tab;
          }
          if (d.col > 14 && d.col <= 17) self.cols = 17;
        }
        self.render();
      } else if (target.matches('[data-field="tab"], [data-field="row"], [data-field="col"]')) {
        var tabVal = parseInt(self.el.inspectorBody.querySelector('[data-field="tab"]').value, 10) || 0;
        var rowVal = parseInt(self.el.inspectorBody.querySelector('[data-field="row"]').value, 10) || 0;
        var colVal = parseInt(self.el.inspectorBody.querySelector('[data-field="col"]').value, 10) || 0;
        var encoded = NS.GridUtil.encode(tabVal, rowVal, colVal);
        if (!encoded && !entry.gridIndex) return;
        self._setEntryGridIndex(entry.id, encoded);
        if (tabVal > 0) self.activeTab = tabVal;
        if (colVal > 14 && colVal <= 17) self.cols = 17;
        self.render();
      } else if (target.matches('[data-field="buildIndex"]') && self.kind === 'items') {
        var bi = target.valueAsNumber;
        if (bi !== entry.buildIndex) {
          self.store.mutate('item-build-index', function (st) {
            var cur = st.items.find(function (x) { return x.id === entry.id; });
            if (cur) cur.buildIndex = bi;
          });
        }
      }
    });
  };

  GridWorkspace.prototype._clearDragHighlights = function () {
    this.el.gridMatrix.querySelectorAll('.drag-over').forEach(function (c) { c.classList.remove('drag-over'); });
    this.el.tabStrip.querySelectorAll('.drag-over-tab').forEach(function (c) { c.classList.remove('drag-over-tab'); });
    this.el.sidebarList.classList.remove('drop-unplace-active');
  };

  GridWorkspace.prototype._setEntryGridIndex = function (id, newGridIndex) {
    var self = this;
    var cur = this._getEntry(id);
    if (!cur || cur.gridIndex === newGridIndex) return;
    this.store.mutate(this.kind + '-grid-move', function (st) {
      var col = self.kind === 'items' ? st.items : st.recipes;
      var found = col.find(function (x) { return x.id === id; });
      if (found) found.gridIndex = newGridIndex;
    });
  };

  GridWorkspace.prototype._moveEntryToTab = function (id, targetTab) {
    var entry = this._getEntry(id);
    if (!entry) return;
    var map = this.store.getGridIndexMap(this.kind);
    var decoded = NS.GridUtil.decode(entry.gridIndex);
    var desired = 0;
    if (decoded.row >= 1 && decoded.row <= 8 && decoded.col >= 1 && decoded.col <= this.cols) {
      var candidate = NS.GridUtil.encode(targetTab, decoded.row, decoded.col);
      if (!map.has(candidate)) desired = candidate;
    }
    if (desired === 0) {
      desired = this.store.findFirstEmptySlot(this.kind, targetTab, this.cols);
    }
    if (desired === 0) {
      if (this.callbacks.onToast) {
        this.callbacks.onToast('目标分页 #' + targetTab + ' 已满，无法自动落位', 'warn');
      }
      return;
    }
    this._setEntryGridIndex(id, desired);
    this.activeTab = targetTab;
    this.selectedId = id;
    this.render();
    if (this.callbacks.onToast) {
      this.callbacks.onToast('已将 #' + id + ' ' + entry.name + ' 移至分页 ' + targetTab + ' (' + desired + ')', 'ok');
    }
  };

  GridWorkspace.prototype.selectEntry = function (id, switchTabIfPlaced) {
    this.selectedId = id;
    var entry = this._getEntry(id);
    if (entry && switchTabIfPlaced && entry.gridIndex > 0) {
      var d = NS.GridUtil.decode(entry.gridIndex);
      if (this.store.state.tabs.some(function (t) { return t.slot === d.tab; })) {
        this.activeTab = d.tab;
      }
      if (d.col > 14 && d.col <= 17 && this.cols < 17) {
        this.cols = 17;
      }
    }
    this.render();
  };

  GridWorkspace.prototype.render = function () {
    if (!this.store.state) return;
    // Keep activeTab valid
    var tabs = this.store.state.tabs;
    if (!tabs.some(function (t) { return t.slot === this.activeTab; }, this)) {
      this.activeTab = tabs.length ? tabs[0].slot : 1;
    }
    // Sync dimension toggle buttons
    var self = this;
    this.container.querySelectorAll('.dim-btn').forEach(function (b) {
      b.classList.toggle('active', parseInt(b.getAttribute('data-cols'), 10) === self.cols);
    });

    this._renderModFilterOptions();
    this._renderFilterChips();
    this._renderTabs();
    this._renderSidebar();
    this._renderGrid();
    this._renderInspector();
  };

  GridWorkspace.prototype._renderModFilterOptions = function () {
    var mods = this.store.getAllModGuids();
    if (mods.indexOf(this.modFilter) === -1) this.modFilter = '__all__';
    var html = '<option value="__all__">全部来源模组 (' + mods.length + ')</option>';
    for (var i = 0; i < mods.length; i++) {
      var m = mods[i];
      var sel = this.modFilter === m ? ' selected' : '';
      html += '<option value="' + NS.escapeHtml(m) + '"' + sel + '>' + NS.escapeHtml(m) + '</option>';
    }
    this.el.modFilter.innerHTML = html;
  };

  GridWorkspace.prototype._renderFilterChips = function () {
    var list = this.store.getCollection(this.kind);
    var collisions = this.store.getCollisionSet(this.kind);
    var unplaced = 0, dirty = 0, modCount = 0, buildable = 0;
    for (var i = 0; i < list.length; i++) {
      if (!list[i].gridIndex || list[i].gridIndex <= 0) unplaced++;
      if (this._isDirty(list[i].id)) dirty++;
      if (!list[i].isVanilla && list[i].sourceModGuid !== 'unknown') modCount++;
      if (this.kind === 'items' && list[i].buildIndex > 0) buildable++;
    }

    var chips = [
      { key: 'all', label: '全部', count: list.length },
      { key: 'unplaced', label: '未排布', count: unplaced },
      { key: 'collision', label: '冲突', count: collisions.ids.size, warn: collisions.ids.size > 0 },
      { key: 'dirty', label: '已改', count: dirty },
      { key: 'mod', label: '仅模组', count: modCount }
    ];
    if (this.kind === 'items') {
      chips.push({ key: 'buildable', label: '建造栏', count: buildable });
    }

    var html = '';
    for (var j = 0; j < chips.length; j++) {
      var c = chips[j];
      var cls = 'filter-chip' + (this.filterMode === c.key ? ' active' : '') + (c.warn ? ' has-warn' : '');
      html += '<button class="' + cls + '" data-filter="' + c.key + '">' +
        c.label + ' <span class="mono">' + c.count + '</span></button>';
    }
    this.el.filterChips.innerHTML = html;
  };

  GridWorkspace.prototype._renderTabs = function () {
    var tabs = this.store.state.tabs;
    var collisions = this.store.getCollisionSet(this.kind);

    var collidingTabs = new Set();
    collisions.coords.forEach(function (gi) {
      collidingTabs.add(NS.GridUtil.decode(gi).tab);
    });

    var html = '';
    for (var i = 0; i < tabs.length; i++) {
      var t = tabs[i];
      var isAct = t.slot === this.activeTab;
      var hasCol = collidingTabs.has(t.slot);
      var isAdded = this.store.isTabAdded(t.slot);
      html += '<button class="grid-tab-btn' + (isAct ? ' active' : '') + '" data-tab-slot="' + t.slot + '" title="' + NS.escapeHtml(t.id + ' · ' + t.ownerModGuid) + '">' +
        '<span class="tab-slot-num mono">' + t.slot + '</span>' +
        '<span>' + NS.escapeHtml(t.title || t.id) + '</span>' +
        (isAdded ? '<span class="accent-amber mono" style="font-size:10px;">NEW</span>' : '') +
        (hasCol ? '<span class="tab-collision-dot" title="此分页存在 GridIndex 冲突"></span>' : '') +
      '</button>';
    }
    html += '<button class="grid-tab-btn btn-add-tab" data-action="add-tab">' + NS.uiText('+ 新建自定义页签') + '</button>';
    this.el.tabStrip.innerHTML = html;
  };

  GridWorkspace.prototype._matchesFilters = function (entry, collisions) {
    if (this.modFilter !== '__all__' && entry.sourceModGuid !== this.modFilter) return false;
    if (this.filterMode === 'unplaced' && entry.gridIndex > 0) return false;
    if (this.filterMode === 'collision' && !collisions.ids.has(entry.id)) return false;
    if (this.filterMode === 'dirty' && !this._isDirty(entry.id)) return false;
    if (this.filterMode === 'mod' && (entry.isVanilla || entry.sourceModGuid === 'unknown')) return false;
    if (this.filterMode === 'buildable' && !(entry.buildIndex > 0)) return false;
    if (this.searchQuery) {
      var q = this.searchQuery;
      var hit =
        String(entry.id).indexOf(q) !== -1 ||
        (entry.name && entry.name.toLowerCase().indexOf(q) !== -1) ||
        (entry.sourceModGuid && entry.sourceModGuid.toLowerCase().indexOf(q) !== -1) ||
        String(entry.gridIndex).indexOf(q) !== -1;
      if (!hit) return false;
    }
    return true;
  };

  GridWorkspace.prototype._renderSidebar = function () {
    var list = this.store.getCollection(this.kind);
    var collisions = this.store.getCollisionSet(this.kind);
    var filtered = [];
    for (var i = 0; i < list.length; i++) {
      if (this._matchesFilters(list[i], collisions)) {
        filtered.push(list[i]);
      }
    }

    // Sort: unplaced first if viewing all? Actually sort by id ascending for predictability, with unplaced visible via filter
    filtered.sort(function (a, b) { return a.id - b.id; });
    this.el.listCount.textContent = filtered.length + ' / ' + list.length;

    if (filtered.length === 0) {
      this.el.sidebarList.innerHTML = '<div class="inspector-empty">当前筛选条件下无匹配' + this._label() + '</div>';
      return;
    }

    var html = '';
    for (var j = 0; j < filtered.length; j++) {
      var e = filtered[j];
      var isSel = e.id === this.selectedId;
      var isCol = collisions.ids.has(e.id);
      var isDirty = this._isDirty(e.id);
      var modColor = NS.getModColor(e.sourceModGuid);
      var coordText = e.gridIndex > 0 ? NS.GridUtil.format(e.gridIndex) : '未排布';
      html +=
        '<div class="list-item' + (isSel ? ' selected' : '') + (isCol ? ' is-collision' : '') + (isDirty ? ' is-dirty' : '') + '" draggable="true" data-entry-id="' + e.id + '">' +
          '<div class="list-item-icon">' + this.atlas.renderIconHtml(e, { compact: true }) + '</div>' +
          '<div class="list-item-info">' +
            '<div class="list-item-name">' + NS.escapeHtml(e.name) + '</div>' +
            '<div class="list-item-meta mono">' +
              '<span class="mod-dot" style="background:' + modColor + ';"></span>' +
              '<span>#' + e.id + '</span>' +
              '<span>' + NS.escapeHtml(coordText) + '</span>' +
            '</div>' +
          '</div>' +
        '</div>';
    }
    this.el.sidebarList.innerHTML = html;
  };

  GridWorkspace.prototype._renderGrid = function () {
    var cols = this.cols;
    this.el.gridMatrix.className = 'grid-matrix cols-' + cols;

    // Column headers
    var colStyle = 'grid-template-columns: repeat(' + cols + ', var(--cell-size));';
    this.el.colHeaders.setAttribute('style', colStyle + (cols === 17 ? '--cell-size: clamp(39px, 3.4vw, 52px);' : '--cell-size: clamp(46px, 4.1vw, 60px);'));
    var chHtml = '';
    for (var c = 1; c <= cols; c++) {
      chHtml += '<div class="grid-axis-label">' + c + '</div>';
    }
    this.el.colHeaders.innerHTML = chHtml;

    var map = this.store.getGridIndexMap(this.kind);
    var collisions = this.store.getCollisionSet(this.kind);

    // Check if any entry on current tab sits outside visible columns (> cols)
    var hiddenOverflowCount = 0;
    var list = this.store.getCollection(this.kind);
    for (var k = 0; k < list.length; k++) {
      var gi0 = list[k].gridIndex;
      if (gi0 > 0) {
        var d0 = NS.GridUtil.decode(gi0);
        if (d0.tab === this.activeTab && d0.col > cols) hiddenOverflowCount++;
      }
    }
    this.el.overflowWarn.textContent = hiddenOverflowCount > 0
      ? ('⚠ 本页有 ' + hiddenOverflowCount + ' 项位于第 15-17 列，请切换至 17×8 查看')
      : '';

    var hasActiveFilter = !!(this.searchQuery || this.modFilter !== '__all__');
    var html = '';
    for (var r = 1; r <= 8; r++) {
      for (var c2 = 1; c2 <= cols; c2++) {
        var gi = NS.GridUtil.encode(this.activeTab, r, c2);
        var entries = map.get(gi);
        var coordAttr = 'R' + r + 'C' + c2;

        if (!entries || entries.length === 0) {
          html += '<div class="grid-cell empty" data-grid-index="' + gi + '" data-coord="' + coordAttr + '"></div>';
          continue;
        }

        // Display selected entry if inside cell, else first entry
        var primary = entries.find(function (x) { return x.id === this.selectedId; }, this) || entries[0];
        var isSel = entries.some(function (x) { return x.id === this.selectedId; }, this);
        var isCol = entries.length > 1;
        var isDirty = entries.some(function (x) { return this._isDirty(x.id); }, this);
        var dimmed = hasActiveFilter && !entries.some(function (x) { return this._matchesFilters(x, collisions); }, this);
        var modColor = NS.getModColor(primary.sourceModGuid);

        var tipLines = entries.map(function (x) {
          return '#' + x.id + ' ' + x.name + ' [' + x.sourceModGuid + ']';
        }).join('\n');

        html +=
          '<div class="grid-cell occupied' +
            (isSel ? ' selected' : '') +
            (isCol ? ' collision' : '') +
            (dimmed ? ' dimmed' : '') +
          '" draggable="true" data-grid-index="' + gi + '" data-coord="' + coordAttr + '" title="' + NS.escapeHtml(coordAttr + ' · ' + gi + '\n' + tipLines) + '">' +
            this.atlas.renderIconHtml(primary) +
            '<span class="cell-mod-dot" style="background:' + modColor + ';"></span>' +
            (isDirty ? '<span class="cell-dirty-mark" title="已修改"></span>' : '') +
            (this.kind === 'items' && primary.buildIndex > 0 ? '<span class="cell-build-badge">B:' + primary.buildIndex + '</span>' : '') +
            (isCol ? '<span class="cell-collision-badge">×' + entries.length + '</span>' : '') +
          '</div>';
      }
    }
    this.el.gridMatrix.innerHTML = html;
  };

  GridWorkspace.prototype._renderInspector = function () {
    var entry = this._getEntry(this.selectedId);
    if (!entry) {
      this.el.inspectorId.textContent = '—';
      this.el.inspectorBody.innerHTML =
        '<div class="inspector-empty">点击网格单元格或左侧列表中的任意' + this._label() + '以查看并编辑坐标与属性。</div>';
      return;
    }

    this.el.inspectorId.textContent = '#' + entry.id;
    var base = this._getBaselineEntry(entry.id);
    var isDirty = this._isDirty(entry.id);
    var decoded = NS.GridUtil.decode(entry.gridIndex);
    var modColor = NS.getModColor(entry.sourceModGuid);

    // Check collisions at this entry's GridIndex
    var map = this.store.getGridIndexMap(this.kind);
    var cellEntries = entry.gridIndex > 0 ? (map.get(entry.gridIndex) || []) : [];
    var hasCollision = cellEntries.length > 1;

    var html = '';

    // Collision Resolver Box
    if (hasCollision) {
      html += '<div class="collision-box">' +
        '<div class="section-title" style="color:#ff99a1;">' +
          '<span>⚠ 坐标冲突 (' + cellEntries.length + ' 项共享 ' + entry.gridIndex + ')</span>' +
        '</div>';
      for (var ci = 0; ci < cellEntries.length; ci++) {
        var ce = cellEntries[ci];
        html += '<div class="collision-item-row' + (ce.id === entry.id ? ' active' : '') + '" data-action="select-collision" data-id="' + ce.id + '">' +
          '<span style="overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">#' + ce.id + ' ' + NS.escapeHtml(ce.name) + '</span>' +
          '<button class="btn btn-sm btn-amber" data-action="auto-relocate" data-id="' + ce.id + '" title="移到本页第一个空位">移至空位</button>' +
        '</div>';
      }
      html += '</div>';
    }

    // Hero Header
    html +=
      '<div class="inspector-hero">' +
        '<div class="inspector-icon">' + this.atlas.renderIconHtml(entry) + '</div>' +
        '<div style="min-width:0;flex:1;">' +
          '<div class="inspector-title">' + NS.escapeHtml(entry.name) + '</div>' +
          '<div class="inspector-sub mono">' +
            '<span class="tag ' + (entry.isVanilla ? 'tag-vanilla' : 'tag-mod') + '">' +
              '<span class="mod-dot" style="background:' + modColor + ';"></span>' +
              NS.escapeHtml(entry.sourceModGuid) +
            '</span>' +
            (isDirty ? '<span class="tag tag-dirty">已修改</span>' : '') +
            (hasCollision ? '<span class="tag tag-danger">冲突</span>' : '') +
          '</div>' +
        '</div>' +
      '</div>';

    // GridIndex Coordinate Section
    var tabOpts = '<option value="0"' + (decoded.tab === 0 ? ' selected' : '') + '>0 · 未排布</option>';
    for (var ti = 0; ti < this.store.state.tabs.length; ti++) {
      var t = this.store.state.tabs[ti];
      tabOpts += '<option value="' + t.slot + '"' + (decoded.tab === t.slot ? ' selected' : '') + '>' +
        t.slot + ' · ' + NS.escapeHtml(t.title || t.id) + '</option>';
    }

    var rowOpts = '<option value="0">-</option>';
    for (var r = 1; r <= 8; r++) {
      rowOpts += '<option value="' + r + '"' + (decoded.row === r ? ' selected' : '') + '>R' + r + '</option>';
    }
    var colOpts = '<option value="0">-</option>';
    for (var c = 1; c <= 17; c++) {
      colOpts += '<option value="' + c + '"' + (decoded.col === c ? ' selected' : '') + '>C' + c + '</option>';
    }

    html +=
      '<div class="section-box">' +
        '<div class="section-title">' +
          '<span>GRIDINDEX 坐标排布</span>' +
          '<span class="mono" style="color:var(--text-secondary);">快照值: ' + (base ? base.gridIndex : '—') + '</span>' +
        '</div>' +
        '<div>' +
          '<label class="field-label">原始 GridIndex (Tab×1000 + Row×100 + Col)</label>' +
          '<input type="number" class="input mono" data-field="raw-grid" value="' + entry.gridIndex + '" min="0" max="99999">' +
        '</div>' +
        '<div class="coord-grid-3">' +
          '<div><label class="field-label">分页 (Tab)</label><select class="select" style="width:100%;" data-field="tab">' + tabOpts + '</select></div>' +
          '<div><label class="field-label">行 (Row)</label><select class="select mono" style="width:100%;" data-field="row">' + rowOpts + '</select></div>' +
          '<div><label class="field-label">列 (Col)</label><select class="select mono" style="width:100%;" data-field="col">' + colOpts + '</select></div>' +
        '</div>' +
        '<div class="action-row">' +
          '<button class="btn btn-sm" data-action="auto-relocate">自动找空位</button>' +
          '<button class="btn btn-sm btn-amber" data-action="unplace"' + (entry.gridIndex === 0 ? ' disabled' : '') + '>移除排布 (0)</button>' +
          '<button class="btn btn-sm btn-ghost" data-action="reset-entry"' + (!isDirty ? ' disabled' : '') + '>重置快照</button>' +
        '</div>' +
      '</div>';

    // Kind-specific metadata
    if (this.kind === 'recipes') {
      var typeName = RECIPE_TYPES[entry.type] || ('自定义类型 #' + entry.type);
      var secText = (entry.timeSpend / 60).toFixed(2).replace(/\.00$/, '') + 's';
      var preTech = entry.preTechId > 0 ? this.store.getTech(entry.preTechId) : null;

      html +=
        '<div class="section-box">' +
          '<div class="section-title"><span>配方元数据</span></div>' +
          '<div class="kv-list">' +
            '<div class="kv-row"><span class="kv-key">配方 ID</span><span class="kv-val mono">' + entry.id + '</span></div>' +
            '<div class="kv-row"><span class="kv-key">配方类型</span><span class="kv-val">' + NS.escapeHtml(typeName) + '</span></div>' +
            '<div class="kv-row"><span class="kv-key">制造耗时</span><span class="kv-val mono">' + entry.timeSpend + ' ticks (' + secText + ')</span></div>' +
            '<div class="kv-row"><span class="kv-key">前置科技</span><span class="kv-val">' +
              (entry.preTechId > 0
                ? '<button class="btn btn-sm btn-ghost mono" data-action="jump-tech" data-tech-id="' + entry.preTechId + '">#' + entry.preTechId + ' ' + NS.escapeHtml(preTech ? preTech.name : '未找到') + ' ↗</button>'
                : '<span style="color:var(--text-muted);">无 (初始解锁)</span>') +
            '</span></div>' +
            '<div class="kv-row"><span class="kv-key">图标索引</span><span class="kv-val mono">' + entry.iconIndex + '</span></div>' +
          '</div>' +
        '</div>';

      // Items -> Results flow
      html += '<div class="section-box"><div class="section-title"><span>原料 → 产物 (ITEMS → RESULTS)</span></div><div class="recipe-io">';
      if (!entry.items.length) {
        html += '<div class="io-chip"><span style="color:var(--text-muted);">无输入原料</span></div>';
      } else {
        for (var ii = 0; ii < entry.items.length; ii++) {
          var inId = entry.items[ii];
          var inCnt = entry.itemCounts[ii] != null ? entry.itemCounts[ii] : 1;
          var inItem = this.store.getItem(inId);
          html += '<div class="io-chip">' +
            '<span style="cursor:pointer;color:var(--text-primary);" data-action="jump-item" data-item-id="' + inId + '">#' + inId + ' ' + NS.escapeHtml(inItem ? inItem.name : '未知物品') + '</span>' +
            '<span class="mono accent-cyan">×' + inCnt + '</span>' +
          '</div>';
        }
      }
      html += '<div class="io-arrow mono">▼ PRODUCES ▼</div>';
      if (!entry.results.length) {
        html += '<div class="io-chip"><span style="color:var(--text-muted);">无产物</span></div>';
      } else {
        for (var oi = 0; oi < entry.results.length; oi++) {
          var outId = entry.results[oi];
          var outCnt = entry.resultCounts[oi] != null ? entry.resultCounts[oi] : 1;
          var outItem = this.store.getItem(outId);
          html += '<div class="io-chip">' +
            '<span style="cursor:pointer;color:var(--text-primary);" data-action="jump-item" data-item-id="' + outId + '">#' + outId + ' ' + NS.escapeHtml(outItem ? outItem.name : '未知物品') + '</span>' +
            '<span class="mono accent-amber">×' + outCnt + '</span>' +
          '</div>';
        }
      }
      html += '</div></div>';
    } else {
      // Item Metadata
      var itTypeName = ITEM_TYPES[entry.type] || ('类型 #' + entry.type);
      html +=
        '<div class="section-box">' +
          '<div class="section-title"><span>物品元数据 & 建造栏</span></div>' +
          '<div class="kv-list">' +
            '<div class="kv-row"><span class="kv-key">物品 ID</span><span class="kv-val mono">' + entry.id + '</span></div>' +
            '<div class="kv-row"><span class="kv-key">物品类型</span><span class="kv-val">' + NS.escapeHtml(itTypeName) + '</span></div>' +
            '<div class="kv-row"><span class="kv-key">图标索引</span><span class="kv-val mono">' + entry.iconIndex + '</span></div>' +
            '<div class="kv-row"><span class="kv-key">图标路径</span><span class="kv-val mono" style="font-size:10px;">' + NS.escapeHtml(entry.iconPath || '—') + '</span></div>' +
          '</div>' +
          '<div>' +
            '<label class="field-label">BuildIndex (建造栏索引，0 表示不可直接建造)</label>' +
            '<input type="number" class="input mono" data-field="buildIndex" value="' + entry.buildIndex + '" min="0" max="1599">' +
          '</div>' +
        '</div>';

      // Related recipes producing this item
      var related = this.store.state.recipes.filter(function (r) {
        return r.results.indexOf(entry.id) !== -1;
      });
      html += '<div class="section-box"><div class="section-title"><span>关联产出配方 (' + related.length + ')</span></div>';
      if (related.length === 0) {
        html += '<div style="font-size:11px;color:var(--text-muted);">无配方直接产出此物品（原矿或特殊物品）</div>';
      } else {
        html += '<div class="prereq-list">';
        for (var ri = 0; ri < related.length; ri++) {
          var rel = related[ri];
          html += '<div class="prereq-chip">' +
            '<span class="prereq-chip-link" data-action="jump-recipe" data-recipe-id="' + rel.id + '">#' + rel.id + ' ' + NS.escapeHtml(rel.name) + '</span>' +
            '<span class="mono" style="color:var(--text-secondary);">' + (rel.gridIndex || '未排布') + '</span>' +
          '</div>';
        }
        html += '</div>';
      }
      html += '</div>';
    }

    this.el.inspectorBody.innerHTML = html;
  };

  NS.GridWorkspace = GridWorkspace;
})(window);
