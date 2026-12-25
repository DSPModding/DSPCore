/* DSPCore Layout Editor — Application Entry Controller */
(function (root) {
  'use strict';

  var NS = root.DSPLayoutEditor = root.DSPLayoutEditor || {};

  function showToast(message, level) {
    var host = document.getElementById('toastHost');
    if (!host) return;
    var el = document.createElement('div');
    el.className = 'toast ' + (level || '');
    el.textContent = message;
    host.appendChild(el);
    setTimeout(function () {
      if (el.parentNode) el.parentNode.removeChild(el);
    }, 3200);
  }

  function setStatusHint(text) {
    var el = document.getElementById('statusHint');
    if (el) el.textContent = text;
  }

  function boot() {
    var store = new NS.Store();
    var atlas = new NS.IconAtlas();
    var exporter = new NS.Exporter(store, showToast);

    var activeWorkspace = 'recipes';
    var demoConflictsOn = false;

    var workspaces = {};

    function switchWorkspace(name) {
      activeWorkspace = name;
      document.querySelectorAll('.nav-tab').forEach(function (btn) {
        var isMatch = btn.getAttribute('data-workspace') === name;
        btn.classList.toggle('active', isMatch);
        btn.setAttribute('aria-selected', isMatch ? 'true' : 'false');
      });
      document.querySelectorAll('.workspace-pane').forEach(function (pane) {
        pane.classList.toggle('active', pane.getAttribute('data-workspace') === name);
      });

      refreshUI();
      if (name === 'techs' && workspaces.techs && !workspaces.techs.hasAutoFitted) {
        requestAnimationFrame(function () {
          workspaces.techs.fitView();
        });
      }
    }

    // Add Tab Modal Controller
    var modalAddTab = document.getElementById('modalAddTab');
    var inputTabSlot = document.getElementById('newTabSlot');
    var inputTabId = document.getElementById('newTabId');
    var inputTabTitle = document.getElementById('newTabTitle');
    var inputTabOwner = document.getElementById('newTabOwner');
    var inputTabIcon = document.getElementById('newTabIcon');
    var elTabErr = document.getElementById('newTabError');

    function openAddTabModal() {
      var used = new Set(store.state.tabs.map(function (t) { return t.slot; }));
      var nextSlot = 3;
      while (used.has(nextSlot)) nextSlot++;
      inputTabSlot.value = String(nextSlot);
      inputTabId.value = '';
      inputTabTitle.value = '';
      var firstMod = store.getAllModGuids().find(function (m) { return m !== 'vanilla' && m !== 'unknown'; }) || 'com.example.mod';
      inputTabOwner.value = firstMod;
      inputTabIcon.value = '';
      elTabErr.classList.add('hidden');
      modalAddTab.classList.remove('hidden');
      inputTabTitle.focus();
    }

    document.getElementById('btnConfirmAddTab').addEventListener('click', function () {
      var slot = parseInt(inputTabSlot.value, 10);
      var title = inputTabTitle.value.trim();
      var owner = inputTabOwner.value.trim() || 'com.example.mod';
      var rawKey = inputTabId.value.trim() || ('tab-' + slot);
      var fullId = rawKey.indexOf(':') !== -1 ? rawKey : (owner + ':' + rawKey);
      var iconPath = inputTabIcon.value.trim();

      if (isNaN(slot) || slot < 3 || slot > 15) {
        elTabErr.textContent = '槽位编号必须在 3 到 15 之间（1、2 为原版保留分页）';
        elTabErr.classList.remove('hidden');
        return;
      }
      if (owner.includes(':') || !fullId.startsWith(owner + ':') || !fullId.slice(owner.length + 1).trim() || fullId.slice(owner.length + 1).includes(':')) {
        elTabErr.textContent = '新分页使用本地 ID，已限定的 ID 必须与所属模组一致';
        elTabErr.classList.remove('hidden');
        return;
      }
      if (store.state.tabs.some(function (t) { return t.slot === slot; })) {
        elTabErr.textContent = '槽位 #' + slot + ' 已被占用，请选择其他槽位编号';
        elTabErr.classList.remove('hidden');
        return;
      }
      if (store.state.tabs.some(function (t) { return t.id === fullId; })) {
        elTabErr.textContent = '分页 ID 已被占用，请更换 ID';
        elTabErr.classList.remove('hidden');
        return;
      }
      if (!title) {
        elTabErr.textContent = '请输入分页显示标题或翻译 Key';
        elTabErr.classList.remove('hidden');
        return;
      }

      workspaces.recipes.activeTab = slot;
      workspaces.items.activeTab = slot;
      store.mutate('add-tab', function (st) {
        st.tabs.push({
          slot: slot,
          id: fullId,
          title: title,
          ownerModGuid: owner,
          iconPath: iconPath
        });
        st.tabs.sort(function (a, b) { return a.slot - b.slot; });
      });

      modalAddTab.classList.add('hidden');
      showToast('已创建自定义分页 #' + slot + ' (' + title + ')', 'ok');
    });

    // Shared callbacks for cross-workspace navigation
    var commonCallbacks = {
      onOpenAddTab: openAddTabModal,
      onToast: showToast,
      onStatusHint: setStatusHint,
      onJumpToTech: function (techId) {
        switchWorkspace('techs');
        requestAnimationFrame(function () {
          workspaces.techs.focusTech(techId);
        });
      },
      onJumpToRecipe: function (recipeId) {
        switchWorkspace('recipes');
        workspaces.recipes.selectEntry(recipeId, true);
      },
      onJumpToItem: function (itemId) {
        switchWorkspace('items');
        workspaces.items.selectEntry(itemId, true);
      }
    };

    workspaces.recipes = new NS.GridWorkspace({
      kind: 'recipes',
      container: document.getElementById('ws-recipes'),
      store: store,
      atlas: atlas,
      callbacks: commonCallbacks
    });

    workspaces.items = new NS.GridWorkspace({
      kind: 'items',
      container: document.getElementById('ws-items'),
      store: store,
      atlas: atlas,
      callbacks: commonCallbacks
    });

    workspaces.techs = new NS.TechWorkspace({
      container: document.getElementById('ws-techs'),
      store: store,
      atlas: atlas,
      callbacks: commonCallbacks
    });

    workspaces.designer = new NS.Designer(document.getElementById('ws-designer'), showToast, refreshUI);
    workspaces.projects = new NS.Projects(document.getElementById('ws-projects'), store, showToast);
    workspaces.signals = new NS.SignalWorkspace({
      container: document.getElementById('ws-signals'),
      store: store,
      atlas: atlas
    });

    NS.localizeShell(document);

    // Sync topbar telemetry & active workspace on any store change
    function refreshUI() {
      var st = store.state;
      if (!st) return;

      document.getElementById('snapshotMeta').textContent = store.metaLabel;
      document.getElementById('badgeRecipes').textContent = String(st.recipes.length);
      document.getElementById('badgeItems').textContent = String(st.items.length);
      document.getElementById('badgeTechs').textContent = String(st.techs.length);
      document.getElementById('badgeSignals').textContent = String((st.signals || []).length);

      var ui = activeWorkspace === 'designer' ? workspaces.designer : null;
      document.getElementById('btnUndo').disabled = ui ? !ui.state.undo.length : !store.canUndo();
      document.getElementById('btnRedo').disabled = ui ? !ui.state.redo.length : !store.canRedo();

      var diffs = ui ? {totalCount:ui.changedCount()} : store.computeDiffs();
      if (ui) document.getElementById('snapshotMeta').textContent = ui.panel.owner + ' / ' + ui.panel.id;
      var dirtyEl = document.getElementById('dirtyCounter');
      dirtyEl.textContent = String(diffs.totalCount);
      dirtyEl.classList.toggle('has-dirty', diffs.totalCount > 0);
      document.getElementById('statusDirty').textContent = document.documentElement.lang === 'en' ? 'Changes ' + diffs.totalCount : '已修改 ' + diffs.totalCount + ' 项';

      if (workspaces[activeWorkspace] && workspaces[activeWorkspace].render) {
        workspaces[activeWorkspace].render();
      }
    }

    function refreshAtlasStatus() {
      var dot = document.getElementById('atlasStatusDot');
      var flipBtn = document.getElementById('btnFlipAtlasY');
      var statusEl = document.getElementById('statusAtlas');
      if (atlas.isLoaded()) {
        dot.className = 'status-dot on';
        flipBtn.style.display = 'inline-flex';
        flipBtn.textContent = NS.uiText('Y翻转: ' + (atlas.originBottomLeft ? '开' : '关'));
        statusEl.textContent =
          'ATLAS: ' + atlas.fileName + ' (' + atlas.image.width + '×' + atlas.image.height +
          ' · ' + atlas.gridCount + '×' + atlas.gridCount + ' · ' + atlas.iconSize + 'px)';
      } else {
        dot.className = 'status-dot off';
        flipBtn.style.display = 'none';
        statusEl.textContent = NS.uiText('ATLAS: 未载入 (使用 ID/名称徽章)');
      }
      if (workspaces[activeWorkspace] && workspaces[activeWorkspace].render) {
        workspaces[activeWorkspace].render();
      }
    }

    store.subscribe(function (s, reason) {
      if (reason === 'load') {
        atlas.configureFromSnapshot(s.state.iconSet);
        workspaces.recipes.selectedId = null;
        workspaces.items.selectedId = null;
        workspaces.techs.selectedIds.clear();
        workspaces.techs.selectedEdge = null;
        workspaces.techs.hasAutoFitted = false;
      }
      refreshUI();
      if (reason === 'load' && activeWorkspace === 'techs') {
        requestAnimationFrame(function () { workspaces.techs.fitView(); });
      }
    });

    atlas.subscribe(refreshAtlasStatus);

    // Topbar Nav
    document.querySelectorAll('.nav-tab').forEach(function (btn) {
      btn.addEventListener('click', function () {
        switchWorkspace(btn.getAttribute('data-workspace'));
      });
    });

    // Undo / Redo buttons
    document.getElementById('btnUndo').addEventListener('click', function () {
      if (activeWorkspace === 'designer') return workspaces.designer.step(false);
      if (store.undo()) showToast('已撤销上一步操作');
    });
    document.getElementById('btnRedo').addEventListener('click', function () {
      if (activeWorkspace === 'designer') return workspaces.designer.step(true);
      if (store.redo()) showToast('已重做操作');
    });

    // Snapshot & Atlas file loading
    var inputSnapshot = document.getElementById('inputSnapshotFile');
    var inputAtlas = document.getElementById('inputAtlasFile');

    function handleSnapshotFile(file) {
      var reader = new FileReader();
      reader.onload = function (ev) {
        try {
          var parsed = JSON.parse(ev.target.result);
          if (parsed && parsed.format === 'dspcore-ui-v1') {
            workspaces.designer.load(parsed);
            switchWorkspace('designer');
            return;
          }
          if (parsed && parsed.format === 'dspcore-content') {
            for (const type of ['items', 'recipes', 'techs']) if (!(type in parsed)) parsed[type] = [];
          }
          if (!parsed || parsed.format === 'dspcore-layout-overrides' || !Array.isArray(parsed.items) ||
              !Array.isArray(parsed.recipes) || !Array.isArray(parsed.techs)) {
            throw new Error('请选择包含物品、配方和科技的完整快照');
          }
          store.loadSnapshot(parsed, file.name + ' · v' + (parsed.schemaVersion || 1) + ' · ' + (parsed.gameVersion || 'DSP'));
          demoConflictsOn = false;
          updateDemoConflictBtn();
          showToast(
            '已载入快照: ' + parsed.items.length + ' 物品 · ' + parsed.recipes.length + ' 配方 · ' + parsed.techs.length + ' 科技',
            'ok'
          );
        } catch (err) {
          showToast('解析快照 JSON 失败: ' + err.message, 'error');
        }
      };
      reader.readAsText(file, 'utf-8');
    }

    function handleAtlasFile(file) {
      atlas.loadFile(file).then(function () {
        showToast('已载入图标图集: ' + file.name + ' (' + atlas.gridCount + '×' + atlas.gridCount + ')', 'ok');
      }, function (err) {
        showToast(err.message, 'error');
      });
    }

    document.getElementById('btnLoadSnapshot').addEventListener('click', function () {
      inputSnapshot.value = '';
      inputSnapshot.click();
    });
    document.getElementById('btnLoadAtlas').addEventListener('click', function () {
      inputAtlas.value = '';
      inputAtlas.click();
    });

    inputSnapshot.addEventListener('change', function () {
      if (inputSnapshot.files && inputSnapshot.files[0]) {
        handleSnapshotFile(inputSnapshot.files[0]);
      }
    });
    inputAtlas.addEventListener('change', function () {
      if (inputAtlas.files && inputAtlas.files[0]) {
        handleAtlasFile(inputAtlas.files[0]);
      }
    });

    document.getElementById('btnFlipAtlasY').addEventListener('click', function () {
      atlas.setOriginBottomLeft(!atlas.originBottomLeft);
      showToast('图集 Y 轴原点切换为: ' + (atlas.originBottomLeft ? '左下角 (Unity 默认)' : '左上角 (标准 PNG)'));
    });

    // Demo Conflict Toggle & Reset
    var btnDemoConflict = document.getElementById('btnDemoConflict');
    function updateDemoConflictBtn() {
      btnDemoConflict.textContent = NS.uiText('演示冲突: ' + (demoConflictsOn ? '开' : '关'));
      btnDemoConflict.classList.toggle('is-active', demoConflictsOn);
    }

    btnDemoConflict.addEventListener('click', function () {
      demoConflictsOn = !demoConflictsOn;
      updateDemoConflictBtn();
      store.loadSnapshot(
        NS.DemoData.build(demoConflictsOn),
        demoConflictsOn ? 'DEMO SNAPSHOT (含冲突示例) · v1' : 'DEMO SNAPSHOT · v1'
      );
      showToast(
        demoConflictsOn
          ? '已开启演示冲突：配方/物品 GridIndex 碰撞、科技循环依赖、坐标重叠与断链前置'
          : '已关闭演示冲突，恢复干净演示数据',
        demoConflictsOn ? 'warn' : 'ok'
      );
    });

    document.getElementById('btnResetDemo').addEventListener('click', function () {
      demoConflictsOn = false;
      updateDemoConflictBtn();
      store.loadSnapshot(NS.DemoData.build(false), 'DEMO SNAPSHOT · v1');
      showToast('已重置内置演示数据', 'ok');
    });

    // Export Modal
    document.getElementById('btnOpenExport').addEventListener('click', function () {
      if (activeWorkspace === 'designer') return workspaces.designer.export(false);
      exporter.open();
    });

    // Modal close buttons & backdrop clicks
    document.querySelectorAll('[data-close-modal]').forEach(function (btn) {
      btn.addEventListener('click', function () {
        var id = btn.getAttribute('data-close-modal');
        var m = document.getElementById(id);
        if (m) m.classList.add('hidden');
      });
    });

    document.querySelectorAll('.modal-backdrop').forEach(function (backdrop) {
      backdrop.addEventListener('mousedown', function (ev) {
        if (ev.target === backdrop) backdrop.classList.add('hidden');
      });
    });

    // Global File Drag-and-Drop Overlay (JSON + PNG simultaneously!)
    var dropOverlay = document.getElementById('dropOverlay');
    var dragDepth = 0;

    function isFileDrag(ev) {
      if (!ev.dataTransfer || !ev.dataTransfer.types) return false;
      for (var i = 0; i < ev.dataTransfer.types.length; i++) {
        if (ev.dataTransfer.types[i] === 'Files') return true;
      }
      return false;
    }

    window.addEventListener('dragenter', function (ev) {
      if (!isFileDrag(ev)) return;
      ev.preventDefault();
      dragDepth++;
      dropOverlay.classList.remove('hidden');
    });

    window.addEventListener('dragover', function (ev) {
      if (!isFileDrag(ev)) return;
      ev.preventDefault();
      ev.dataTransfer.dropEffect = 'copy';
    });

    window.addEventListener('dragleave', function (ev) {
      if (!isFileDrag(ev)) return;
      dragDepth = Math.max(0, dragDepth - 1);
      if (dragDepth === 0) dropOverlay.classList.add('hidden');
    });

    window.addEventListener('drop', function (ev) {
      if (!isFileDrag(ev)) return;
      ev.preventDefault();
      dragDepth = 0;
      dropOverlay.classList.add('hidden');

      var files = ev.dataTransfer.files;
      if (!files || !files.length) return;

      var jsonFiles = [];
      var imgFile = null;
      for (var i = 0; i < files.length; i++) {
        var f = files[i];
        var lower = (f.name || '').toLowerCase();
        if (lower.endsWith('.json') || f.type === 'application/json') {
          jsonFiles.push(f);
        } else if (lower.endsWith('.png') || (f.type && f.type.indexOf('image/') === 0)) {
          imgFile = f;
        }
      }

      jsonFiles.forEach(handleSnapshotFile);
      if (imgFile) handleAtlasFile(imgFile);
      if (!jsonFiles.length && !imgFile) {
        showToast('请拖入 .json 快照文件或 .png 图标图集文件', 'warn');
      }
    });

    // Global Keyboard Shortcuts (Ctrl+Z, Ctrl+Y, Ctrl+Shift+Z, Escape)
    window.addEventListener('keydown', function (ev) {
      if (ev.key === 'Escape') {
        document.querySelectorAll('.modal-backdrop').forEach(function (m) { m.classList.add('hidden'); });
        return;
      }

      var tag = (ev.target && ev.target.tagName) || '';
      if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return;

      if ((ev.ctrlKey || ev.metaKey) && !ev.altKey) {
        var key = ev.key.toLowerCase();
        if (key === 'z' && !ev.shiftKey) {
          ev.preventDefault();
          document.getElementById('btnUndo').click();
        } else if (key === 'y' || (key === 'z' && ev.shiftKey)) {
          ev.preventDefault();
          document.getElementById('btnRedo').click();
        }
      }
    });

    // Initial load of built-in DSP demo snapshot
    store.loadSnapshot(NS.DemoData.build(false), 'DEMO SNAPSHOT · v1');
    refreshAtlasStatus();
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', boot);
  } else {
    boot();
  }
})(window);
