/* DSPCore Layout Editor — Central Reactive Store, Undo/Redo, Diff Engine & Tech Graph Validator */
(function (root) {
  'use strict';

  var NS = root.DSPLayoutEditor = root.DSPLayoutEditor || {};

  function deepClone(obj) {
    return JSON.parse(JSON.stringify(obj));
  }

  function decodeGridIndex(gridIndex) {
    var n = parseInt(gridIndex, 10) || 0;
    if (n <= 0) return { tab: 0, row: 0, col: 0 };
    var tab = Math.floor(n / 1000);
    var rem = n % 1000;
    var row = Math.floor(rem / 100);
    var col = rem % 100;
    return { tab: tab, row: row, col: col };
  }

  function encodeGridIndex(tab, row, col) {
    var t = parseInt(tab, 10) || 0;
    var r = parseInt(row, 10) || 0;
    var c = parseInt(col, 10) || 0;
    if (t <= 0 || r <= 0 || c <= 0) return 0;
    return t * 1000 + r * 100 + c;
  }

  function formatGridCoord(gridIndex) {
    if (!gridIndex || gridIndex <= 0) return '未排布 (0)';
    var g = decodeGridIndex(gridIndex);
    return 'T' + g.tab + ' · R' + g.row + 'C' + g.col + ' (' + gridIndex + ')';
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

  function uniqueIntArray(arr) {
    var out = [];
    var seen = new Set();
    for (var i = 0; i < (arr || []).length; i++) {
      var v = parseInt(arr[i], 10);
      if (!isNaN(v) && !seen.has(v)) {
        seen.add(v);
        out.push(v);
      }
    }
    return out;
  }

  function normalizeSnapshot(raw) {
    var snap = deepClone(raw || {});
    if (snap.format === 'dspcore-content' && snap.schemaVersion !== 1) throw new Error('不支持此内容文件版本');
    snap.schemaVersion = snap.schemaVersion || 1;
    snap.exportedAt = snap.exportedAt || new Date().toISOString();
    snap.gameVersion = snap.gameVersion || 'unknown';
    snap.iconSet = snap.iconSet || { gridCount: 32, iconSize: 80, atlasFile: 'layout-iconset.png', originBottomLeft: true };
    if (typeof snap.iconSet.originBottomLeft !== 'boolean') {
      snap.iconSet.originBottomLeft = true;
    }
    snap.tabs = Array.isArray(snap.tabs) ? snap.tabs : [];
    snap.tabs.forEach(function (tab) {
      tab.slot = Number(tab.slot);
      if (!Number.isSafeInteger(tab.slot) || tab.slot < 1) throw new Error('分页槽位编号无效');
    });
    // Ensure vanilla tabs 1 & 2 exist
    var hasTab1 = snap.tabs.some(function (t) { return t.slot === 1; });
    var hasTab2 = snap.tabs.some(function (t) { return t.slot === 2; });
    if (!hasTab1) snap.tabs.unshift({ slot: 1, id: 'vanilla:items', title: '物品', ownerModGuid: 'vanilla' });
    if (!hasTab2) snap.tabs.splice(1, 0, { slot: 2, id: 'vanilla:buildings', title: '建筑', ownerModGuid: 'vanilla' });
    snap.tabs.sort(function (a, b) { return a.slot - b.slot; });

    snap.items = (Array.isArray(snap.items) ? snap.items : []).map(function (it) {
      return {
        id: parseInt(it.id, 10) || 0,
        target: it.target,
        contentRow: snap.format === 'dspcore-content' ? (it.contentRow || it) : undefined,
        name: it.name != null ? String(it.name) : ('Item #' + it.id),
        gridIndex: parseInt(it.gridIndex, 10) || 0,
        type: parseInt(it.type, 10) || 0,
        buildIndex: parseInt(it.buildIndex, 10) || 0,
        iconIndex: parseInt(it.iconIndex, 10) || 0,
        iconPath: it.iconPath || '',
        modifiedBy: Array.isArray(it.modifiedBy) ? it.modifiedBy.map(String) : [],
        sourceModGuid: it.sourceModGuid || (it.isVanilla ? 'vanilla' : 'unknown'),
        isVanilla: typeof it.isVanilla === 'boolean' ? it.isVanilla : (it.sourceModGuid === 'vanilla')
      };
    });

    snap.recipes = (Array.isArray(snap.recipes) ? snap.recipes : []).map(function (r) {
      return {
        id: parseInt(r.id, 10) || 0,
        target: r.target,
        contentRow: snap.format === 'dspcore-content' ? (r.contentRow || r) : undefined,
        name: r.name != null ? String(r.name) : ('Recipe #' + r.id),
        gridIndex: parseInt(r.gridIndex, 10) || 0,
        type: parseInt(r.type, 10) || 0,
        timeSpend: parseInt(r.timeSpend, 10) || 60,
        items: Array.isArray(r.items) ? r.items.map(Number) : [],
        itemCounts: Array.isArray(r.itemCounts) ? r.itemCounts.map(Number) : [],
        results: Array.isArray(r.results) ? r.results.map(Number) : [],
        resultCounts: Array.isArray(r.resultCounts) ? r.resultCounts.map(Number) : [],
        preTechId: parseInt(r.preTechId, 10) || 0,
        iconIndex: parseInt(r.iconIndex, 10) || 0,
        iconPath: r.iconPath || '',
        modifiedBy: Array.isArray(r.modifiedBy) ? r.modifiedBy.map(String) : [],
        sourceModGuid: r.sourceModGuid || (r.isVanilla ? 'vanilla' : 'unknown'),
        isVanilla: typeof r.isVanilla === 'boolean' ? r.isVanilla : (r.sourceModGuid === 'vanilla')
      };
    });

    snap.techs = (Array.isArray(snap.techs) ? snap.techs : []).map(function (t) {
      return {
        id: parseInt(t.id, 10) || 0,
        target: t.target,
        contentRow: snap.format === 'dspcore-content' ? (t.contentRow || t) : undefined,
        name: t.name != null ? String(t.name) : ('Tech #' + t.id),
        page: typeof t.page === 'number' ? t.page : (t.id >= 2000 ? 1 : 0),
        x: typeof t.x === 'number' ? t.x : 0,
        y: typeof t.y === 'number' ? t.y : 0,
        isHidden: !!t.isHidden,
        preTechs: uniqueIntArray(t.preTechs),
        preTechsImplicit: uniqueIntArray(t.preTechsImplicit),
        unlockRecipes: uniqueIntArray(t.unlockRecipes),
        hashNeeded: parseInt(t.hashNeeded, 10) || 0,
        items: Array.isArray(t.items) ? t.items.map(Number) : [],
        itemPoints: Array.isArray(t.itemPoints) ? t.itemPoints.map(Number) : [],
        iconIndex: parseInt(t.iconIndex, 10) || 0,
        modifiedBy: Array.isArray(t.modifiedBy) ? t.modifiedBy.map(String) : [],
        sourceModGuid: t.sourceModGuid || (t.isVanilla ? 'vanilla' : 'unknown'),
        isVanilla: typeof t.isVanilla === 'boolean' ? t.isVanilla : (t.sourceModGuid === 'vanilla'),
        isNew: !!t.isNew
      };
    });

    snap.signals = Array.isArray(snap.signals) ? snap.signals : [];
    snap.signals.forEach(function (s) {
      s.sourceModGuid = s.sourceModGuid || (s.isVanilla ? 'vanilla' : 'unknown');
      s.modifiedBy = Array.isArray(s.modifiedBy) ? s.modifiedBy.map(String) : [];
    });
    return snap;
  }

  function Store() {
    this.baseline = null;
    this.state = null;
    this.metaLabel = 'DEMO SNAPSHOT';
    this.undoStack = [];
    this.redoStack = [];
    this.maxHistory = 80;
    this.listeners = [];
  }

  Store.prototype.subscribe = function (fn) {
    this.listeners.push(fn);
  };

  Store.prototype._emit = function (reason) {
    for (var i = 0; i < this.listeners.length; i++) {
      this.listeners[i](this, reason || 'change');
    }
  };

  Store.prototype.loadSnapshot = function (rawSnapshot, label) {
    var normalized = normalizeSnapshot(rawSnapshot);
    this.baseline = deepClone(normalized);
    this.state = deepClone(normalized);
    this.metaLabel = label || ('v' + normalized.schemaVersion + ' · ' + normalized.gameVersion);
    this.undoStack = [];
    this.redoStack = [];
    this._emit('load');
  };

  Store.prototype._pushUndo = function () {
    this.undoStack.push(deepClone(this.state));
    if (this.undoStack.length > this.maxHistory) {
      this.undoStack.shift();
    }
    this.redoStack = [];
  };

  Store.prototype.canUndo = function () { return this.undoStack.length > 0; };
  Store.prototype.canRedo = function () { return this.redoStack.length > 0; };

  Store.prototype.undo = function () {
    if (!this.canUndo()) return false;
    this.redoStack.push(deepClone(this.state));
    this.state = this.undoStack.pop();
    this._emit('undo');
    return true;
  };

  Store.prototype.redo = function () {
    if (!this.canRedo()) return false;
    this.undoStack.push(deepClone(this.state));
    this.state = this.redoStack.pop();
    this._emit('redo');
    return true;
  };

  Store.prototype.mutate = function (reason, fn) {
    this._pushUndo();
    var res = fn(this.state);
    this._emit(reason || 'mutate');
    return res;
  };

  // Lookups
  Store.prototype.getItem = function (id) {
    return this.state.items.find(function (x) { return x.id === id; }) || null;
  };
  Store.prototype.getBaselineItem = function (id) {
    return this.baseline.items.find(function (x) { return x.id === id; }) || null;
  };
  Store.prototype.getRecipe = function (id) {
    return this.state.recipes.find(function (x) { return x.id === id; }) || null;
  };
  Store.prototype.getBaselineRecipe = function (id) {
    return this.baseline.recipes.find(function (x) { return x.id === id; }) || null;
  };
  Store.prototype.getTech = function (id) {
    return this.state.techs.find(function (x) { return x.id === id; }) || null;
  };
  Store.prototype.getBaselineTech = function (id) {
    return this.baseline.techs.find(function (x) { return x.id === id; }) || null;
  };

  Store.prototype.getAllModGuids = function () {
    var set = new Set();
    var add = function (list) {
      for (var i = 0; i < list.length; i++) {
        if (list[i].sourceModGuid) set.add(list[i].sourceModGuid);
      }
    };
    add(this.state.items);
    add(this.state.recipes);
    add(this.state.techs);
    add(this.state.signals);
    this.state.tabs.forEach(function (t) { if (t.ownerModGuid) set.add(t.ownerModGuid); });
    return Array.from(set).sort(function (a, b) {
      if (a === 'vanilla') return -1;
      if (b === 'vanilla') return 1;
      return a.localeCompare(b);
    });
  };

  // Grid helpers
  Store.prototype.getCollection = function (kind) {
    return kind === 'items' ? this.state.items : this.state.recipes;
  };

  Store.prototype.getBaselineCollection = function (kind) {
    return kind === 'items' ? this.baseline.items : this.baseline.recipes;
  };

  Store.prototype.getGridIndexMap = function (kind) {
    var list = this.getCollection(kind);
    var map = new Map();
    for (var i = 0; i < list.length; i++) {
      var g = list[i].gridIndex;
      if (g > 0) {
        if (!map.has(g)) map.set(g, []);
        map.get(g).push(list[i]);
      }
    }
    return map;
  };

  Store.prototype.getCollisionSet = function (kind) {
    var map = this.getGridIndexMap(kind);
    var collidingIds = new Set();
    var collidingCoords = new Set();
    map.forEach(function (entries, coord) {
      if (entries.length > 1) {
        collidingCoords.add(coord);
        for (var i = 0; i < entries.length; i++) collidingIds.add(entries[i].id);
      }
    });
    return { ids: collidingIds, coords: collidingCoords, map: map };
  };

  Store.prototype.findFirstEmptySlot = function (kind, tabSlot, cols) {
    var maxCols = cols || 14;
    var map = this.getGridIndexMap(kind);
    for (var r = 1; r <= 8; r++) {
      for (var c = 1; c <= maxCols; c++) {
        var gi = encodeGridIndex(tabSlot, r, c);
        if (!map.has(gi)) return gi;
      }
    }
    return 0;
  };

  // Dirty checks
  Store.prototype.isItemDirty = function (id) {
    var cur = this.getItem(id);
    var base = this.getBaselineItem(id);
    if (!cur || !base) return !!cur;
    return cur.gridIndex !== base.gridIndex || cur.buildIndex !== base.buildIndex;
  };

  Store.prototype.isRecipeDirty = function (id) {
    var cur = this.getRecipe(id);
    var base = this.getBaselineRecipe(id);
    if (!cur || !base) return !!cur;
    return cur.gridIndex !== base.gridIndex;
  };

  Store.prototype.isTechDirty = function (id) {
    var cur = this.getTech(id);
    var base = this.getBaselineTech(id);
    if (!cur) return false;
    if (!base) return true; // Newly created tech
    return (
      cur.x !== base.x ||
      cur.y !== base.y ||
      cur.page !== base.page ||
      cur.isHidden !== base.isHidden ||
      cur.name !== base.name ||
      cur.hashNeeded !== base.hashNeeded ||
      !arraysEqual(cur.preTechs, base.preTechs) ||
      !arraysEqual(cur.preTechsImplicit, base.preTechsImplicit) ||
      !arraysEqual(cur.unlockRecipes, base.unlockRecipes)
    );
  };

  Store.prototype.isTabAdded = function (slot) {
    return !this.baseline.tabs.some(function (t) { return t.slot === slot; });
  };

  Store.prototype.computeDiffs = function () {
    var addedTabs = [];
    var modifiedItems = [];
    var modifiedRecipes = [];
    var modifiedTechs = [];

    for (var ti = 0; ti < this.state.tabs.length; ti++) {
      var tab = this.state.tabs[ti];
      if (this.isTabAdded(tab.slot)) {
        addedTabs.push(deepClone(tab));
      }
    }

    for (var ii = 0; ii < this.state.items.length; ii++) {
      var it = this.state.items[ii];
      var baseIt = this.getBaselineItem(it.id);
      if (this.isItemDirty(it.id)) {
        var changes = [];
        if (!baseIt || it.gridIndex !== baseIt.gridIndex) {
          changes.push({ field: 'gridIndex', from: baseIt ? baseIt.gridIndex : null, to: it.gridIndex });
        }
        if (!baseIt || it.buildIndex !== baseIt.buildIndex) {
          changes.push({ field: 'buildIndex', from: baseIt ? baseIt.buildIndex : null, to: it.buildIndex });
        }
        modifiedItems.push({ current: deepClone(it), baseline: deepClone(baseIt), changes: changes });
      }
    }

    for (var ri = 0; ri < this.state.recipes.length; ri++) {
      var rec = this.state.recipes[ri];
      var baseRec = this.getBaselineRecipe(rec.id);
      if (this.isRecipeDirty(rec.id)) {
        modifiedRecipes.push({
          current: deepClone(rec),
          baseline: deepClone(baseRec),
          changes: [{ field: 'gridIndex', from: baseRec ? baseRec.gridIndex : null, to: rec.gridIndex }]
        });
      }
    }

    for (var ki = 0; ki < this.state.techs.length; ki++) {
      var tech = this.state.techs[ki];
      var baseTech = this.getBaselineTech(tech.id);
      if (this.isTechDirty(tech.id)) {
        var tChanges = [];
        if (!baseTech) {
          tChanges.push({ field: 'created', from: null, to: '新建科技节点' });
        } else {
          if (tech.x !== baseTech.x || tech.y !== baseTech.y) {
            tChanges.push({ field: 'position', from: '(' + baseTech.x + ', ' + baseTech.y + ')', to: '(' + tech.x + ', ' + tech.y + ')' });
          }
          if (tech.page !== baseTech.page) {
            tChanges.push({ field: 'page', from: baseTech.page, to: tech.page });
          }
          if (tech.isHidden !== baseTech.isHidden) {
            tChanges.push({ field: 'isHidden', from: baseTech.isHidden, to: tech.isHidden });
          }
          if (!arraysEqual(tech.preTechs, baseTech.preTechs)) {
            tChanges.push({ field: 'preTechs', from: '[' + baseTech.preTechs.join(', ') + ']', to: '[' + tech.preTechs.join(', ') + ']' });
          }
          if (!arraysEqual(tech.preTechsImplicit, baseTech.preTechsImplicit)) {
            tChanges.push({ field: 'preTechsImplicit', from: '[' + baseTech.preTechsImplicit.join(', ') + ']', to: '[' + tech.preTechsImplicit.join(', ') + ']' });
          }
          if (!arraysEqual(tech.unlockRecipes, baseTech.unlockRecipes)) {
            tChanges.push({ field: 'unlockRecipes', from: '[' + baseTech.unlockRecipes.join(', ') + ']', to: '[' + tech.unlockRecipes.join(', ') + ']' });
          }
          if (tech.name !== baseTech.name) {
            tChanges.push({ field: 'name', from: baseTech.name, to: tech.name });
          }
          if (tech.hashNeeded !== baseTech.hashNeeded) {
            tChanges.push({ field: 'hashNeeded', from: baseTech.hashNeeded, to: tech.hashNeeded });
          }
        }
        modifiedTechs.push({
          current: deepClone(tech),
          baseline: deepClone(baseTech),
          isNew: !baseTech,
          changes: tChanges
        });
      }
    }

    return {
      addedTabs: addedTabs,
      items: modifiedItems,
      recipes: modifiedRecipes,
      techs: modifiedTechs,
      totalCount: addedTabs.length + modifiedItems.length + modifiedRecipes.length + modifiedTechs.length
    };
  };

  // Tech Graph Validator
  Store.prototype.validateTechGraph = function () {
    var techs = this.state.techs;
    var byId = new Map();
    for (var i = 0; i < techs.length; i++) {
      byId.set(techs[i].id, techs[i]);
    }

    var cycles = [];
    var cycleNodeIds = new Set();
    var cycleEdgeKeys = new Set();
    var broken = [];
    var brokenNodeIds = new Set();
    var overlaps = [];
    var overlapNodeIds = new Set();
    var modifiedVanilla = [];

    // 1. Broken prerequisites & build adjacency (parent -> child)
    var childrenMap = new Map();
    for (var i2 = 0; i2 < techs.length; i2++) {
      var t = techs[i2];
      var checkList = function (arr, isImplicit) {
        for (var j = 0; j < arr.length; j++) {
          var preId = arr[j];
          if (!byId.has(preId)) {
            broken.push({
              techId: t.id,
              techName: t.name,
              page: t.page,
              missingId: preId,
              isImplicit: isImplicit
            });
            brokenNodeIds.add(t.id);
          } else {
            if (!childrenMap.has(preId)) childrenMap.set(preId, []);
            childrenMap.get(preId).push(t.id);
          }
        }
      };
      checkList(t.preTechs, false);
      checkList(t.preTechsImplicit, true);

      if (t.isVanilla && this.isTechDirty(t.id)) {
        modifiedVanilla.push({ techId: t.id, techName: t.name, page: t.page });
      }
    }

    // 2. Cycle detection via DFS 3-color (0=unvisited, 1=visiting, 2=done)
    var color = new Map();
    var stack = [];
    var seenCycleSignatures = new Set();

    function dfs(nodeId) {
      color.set(nodeId, 1);
      stack.push(nodeId);
      var nexts = childrenMap.get(nodeId) || [];
      for (var k = 0; k < nexts.length; k++) {
        var nxt = nexts[k];
        var c = color.get(nxt) || 0;
        if (c === 1) {
          var idx = stack.indexOf(nxt);
          var loop = stack.slice(idx);
          loop.push(nxt);
          var sig = loop.slice(0, -1).slice().sort(function (a, b) { return a - b; }).join('-');
          if (!seenCycleSignatures.has(sig)) {
            seenCycleSignatures.add(sig);
            cycles.push({
              path: loop,
              page: byId.get(nxt) ? byId.get(nxt).page : 0
            });
          }
          for (var m = 0; m < loop.length - 1; m++) {
            cycleNodeIds.add(loop[m]);
            cycleEdgeKeys.add(loop[m] + '->' + loop[m + 1]);
          }
        } else if (c === 0) {
          dfs(nxt);
        }
      }
      stack.pop();
      color.set(nodeId, 2);
    }

    for (var i3 = 0; i3 < techs.length; i3++) {
      if ((color.get(techs[i3].id) || 0) === 0) {
        dfs(techs[i3].id);
      }
    }

    // 3. Coordinate overlaps on same page
    for (var a = 0; a < techs.length; a++) {
      for (var b = a + 1; b < techs.length; b++) {
        var ta = techs[a];
        var tb = techs[b];
        if (ta.page !== tb.page) continue;
        if (Math.abs(ta.x - tb.x) < 2.6 && Math.abs(ta.y - tb.y) < 1.7) {
          overlaps.push({
            aId: ta.id,
            aName: ta.name,
            bId: tb.id,
            bName: tb.name,
            page: ta.page,
            x: ta.x,
            y: ta.y
          });
          overlapNodeIds.add(ta.id);
          overlapNodeIds.add(tb.id);
        }
      }
    }

    return {
      cycles: cycles,
      cycleNodeIds: cycleNodeIds,
      cycleEdgeKeys: cycleEdgeKeys,
      overlaps: overlaps,
      overlapNodeIds: overlapNodeIds,
      broken: broken,
      brokenNodeIds: brokenNodeIds,
      modifiedVanilla: modifiedVanilla
    };
  };

  NS.Store = Store;
  NS.GridUtil = {
    decode: decodeGridIndex,
    encode: encodeGridIndex,
    format: formatGridCoord
  };
  NS.uniqueIntArray = uniqueIntArray;
})(window);
