/* DSPCore Layout Editor — Workspace 3: Interactive Tech Tree Canvas & Live Graph Validator */
(function (root) {
  'use strict';

  var NS = root.DSPLayoutEditor = root.DSPLayoutEditor || {};

  var UNIT_X = 64;
  var UNIT_Y = 48;
  var NODE_W = 186;
  var NODE_H = 74;

  function roundCoord(val, step) {
    if (!step || step <= 0) return Math.round(val * 100) / 100;
    return Math.round(val / step) * step;
  }

  function TechWorkspace(options) {
    this.container = options.container;
    this.store = options.store;
    this.atlas = options.atlas;
    this.callbacks = options.callbacks || {};

    this.activePage = 0; // 0 = Technology, 1 = Upgrades
    this.wireMode = 'explicit'; // 'explicit' | 'implicit'
    this.snapStep = 1; // 1 | 0.5 | 2 | 0
    this.zoom = 0.92;
    this.panX = 140;
    this.panY = 260;

    this.selectedIds = new Set();
    this.selectedEdge = null; // { fromId, toId, implicit }
    this.openValidatorCategory = null; // 'cycles' | 'overlaps' | 'broken' | 'vanilla' | null
    this.spaceDown = false;
    this.hasAutoFitted = false;

    this._interaction = null; // pan | drag-nodes | wire | marquee
    this._validation = null;

    this._buildSkeleton();
    this._bindEvents();
  }

  TechWorkspace.prototype._buildSkeleton = function () {
    this.container.innerHTML =
      '<div class="tech-ws-layout">' +
        '<div class="tech-canvas-column">' +
          // Top Canvas Toolbar
          '<div class="tech-toolbar">' +
            '<div class="tech-toolbar-group">' +
              '<div class="dim-switcher" role="group" aria-label="科技树分页">' +
                '<button class="dim-btn active" data-page="0">科技页 (Technology)</button>' +
                '<button class="dim-btn" data-page="1">升级页 (Upgrades)</button>' +
              '</div>' +
              '<div class="divider-v"></div>' +
              '<select class="select" data-role="owner" aria-label="科技来源"></select>' +
              '<select class="select" data-role="focus" aria-label="科技聚焦"><option value="all">全部显示</option><option selected value="direct">聚焦直接关联</option><option value="chain">聚焦完整依赖链</option></select>' +
              '<label class="inline-label"><input type="checkbox" data-role="show-implicit" checked>显示隐式连线</label>' +
              '<button class="btn btn-sm" data-action="toggle-wire-mode" title="切换连线类型，拖拽连线时按住 Shift 也可临时切为隐式前置">' +
                '<span data-role="wire-mode-label">连线: 显式前置 PreTechs</span>' +
              '</button>' +
              '<button class="btn btn-sm btn-danger hidden" data-action="delete-selected-edge" data-role="btn-del-edge">删除选中连线 (Del)</button>' +
              '<button class="btn btn-sm btn-primary" data-action="add-tech">+ 新建科技</button>' +
            '</div>' +
            '<div class="tech-toolbar-group">' +
              '<select class="select" data-role="quick-jump" style="max-width:170px;" title="快速定位到指定科技节点"><option value="">快速定位科技...</option></select>' +
              '<label class="inline-label" style="font-size:11px;">' +
                '<span>吸附:</span>' +
                '<select class="select mono" data-role="snap-step">' +
                  '<option value="1" selected>1.0</option>' +
                  '<option value="0.5">0.5</option>' +
                  '<option value="2">2.0</option>' +
                  '<option value="0">关闭</option>' +
                '</select>' +
              '</label>' +
              '<div class="btn-group">' +
                '<button class="btn btn-sm mono" data-action="zoom-out" title="缩小">−</button>' +
                '<button class="btn btn-sm mono" data-action="zoom-reset" data-role="zoom-label">92%</button>' +
                '<button class="btn btn-sm mono" data-action="zoom-in" title="放大">+</button>' +
                '<button class="btn btn-sm" data-action="fit-view" title="自适应缩放以显示当前页全部科技">适应视图</button>' +
              '</div>' +
            '</div>' +
          '</div>' +

          // Interactive Viewport
          '<div class="tech-viewport" data-role="viewport">' +
            '<canvas class="tech-grid-canvas" data-role="grid-canvas"></canvas>' +
            '<div class="tech-world" data-role="world">' +
              '<svg class="tech-edges-svg" data-role="edges-svg" width="1" height="1">' +
                '<defs>' +
                  '<marker id="arrow-explicit" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="6" markerHeight="6" orient="auto">' +
                    '<path d="M 0 1 L 9 5 L 0 9 z" fill="#5cd1ff"></path>' +
                  '</marker>' +
                  '<marker id="arrow-implicit" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="6" markerHeight="6" orient="auto">' +
                    '<path d="M 0 1 L 9 5 L 0 9 z" fill="#f5a642"></path>' +
                  '</marker>' +
                  '<marker id="arrow-cycle" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="7" markerHeight="7" orient="auto">' +
                    '<path d="M 0 1 L 9 5 L 0 9 z" fill="#ff4d5a"></path>' +
                  '</marker>' +
                  '<marker id="arrow-selected" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="7" markerHeight="7" orient="auto">' +
                    '<path d="M 0 1 L 9 5 L 0 9 z" fill="#ffffff"></path>' +
                  '</marker>' +
                '</defs>' +
                '<g data-role="edges-group"></g>' +
                '<path class="tech-temp-wire hidden" data-role="temp-wire" d=""></path>' +
              '</svg>' +
              '<div class="tech-nodes-layer" data-role="nodes-layer"></div>' +
            '</div>' +
            '<div class="marquee-box hidden" data-role="marquee"></div>' +
            '<div class="tech-hud-coords mono" data-role="hud-coords">X: 0.0 · Y: 0.0</div>' +
          '</div>' +

          // Live Graph Validator Bar
          '<div class="validator-bar">' +
            '<div class="validator-chips" data-role="validator-chips"></div>' +
            '<span class="mono" style="font-size:10px;color:var(--text-muted);">背景/中键/Space 拖动画布 · 滚轮缩放 · Shift+拖拽框选 · 拖右端口到左端口连线</span>' +
            '<div class="validator-popover hidden" data-role="validator-popover"></div>' +
          '</div>' +
        '</div>' +

        // Right Inspector
        '<aside class="panel panel-right">' +
          '<div class="panel-header">' +
            '<span class="panel-title">科技节点检视器</span>' +
            '<span class="mono" style="font-size:11px;color:var(--text-muted);" data-role="inspector-id">—</span>' +
          '</div>' +
          '<div class="inspector-body" data-role="inspector-body"></div>' +
        '</aside>' +
      '</div>';

    this.el = {
      viewport: this.container.querySelector('[data-role="viewport"]'),
      gridCanvas: this.container.querySelector('[data-role="grid-canvas"]'),
      world: this.container.querySelector('[data-role="world"]'),
      edgesSvg: this.container.querySelector('[data-role="edges-svg"]'),
      edgesGroup: this.container.querySelector('[data-role="edges-group"]'),
      tempWire: this.container.querySelector('[data-role="temp-wire"]'),
      nodesLayer: this.container.querySelector('[data-role="nodes-layer"]'),
      marquee: this.container.querySelector('[data-role="marquee"]'),
      hudCoords: this.container.querySelector('[data-role="hud-coords"]'),
      zoomLabel: this.container.querySelector('[data-role="zoom-label"]'),
      focus: this.container.querySelector('[data-role="focus"]'),
      owner: this.container.querySelector('[data-role="owner"]'),
      showImplicit: this.container.querySelector('[data-role="show-implicit"]'),
      wireModeLabel: this.container.querySelector('[data-role="wire-mode-label"]'),
      btnDelEdge: this.container.querySelector('[data-role="btn-del-edge"]'),
      snapStep: this.container.querySelector('[data-role="snap-step"]'),
      quickJump: this.container.querySelector('[data-role="quick-jump"]'),
      validatorChips: this.container.querySelector('[data-role="validator-chips"]'),
      validatorPopover: this.container.querySelector('[data-role="validator-popover"]'),
      inspectorId: this.container.querySelector('[data-role="inspector-id"]'),
      inspectorBody: this.container.querySelector('[data-role="inspector-body"]')
    };
  };

  TechWorkspace.prototype._worldToDsp = function (wx, wy) {
    return { x: wx / UNIT_X, y: -wy / UNIT_Y };
  };

  TechWorkspace.prototype._dspToWorld = function (x, y) {
    return { wx: x * UNIT_X, wy: -y * UNIT_Y };
  };

  TechWorkspace.prototype._clientToWorld = function (clientX, clientY) {
    var rect = this.el.viewport.getBoundingClientRect();
    var sx = clientX - rect.left;
    var sy = clientY - rect.top;
    return {
      sx: sx,
      sy: sy,
      wx: (sx - this.panX) / this.zoom,
      wy: (sy - this.panY) / this.zoom
    };
  };

  TechWorkspace.prototype._bindEvents = function () {
    var self = this;

    this.el.focus.onchange = () => this._renderEdges();
    this.el.owner.onchange = () => {
      this.selectedIds.clear();
      this.selectedEdge = null;
      this.render();
      this.fitView();
    };
    this.el.showImplicit.addEventListener('change', function () {
      if (!self.el.showImplicit.checked && self.selectedEdge && self.selectedEdge.implicit) {
        self.selectedEdge = null;
        self._updateWireModeUI();
        self._renderInspector();
      }
      self._renderEdges();
    });

    // Toolbar clicks
    this.container.querySelector('.tech-toolbar').addEventListener('click', function (ev) {
      var pageBtn = ev.target.closest('[data-page]');
      if (pageBtn) {
        self.activePage = parseInt(pageBtn.getAttribute('data-page'), 10) || 0;
        self.selectedIds.clear();
        self.selectedEdge = null;
        self.openValidatorCategory = null;
        self.render();
        self.fitView();
        return;
      }
      var actBtn = ev.target.closest('[data-action]');
      if (!actBtn) return;
      var action = actBtn.getAttribute('data-action');
      if (action === 'toggle-wire-mode') {
        self.wireMode = self.wireMode === 'explicit' ? 'implicit' : 'explicit';
        self._updateWireModeUI();
      } else if (action === 'delete-selected-edge') {
        self._deleteSelectedEdge();
      } else if (action === 'add-tech') {
        self._createNewTech();
      } else if (action === 'zoom-in') {
        self._zoomAtCenter(1.2);
      } else if (action === 'zoom-out') {
        self._zoomAtCenter(1 / 1.2);
      } else if (action === 'zoom-reset') {
        self.zoom = 1.0;
        self._applyTransform();
      } else if (action === 'fit-view') {
        self.fitView();
      }
    });

    this.el.snapStep.addEventListener('change', function () {
      self.snapStep = parseFloat(self.el.snapStep.value) || 0;
    });

    this.el.quickJump.addEventListener('change', function () {
      var tid = parseInt(self.el.quickJump.value, 10);
      if (tid > 0) {
        self.focusTech(tid);
        self.el.quickJump.value = '';
      }
    });

    // Wheel zoom
    this.el.viewport.addEventListener('wheel', function (ev) {
      ev.preventDefault();
      var rect = self.el.viewport.getBoundingClientRect();
      var mx = ev.clientX - rect.left;
      var my = ev.clientY - rect.top;
      var factor = ev.deltaY < 0 ? 1.12 : (1 / 1.12);
      var nextZoom = Math.max(0.22, Math.min(2.4, self.zoom * factor));
      var ratio = nextZoom / self.zoom;
      self.panX = mx - (mx - self.panX) * ratio;
      self.panY = my - (my - self.panY) * ratio;
      self.zoom = nextZoom;
      self._applyTransform();
    }, { passive: false });

    // Viewport mouse down
    this.el.viewport.addEventListener('mousedown', function (ev) {
      // Close validator popover if open
      if (self.openValidatorCategory) {
        self.openValidatorCategory = null;
        self._renderValidatorPopover();
      }

      // 1. Check output port for wiring
      var outPort = ev.target.closest('.tech-port-out');
      if (outPort && ev.button === 0) {
        ev.stopPropagation();
        var fromId = parseInt(outPort.getAttribute('data-tech-id'), 10);
        var fromTech = self.store.getTech(fromId);
        if (!fromTech) return;
        var startW = self._dspToWorld(fromTech.x, fromTech.y);
        var isImplicit = self.wireMode === 'implicit' || ev.shiftKey;
        self._interaction = {
          type: 'wire',
          fromId: fromId,
          implicit: isImplicit,
          startX: startW.wx + NODE_W / 2,
          startY: startW.wy
        };
        self.el.viewport.classList.add('wiring');
        self.el.tempWire.classList.remove('hidden');
        self.el.tempWire.classList.toggle('implicit', isImplicit);
        return;
      }

      // 2. Check edge click
      var edgeEl = ev.target.closest('[data-edge-from]');
      if (edgeEl && ev.button === 0) {
        ev.stopPropagation();
        var ef = parseInt(edgeEl.getAttribute('data-edge-from'), 10);
        var et = parseInt(edgeEl.getAttribute('data-edge-to'), 10);
        var imp = edgeEl.getAttribute('data-edge-implicit') === '1';
        self.selectedEdge = { fromId: ef, toId: et, implicit: imp };
        self.selectedIds.clear();
        self._renderEdges();
        self._syncNodeSelectionClasses();
        self._updateWireModeUI();
        self._renderInspector();
        return;
      }

      // 3. Check node click/drag
      var nodeEl = ev.target.closest('.tech-node');
      if (nodeEl && ev.button === 0 && !self.spaceDown) {
        ev.stopPropagation();
        var nid = parseInt(nodeEl.getAttribute('data-tech-id'), 10);
        self.selectedEdge = null;
        if (ev.ctrlKey || ev.metaKey || ev.shiftKey) {
          if (self.selectedIds.has(nid)) self.selectedIds.delete(nid);
          else self.selectedIds.add(nid);
        } else {
          if (!self.selectedIds.has(nid)) {
            self.selectedIds.clear();
            self.selectedIds.add(nid);
          }
        }
        self._syncNodeSelectionClasses();
        self._renderEdges();
        self._updateWireModeUI();
        self._renderInspector();

        // Prepare node drag
        var startPt = self._clientToWorld(ev.clientX, ev.clientY);
        var originals = [];
        self.selectedIds.forEach(function (id) {
          var t = self.store.getTech(id);
          if (t && t.page === self.activePage) {
            originals.push({ id: id, x: t.x, y: t.y });
          }
        });
        if (originals.length > 0) {
          self._interaction = {
            type: 'drag-nodes',
            startWx: startPt.wx,
            startWy: startPt.wy,
            originals: originals,
            moved: false,
            livePositions: new Map()
          };
        }
        return;
      }

      // 4. Shift + drag on empty background => box marquee selection
      if (ev.button === 0 && ev.shiftKey && !self.spaceDown) {
        var pt = self._clientToWorld(ev.clientX, ev.clientY);
        self._interaction = {
          type: 'marquee',
          startSx: pt.sx,
          startSy: pt.sy
        };
        self.el.marquee.classList.remove('hidden');
        self.el.marquee.style.left = pt.sx + 'px';
        self.el.marquee.style.top = pt.sy + 'px';
        self.el.marquee.style.width = '0px';
        self.el.marquee.style.height = '0px';
        return;
      }

      // 5. Pan (middle mouse, Space+left, or empty background left drag)
      if (ev.button === 1 || ev.button === 0) {
        ev.preventDefault();
        self._interaction = {
          type: 'pan',
          startX: ev.clientX,
          startY: ev.clientY,
          origPanX: self.panX,
          origPanY: self.panY,
          moved: false
        };
        self.el.viewport.classList.add('panning');
      }
    });

    // Global mousemove for smooth drag/pan/wire
    window.addEventListener('mousemove', function (ev) {
      // Update HUD coordinates when hovering viewport
      if (self.container.classList.contains('active')) {
        var rect = self.el.viewport.getBoundingClientRect();
        if (ev.clientX >= rect.left && ev.clientX <= rect.right && ev.clientY >= rect.top && ev.clientY <= rect.bottom) {
          var wpt = self._clientToWorld(ev.clientX, ev.clientY);
          var dsp = self._worldToDsp(wpt.wx, wpt.wy);
          self.el.hudCoords.textContent =
            'DSP (X: ' + dsp.x.toFixed(1) + ', Y: ' + dsp.y.toFixed(1) + ') · ZOOM ' + Math.round(self.zoom * 100) + '%';
        }
      }

      var act = self._interaction;
      if (!act) return;

      if (act.type === 'pan') {
        var dx = ev.clientX - act.startX;
        var dy = ev.clientY - act.startY;
        if (Math.abs(dx) > 3 || Math.abs(dy) > 3) act.moved = true;
        self.panX = act.origPanX + dx;
        self.panY = act.origPanY + dy;
        self._applyTransform();
      } else if (act.type === 'drag-nodes') {
        var curW = self._clientToWorld(ev.clientX, ev.clientY);
        var dwx = curW.wx - act.startWx;
        var dwy = curW.wy - act.startWy;
        if (Math.abs(dwx) > 2 || Math.abs(dwy) > 2) act.moved = true;
        if (!act.moved) return;
        var ddspX = dwx / UNIT_X;
        var ddspY = -dwy / UNIT_Y;

        for (var i = 0; i < act.originals.length; i++) {
          var orig = act.originals[i];
          var nx = roundCoord(orig.x + ddspX, self.snapStep);
          var ny = roundCoord(orig.y + ddspY, self.snapStep);
          act.livePositions.set(orig.id, { x: nx, y: ny });
          var nodeDom = self.el.nodesLayer.querySelector('.tech-node[data-tech-id="' + orig.id + '"]');
          if (nodeDom) {
            var pos = self._dspToWorld(nx, ny);
            nodeDom.style.left = (pos.wx - NODE_W / 2) + 'px';
            nodeDom.style.top = (pos.wy - NODE_H / 2) + 'px';
            var coordEl = nodeDom.querySelector('[data-role="node-coord"]');
            if (coordEl) coordEl.textContent = '(' + nx + ', ' + ny + ')';
          }
        }
        self._renderEdges(act.livePositions);
      } else if (act.type === 'wire') {
        var curW2 = self._clientToWorld(ev.clientX, ev.clientY);
        var isImp = self.wireMode === 'implicit' || ev.shiftKey;
        act.implicit = isImp;
        self.el.tempWire.classList.toggle('implicit', isImp);
        self.el.tempWire.setAttribute('d', self._buildCurvePath(act.startX, act.startY, curW2.wx, curW2.wy));

        // Highlight hovered target node
        self.el.nodesLayer.querySelectorAll('.wire-target').forEach(function (n) { n.classList.remove('wire-target'); });
        var targetNode = ev.target.closest ? ev.target.closest('.tech-node') : null;
        if (targetNode) {
          var tid = parseInt(targetNode.getAttribute('data-tech-id'), 10);
          if (tid !== act.fromId) targetNode.classList.add('wire-target');
        }
      } else if (act.type === 'marquee') {
        var curM = self._clientToWorld(ev.clientX, ev.clientY);
        var x1 = Math.min(act.startSx, curM.sx);
        var y1 = Math.min(act.startSy, curM.sy);
        var w = Math.abs(curM.sx - act.startSx);
        var h = Math.abs(curM.sy - act.startSy);
        self.el.marquee.style.left = x1 + 'px';
        self.el.marquee.style.top = y1 + 'px';
        self.el.marquee.style.width = w + 'px';
        self.el.marquee.style.height = h + 'px';
      }
    });

    // Global mouseup
    window.addEventListener('mouseup', function (ev) {
      var act = self._interaction;
      if (!act) return;
      self._interaction = null;

      if (act.type === 'pan') {
        self.el.viewport.classList.remove('panning');
        if (!act.moved) {
          // Click on empty background clears selection
          self.selectedIds.clear();
          self.selectedEdge = null;
          self._syncNodeSelectionClasses();
          self._renderEdges();
          self._updateWireModeUI();
          self._renderInspector();
        }
      } else if (act.type === 'drag-nodes') {
        if (act.moved && act.livePositions.size > 0) {
          var changed = false;
          act.originals.forEach(function (o) {
            var p = act.livePositions.get(o.id);
            if (p && (p.x !== o.x || p.y !== o.y)) changed = true;
          });
          if (changed) {
            self.store.mutate('tech-move', function (st) {
              act.livePositions.forEach(function (p, id) {
                var t = st.techs.find(function (x) { return x.id === id; });
                if (t) {
                  t.x = p.x;
                  t.y = p.y;
                }
              });
            });
          }
        }
      } else if (act.type === 'wire') {
        self.el.viewport.classList.remove('wiring');
        self.el.tempWire.classList.add('hidden');
        self.el.nodesLayer.querySelectorAll('.wire-target').forEach(function (n) { n.classList.remove('wire-target'); });
        var targetNode = ev.target.closest ? ev.target.closest('.tech-node') : null;
        if (targetNode) {
          var toId = parseInt(targetNode.getAttribute('data-tech-id'), 10);
          if (toId && toId !== act.fromId) {
            self._addPrerequisiteLink(act.fromId, toId, act.implicit);
          }
        }
      } else if (act.type === 'marquee') {
        self.el.marquee.classList.add('hidden');
        var endM = self._clientToWorld(ev.clientX, ev.clientY);
        var minWx = Math.min((act.startSx - self.panX) / self.zoom, endM.wx);
        var maxWx = Math.max((act.startSx - self.panX) / self.zoom, endM.wx);
        var minWy = Math.min((act.startSy - self.panY) / self.zoom, endM.wy);
        var maxWy = Math.max((act.startSy - self.panY) / self.zoom, endM.wy);
        self.selectedIds.clear();
        self.selectedEdge = null;
        var techs = self.store.state.techs;
        for (var i = 0; i < techs.length; i++) {
          var t = techs[i];
          if (!self._visible(t)) continue;
          var pos = self._dspToWorld(t.x, t.y);
          if (pos.wx >= minWx && pos.wx <= maxWx && pos.wy >= minWy && pos.wy <= maxWy) {
            self.selectedIds.add(t.id);
          }
        }
        self._syncNodeSelectionClasses();
        self._renderEdges();
        self._renderInspector();
      }
    });

    // Keyboard shortcuts (Space to pan, Delete to remove selected wire)
    window.addEventListener('keydown', function (ev) {
      if (!self.container.classList.contains('active')) return;
      var tag = (ev.target && ev.target.tagName) || '';
      if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return;

      if (ev.code === 'Space') {
        self.spaceDown = true;
        self.el.viewport.style.cursor = 'grab';
      } else if ((ev.key === 'Delete' || ev.key === 'Backspace') && self.selectedEdge) {
        ev.preventDefault();
        self._deleteSelectedEdge();
      }
    });

    window.addEventListener('keyup', function (ev) {
      if (ev.code === 'Space') {
        self.spaceDown = false;
        self.el.viewport.style.cursor = '';
      }
    });

    // Resize redraws grid canvas
    window.addEventListener('resize', function () {
      if (self.container.classList.contains('active')) {
        self._drawBackgroundGrid();
      }
    });

    // Validator bar clicks
    this.el.validatorChips.addEventListener('click', function (ev) {
      var chip = ev.target.closest('[data-val-cat]');
      if (!chip) return;
      var cat = chip.getAttribute('data-val-cat');
      self.openValidatorCategory = (self.openValidatorCategory === cat) ? null : cat;
      self._renderValidatorPopover();
    });

    this.el.validatorPopover.addEventListener('click', function (ev) {
      if (ev.target.closest('[data-action="close-val"]')) {
        self.openValidatorCategory = null;
        self._renderValidatorPopover();
        return;
      }
      var row = ev.target.closest('[data-focus-tech]');
      if (!row) return;
      var tid = parseInt(row.getAttribute('data-focus-tech'), 10);
      self.openValidatorCategory = null;
      self._renderValidatorPopover();
      if (tid > 0) self.focusTech(tid);
    });

    // Inspector interactions
    this.el.inspectorBody.addEventListener('click', function (ev) {
      var btn = ev.target.closest('[data-action]');
      if (!btn) return;
      var action = btn.getAttribute('data-action');
      var tech = self._getPrimarySelectedTech();

      if (action === 'delete-selected-edge') {
        self._deleteSelectedEdge();
        return;
      }
      if (!tech) return;

      if (action === 'focus-tech') {
        var fid = parseInt(btn.getAttribute('data-tech-id'), 10);
        if (fid > 0) self.focusTech(fid);
      } else if (action === 'remove-prereq') {
        var remId = parseInt(btn.getAttribute('data-pre-id'), 10);
        var isImp = btn.getAttribute('data-implicit') === '1';
        self._removePrerequisiteLink(remId, tech.id, isImp);
      } else if (action === 'add-prereq') {
        var impFlag = btn.getAttribute('data-implicit') === '1';
        var selEl = self.el.inspectorBody.querySelector(impFlag ? '[data-role="add-imp-select"]' : '[data-role="add-exp-select"]');
        var addId = selEl ? parseInt(selEl.value, 10) : 0;
        if (addId > 0 && addId !== tech.id) {
          self._addPrerequisiteLink(addId, tech.id, impFlag);
        }
      } else if (action === 'remove-unlock') {
        var rId = parseInt(btn.getAttribute('data-recipe-id'), 10);
        self.store.mutate('tech-unlock-remove', function (st) {
          var t = st.techs.find(function (x) { return x.id === tech.id; });
          if (t) t.unlockRecipes = t.unlockRecipes.filter(function (x) { return x !== rId; });
        });
      } else if (action === 'add-unlock') {
        var rSel = self.el.inspectorBody.querySelector('[data-role="add-unlock-select"]');
        var addRid = rSel ? parseInt(rSel.value, 10) : 0;
        if (addRid > 0) {
          self.store.mutate('tech-unlock-add', function (st) {
            var t = st.techs.find(function (x) { return x.id === tech.id; });
            if (t && t.unlockRecipes.indexOf(addRid) === -1) t.unlockRecipes.push(addRid);
          });
        }
      } else if (action === 'jump-recipe') {
        var jrid = parseInt(btn.getAttribute('data-recipe-id'), 10);
        if (jrid > 0 && self.callbacks.onJumpToRecipe) self.callbacks.onJumpToRecipe(jrid);
      } else if (action === 'reset-tech') {
        var base = self.store.getBaselineTech(tech.id);
        if (!base) return;
        self.store.mutate('tech-reset', function (st) {
          var idx = st.techs.findIndex(function (x) { return x.id === tech.id; });
          if (idx !== -1) st.techs[idx] = JSON.parse(JSON.stringify(base));
        });
      } else if (action === 'delete-new-tech') {
        if (!tech.isNew) return;
        self.store.mutate('tech-delete-new', function (st) {
          st.techs = st.techs.filter(function (x) { return x.id !== tech.id; });
          // Clean references to deleted new tech
          st.techs.forEach(function (other) {
            other.preTechs = other.preTechs.filter(function (id) { return id !== tech.id; });
            other.preTechsImplicit = other.preTechsImplicit.filter(function (id) { return id !== tech.id; });
          });
        });
        self.selectedIds.delete(tech.id);
        self.render();
      }
    });

    this.el.inspectorBody.addEventListener('change', function (ev) {
      var el = ev.target;
      var tech = self._getPrimarySelectedTech();
      if (!tech) return;
      var field = el.getAttribute('data-field');
      if (!field) return;
      if (el.type === 'number' && (!Number.isFinite(el.valueAsNumber) || (field === 'hashNeeded'
          ? !Number.isSafeInteger(el.valueAsNumber) || el.valueAsNumber < 1
          : !Number.isFinite(Math.fround(el.valueAsNumber))))) {
        self.callbacks.onToast?.('数值超出范围，请检查科技坐标或 Hash 需求', 'error');
        self._renderInspector();
        return;
      }

      self.store.mutate('tech-edit-' + field, function (st) {
        var t = st.techs.find(function (x) { return x.id === tech.id; });
        if (!t) return;
        if (field === 'name') {
          t.name = el.value.trim() || ('Tech #' + t.id);
        } else if (field === 'x') {
          t.x = parseFloat(el.value) || 0;
        } else if (field === 'y') {
          t.y = parseFloat(el.value) || 0;
        } else if (field === 'page') {
          t.page = parseInt(el.value, 10) || 0;
          self.activePage = t.page;
        } else if (field === 'isHidden') {
          t.isHidden = !!el.checked;
        } else if (field === 'hashNeeded') {
          t.hashNeeded = el.valueAsNumber;
        }
      });
    });
  };

  TechWorkspace.prototype._getPrimarySelectedTech = function () {
    if (this.selectedIds.size !== 1) return null;
    var firstId = this.selectedIds.values().next().value;
    return this.store.getTech(firstId);
  };

  TechWorkspace.prototype._addPrerequisiteLink = function (fromId, toId, isImplicit) {
    var target = this.store.getTech(toId);
    if (!target || fromId === toId) return;
    var arr = isImplicit ? target.preTechsImplicit : target.preTechs;
    if (arr.indexOf(fromId) !== -1) {
      if (this.callbacks.onToast) this.callbacks.onToast('该前置依赖已存在', 'warn');
      return;
    }
    this.store.mutate('tech-add-link', function (st) {
      var t = st.techs.find(function (x) { return x.id === toId; });
      if (!t) return;
      if (isImplicit) t.preTechsImplicit.push(fromId);
      else t.preTechs.push(fromId);
    });
    var val = this.store.validateTechGraph();
    if (val.cycles.length > 0 && this.callbacks.onToast) {
      this.callbacks.onToast('⚠ 检测到循环依赖！请检查标红连线或按 Ctrl+Z 撤销', 'error');
    } else if (this.callbacks.onToast) {
      this.callbacks.onToast('已添加' + (isImplicit ? '隐式' : '显式') + '前置: #' + fromId + ' → #' + toId, 'ok');
    }
  };

  TechWorkspace.prototype._removePrerequisiteLink = function (fromId, toId, isImplicit) {
    this.store.mutate('tech-remove-link', function (st) {
      var t = st.techs.find(function (x) { return x.id === toId; });
      if (!t) return;
      if (isImplicit) {
        t.preTechsImplicit = t.preTechsImplicit.filter(function (x) { return x !== fromId; });
      } else {
        t.preTechs = t.preTechs.filter(function (x) { return x !== fromId; });
      }
    });
  };

  TechWorkspace.prototype._deleteSelectedEdge = function () {
    if (!this.selectedEdge) return;
    var e = this.selectedEdge;
    this.selectedEdge = null;
    this._removePrerequisiteLink(e.fromId, e.toId, e.implicit);
    if (this.callbacks.onToast) {
      this.callbacks.onToast('已删除连线 #' + e.fromId + ' → #' + e.toId, 'warn');
    }
  };

  TechWorkspace.prototype._createNewTech = function () {
    var rect = this.el.viewport.getBoundingClientRect();
    var cx = (rect.width / 2 - this.panX) / this.zoom;
    var cy = (rect.height / 2 - this.panY) / this.zoom;
    var dsp = this._worldToDsp(cx, cy);
    var nx = roundCoord(dsp.x, this.snapStep);
    var ny = roundCoord(dsp.y, this.snapStep);

    var baseId = this.activePage === 1 ? 2951 : 1951;
    var used = new Set(this.store.state.techs.map(function (t) { return t.id; }));
    while (used.has(baseId)) baseId++;

    var defaultMod = (!['vanilla', 'unknown'].includes(this.el.owner.value) && this.el.owner.value) || this.store.getAllModGuids().find(function (m) { return m !== 'vanilla' && m !== 'unknown'; }) || 'com.example.mod';
    var page = this.activePage;
    this.store.mutate('tech-create', function (st) {
      st.techs.push({
        id: baseId,
        name: '新科技 #' + baseId,
        page: page,
        x: nx,
        y: ny,
        isHidden: false,
        preTechs: [],
        preTechsImplicit: [],
        unlockRecipes: [],
        hashNeeded: 18000,
        items: [6001],
        itemPoints: [10],
        iconIndex: 0,
        sourceModGuid: defaultMod,
        isVanilla: false,
        isNew: true
      });
    });

    this.selectedIds.clear();
    this.el.owner.value = '';
    this.selectedIds.add(baseId);
    this.selectedEdge = null;
    this.render();
    if (this.callbacks.onToast) {
      this.callbacks.onToast('已创建新科技 #' + baseId + ' 于 (' + nx + ', ' + ny + ')', 'ok');
    }
  };

  TechWorkspace.prototype._zoomAtCenter = function (factor) {
    var rect = this.el.viewport.getBoundingClientRect();
    var cx = rect.width / 2;
    var cy = rect.height / 2;
    var nextZoom = Math.max(0.22, Math.min(2.4, this.zoom * factor));
    var ratio = nextZoom / this.zoom;
    this.panX = cx - (cx - this.panX) * ratio;
    this.panY = cy - (cy - this.panY) * ratio;
    this.zoom = nextZoom;
    this._applyTransform();
  };

  TechWorkspace.prototype.fitView = function () {
    if (!this.store.state) return;
    var rect = this.el.viewport.getBoundingClientRect();
    if (rect.width < 40 || rect.height < 40) return;

    var nodes = this.store.state.techs.filter(function (t) { return this._visible(t); }, this);
    if (nodes.length === 0) {
      this.zoom = 1;
      this.panX = rect.width / 2;
      this.panY = rect.height / 2;
      this._applyTransform();
      return;
    }

    var minX = Infinity, maxX = -Infinity, minY = Infinity, maxY = -Infinity;
    for (var i = 0; i < nodes.length; i++) {
      var p = this._dspToWorld(nodes[i].x, nodes[i].y);
      if (p.wx - NODE_W / 2 < minX) minX = p.wx - NODE_W / 2;
      if (p.wx + NODE_W / 2 > maxX) maxX = p.wx + NODE_W / 2;
      if (p.wy - NODE_H / 2 < minY) minY = p.wy - NODE_H / 2;
      if (p.wy + NODE_H / 2 > maxY) maxY = p.wy + NODE_H / 2;
    }

    var pad = 64;
    var spanW = Math.max(200, maxX - minX);
    var spanH = Math.max(120, maxY - minY);
    var scaleX = (rect.width - pad * 2) / spanW;
    var scaleY = (rect.height - pad * 2) / spanH;
    this.zoom = Math.max(0.25, Math.min(1.15, Math.min(scaleX, scaleY)));
    var midX = (minX + maxX) / 2;
    var midY = (minY + maxY) / 2;
    this.panX = rect.width / 2 - midX * this.zoom;
    this.panY = rect.height / 2 - midY * this.zoom;
    this.hasAutoFitted = true;
    this._applyTransform();
  };

  TechWorkspace.prototype.focusTech = function (techId) {
    var tech = this.store.getTech(techId);
    if (!tech) return;
    if (tech.page !== this.activePage) {
      this.activePage = tech.page;
    }
    this.selectedIds.clear();
    if (!this._visible(tech)) this.el.owner.value = '';
    this.selectedIds.add(tech.id);
    this.selectedEdge = null;
    this.render();

    var rect = this.el.viewport.getBoundingClientRect();
    if (rect.width > 40 && rect.height > 40) {
      var p = this._dspToWorld(tech.x, tech.y);
      this.zoom = Math.max(0.75, Math.min(1.15, this.zoom));
      this.panX = rect.width / 2 - p.wx * this.zoom;
      this.panY = rect.height / 2 - p.wy * this.zoom;
      this._applyTransform();
    }
  };

  TechWorkspace.prototype._applyTransform = function () {
    this.el.world.style.transform = 'translate(' + this.panX + 'px, ' + this.panY + 'px) scale(' + this.zoom + ')';
    this.el.zoomLabel.textContent = Math.round(this.zoom * 100) + '%';
    this._drawBackgroundGrid();
  };

  TechWorkspace.prototype._drawBackgroundGrid = function () {
    var canvas = this.el.gridCanvas;
    var rect = this.el.viewport.getBoundingClientRect();
    if (rect.width < 10 || rect.height < 10) return;

    var dpr = window.devicePixelRatio || 1;
    var cw = Math.floor(rect.width * dpr);
    var ch = Math.floor(rect.height * dpr);
    if (canvas.width !== cw || canvas.height !== ch) {
      canvas.width = cw;
      canvas.height = ch;
    }
    var ctx = canvas.getContext('2d');
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, rect.width, rect.height);

    var stepUnits = this.zoom < 0.45 ? 4 : (this.zoom < 0.75 ? 2 : 1);
    var majorUnits = 4;

    var leftDspX = Math.floor((-this.panX / this.zoom) / UNIT_X) - 2;
    var rightDspX = Math.ceil(((rect.width - this.panX) / this.zoom) / UNIT_X) + 2;
    var topDspY = Math.ceil((this.panY / this.zoom) / UNIT_Y) + 2;
    var bottomDspY = Math.floor(((this.panY - rect.height) / this.zoom) / UNIT_Y) - 2;

    // 超过安全整数范围时，加上网格步长可能仍等于原值。
    if (![leftDspX, rightDspX, topDspY, bottomDspY].every(Number.isSafeInteger)) return;

    // Minor + major vertical lines
    for (var x = Math.floor(leftDspX / stepUnits) * stepUnits; x <= rightDspX; x += stepUnits) {
      var sx = x * UNIT_X * this.zoom + this.panX;
      var isAxis = x === 0;
      var isMajor = (x % majorUnits === 0);
      ctx.beginPath();
      ctx.moveTo(sx, 0);
      ctx.lineTo(sx, rect.height);
      ctx.strokeStyle = isAxis ? 'rgba(92, 209, 255, 0.36)' : (isMajor ? 'rgba(110, 195, 255, 0.12)' : 'rgba(110, 195, 255, 0.045)');
      ctx.lineWidth = isAxis ? 1.5 : 1;
      ctx.stroke();

      if (isMajor) {
        ctx.fillStyle = isAxis ? 'rgba(92, 209, 255, 0.75)' : 'rgba(142, 169, 196, 0.45)';
        ctx.font = '10px Consolas, monospace';
        ctx.fillText('X:' + x, sx + 4, 13);
      }
    }

    // Horizontal lines (DSP Y increases upward)
    for (var y = Math.floor(bottomDspY / stepUnits) * stepUnits; y <= topDspY; y += stepUnits) {
      var sy = -y * UNIT_Y * this.zoom + this.panY;
      var isYAxis = y === 0;
      var isYMajor = (y % majorUnits === 0);
      ctx.beginPath();
      ctx.moveTo(0, sy);
      ctx.lineTo(rect.width, sy);
      ctx.strokeStyle = isYAxis ? 'rgba(245, 166, 66, 0.34)' : (isYMajor ? 'rgba(110, 195, 255, 0.12)' : 'rgba(110, 195, 255, 0.045)');
      ctx.lineWidth = isYAxis ? 1.5 : 1;
      ctx.stroke();

      if (isYMajor) {
        ctx.fillStyle = isYAxis ? 'rgba(245, 166, 66, 0.8)' : 'rgba(142, 169, 196, 0.45)';
        ctx.font = '10px Consolas, monospace';
        ctx.fillText('Y:' + y, 6, sy - 4);
      }
    }
  };

  TechWorkspace.prototype._buildCurvePath = function (x1, y1, x2, y2) {
    var dx = x2 - x1;
    var offset = Math.max(38, Math.min(140, Math.abs(dx) * 0.48));
    if (dx < 20) {
      // Backwards / loop curve arcs smoothly
      var arcY = (y1 + y2) / 2 + (y1 <= y2 ? -64 : 64);
      return 'M ' + x1 + ' ' + y1 + ' C ' + (x1 + 70) + ' ' + y1 + ', ' + (x2 - 70) + ' ' + arcY + ', ' + x2 + ' ' + y2;
    }
    return 'M ' + x1 + ' ' + y1 + ' C ' + (x1 + offset) + ' ' + y1 + ', ' + (x2 - offset) + ' ' + y2 + ', ' + x2 + ' ' + y2;
  };

  TechWorkspace.prototype._updateWireModeUI = function () {
    var isImp = this.wireMode === 'implicit';
    this.el.wireModeLabel.textContent = isImp ? '连线: 隐式前置 PreTechsImplicit' : '连线: 显式前置 PreTechs';
    var btn = this.container.querySelector('[data-action="toggle-wire-mode"]');
    if (btn) btn.classList.toggle('btn-amber', isImp);
    this.el.btnDelEdge.classList.toggle('hidden', !this.selectedEdge);
  };

  TechWorkspace.prototype._syncNodeSelectionClasses = function () {
    var self = this;
    this.el.nodesLayer.querySelectorAll('.tech-node').forEach(function (dom) {
      var id = parseInt(dom.getAttribute('data-tech-id'), 10);
      dom.classList.toggle('selected', self.selectedIds.has(id));
    });
  };

  TechWorkspace.prototype.render = function () {
    if (!this.store.state) return;
    this._validation = this.store.validateTechGraph();

    // Update page tab buttons with counts
    var techCount = 0, upgCount = 0;
    for (var i = 0; i < this.store.state.techs.length; i++) {
      if (this.store.state.techs[i].page === 1) upgCount++;
      else techCount++;
    }
    var page0Btn = this.container.querySelector('[data-page="0"]');
    var page1Btn = this.container.querySelector('[data-page="1"]');
    if (page0Btn) {
      page0Btn.classList.toggle('active', this.activePage === 0);
      page0Btn.textContent = '科技页 Technology (' + techCount + ')';
    }
    if (page1Btn) {
      page1Btn.classList.toggle('active', this.activePage === 1);
      page1Btn.textContent = '升级页 Upgrades (' + upgCount + ')';
    }

    const owner = this.el.owner.value;
    const mods = this.store.getAllModGuids();
    this.el.owner.replaceChildren(new Option('全部来源',''), ...mods.map(m => new Option(m,m)));
    if (mods.includes(owner)) this.el.owner.value = owner;
    const visible = new Set(this.store.state.techs.filter(t => this._visible(t)).map(t => t.id));
    for (const id of this.selectedIds) if (!visible.has(id)) this.selectedIds.delete(id);
    if (this.selectedEdge && (!visible.has(this.selectedEdge.fromId) || !visible.has(this.selectedEdge.toId))) this.selectedEdge = null;

    // Quick jump selector
    var jumpHtml = '<option value="">快速定位科技...</option>';
    var sortedTechs = this.store.state.techs.slice().sort(function (a, b) { return a.id - b.id; });
    for (var j = 0; j < sortedTechs.length; j++) {
      var st = sortedTechs[j];
      jumpHtml += '<option value="' + st.id + '">[' + (st.page === 1 ? '升' : '科') + '] #' + st.id + ' ' + NS.escapeHtml(st.name) + '</option>';
    }
    this.el.quickJump.innerHTML = jumpHtml;

    this._updateWireModeUI();
    this._renderNodes();
    this._renderEdges();
    this._renderValidatorBar();
    this._renderValidatorPopover();
    this._renderInspector();
    this._applyTransform();
  };

  TechWorkspace.prototype._renderNodes = function () {
    var techs = this.store.state.techs;
    var val = this._validation;
    var html = '';

    for (var i = 0; i < techs.length; i++) {
      var t = techs[i];
      if (!this._visible(t)) continue;
      var p = this._dspToWorld(t.x, t.y);
      var isSel = this.selectedIds.has(t.id);
      var isDirty = this.store.isTechDirty(t.id);
      var hasErr = val.cycleNodeIds.has(t.id) || val.brokenNodeIds.has(t.id) || val.overlapNodeIds.has(t.id);
      var modColor = NS.getModColor(t.sourceModGuid);

      html +=
        '<div class="tech-node' +
          (isSel ? ' selected' : '') +
          (t.isHidden ? ' is-hidden' : '') +
          (isDirty ? ' is-dirty' : '') +
          (hasErr ? ' has-error' : '') +
        '" data-tech-id="' + t.id + '" style="left:' + (p.wx - NODE_W / 2) + 'px;top:' + (p.wy - NODE_H / 2) + 'px;">' +
          '<div class="tech-port tech-port-in" data-tech-id="' + t.id + '" title="前置输入端口"></div>' +
          '<div class="tech-port tech-port-out" data-tech-id="' + t.id + '" title="拖拽以连接到后置科技 (按住 Shift 创建隐式前置)"></div>' +
          '<div class="tech-node-icon">' +
            this.atlas.renderIconHtml(t, { compact: true }) +
            '<span class="cell-mod-dot" style="background:' + modColor + ';"></span>' +
          '</div>' +
          '<div class="tech-node-body">' +
            '<div class="tech-node-top mono">' +
              '<span>#' + t.id + (t.isHidden ? ' · 隐藏' : '') + '</span>' +
              '<span data-role="node-coord">(' + t.x + ', ' + t.y + ')</span>' +
            '</div>' +
            '<div class="tech-node-name" title="' + NS.escapeHtml(t.name) + '">' + NS.escapeHtml(t.name) + '</div>' +
            '<div class="tech-node-bottom mono">' +
              '<span>解锁 ' + t.unlockRecipes.length + ' 配方</span>' +
              '<span>' + (t.hashNeeded > 0 ? (t.hashNeeded + ' H') : '—') + '</span>' +
            '</div>' +
          '</div>' +
        '</div>';
    }

    this.el.nodesLayer.innerHTML = html;
  };

  TechWorkspace.prototype._visible = function (t) {
    return t.page === this.activePage && (!this.el.owner.value || this.el.owner.value === t.sourceModGuid);
  };

  // Walk each direction separately so reaching a shared prerequisite never selects its other children.
  TechWorkspace.prototype._focusGraph = function (page) {
    const mode = this.el.focus.value;
    if (mode === 'all' || !this.selectedIds.size) return null;
    const nodes = new Set(this.selectedIds), edges = new Set();
    const up = new Map(), down = new Map();
    for (const id of page.keys()) { up.set(id, []); down.set(id, []); }
    for (const t of page.values()) {
      const refs = this.el.showImplicit.checked ? t.preTechs.concat(t.preTechsImplicit) : t.preTechs;
      for (const id of refs) if (page.has(id)) {
        up.get(t.id).push(id);
        down.get(id).push(t.id);
      }
    }
    for (const links of [up, down]) {
      const queue = new Set(this.selectedIds);
      for (const id of queue) for (const next of links.get(id) || []) {
        edges.add(links === up ? next + ':' + id : id + ':' + next);
        nodes.add(next);
        if (mode === 'chain') queue.add(next);
      }
    }
    return {nodes,edges};
  };

  TechWorkspace.prototype._renderEdges = function (livePositions) {
    var techs = this.store.state.techs;
    var val = this._validation || this.store.validateTechGraph();
    var pageMap = new Map();
    for (var i = 0; i < techs.length; i++) {
      if (this._visible(techs[i])) {
        pageMap.set(techs[i].id, techs[i]);
      }
    }

    var self = this;
    if (!livePositions) {
      this.focusGraph = this._focusGraph(pageMap);
      this.el.nodesLayer.querySelectorAll('.tech-node').forEach(node => {
        node.classList.toggle('unrelated', !!this.focusGraph && !this.focusGraph.nodes.has(+node.dataset.techId));
      });
    }
    var getPos = function (tech) {
      if (livePositions && livePositions.has(tech.id)) {
        var lp = livePositions.get(tech.id);
        return self._dspToWorld(lp.x, lp.y);
      }
      return self._dspToWorld(tech.x, tech.y);
    };

    var svgHtml = '';
    pageMap.forEach(function (toTech) {
      var toPos = getPos(toTech);
      var tx = toPos.wx - NODE_W / 2;
      var ty = toPos.wy;

      var drawLinks = function (preArr, isImplicit) {
        for (var k = 0; k < preArr.length; k++) {
          var fromId = preArr[k];
          var fromTech = pageMap.get(fromId);
          if (!fromTech) continue; // Missing or on another page
          var fromPos = getPos(fromTech);
          var fx = fromPos.wx + NODE_W / 2;
          var fy = fromPos.wy;
          var d = self._buildCurvePath(fx, fy, tx, ty);

          var isCycle = val.cycleEdgeKeys.has(fromId + '->' + toTech.id);
          var isSelected = self.selectedEdge &&
            self.selectedEdge.fromId === fromId &&
            self.selectedEdge.toId === toTech.id &&
            self.selectedEdge.implicit === isImplicit;

          var cls = 'tech-edge-path ' + (isImplicit ? 'implicit' : 'explicit') +
            (self.focusGraph && !self.focusGraph.edges.has(fromId + ':' + toTech.id) ? ' unrelated' : '') +
            (isCycle ? ' cycle' : '') +
            (isSelected ? ' selected' : '');
          var marker = isSelected ? 'url(#arrow-selected)' :
            (isCycle ? 'url(#arrow-cycle)' : (isImplicit ? 'url(#arrow-implicit)' : 'url(#arrow-explicit)'));

          svgHtml +=
            '<path class="' + cls + '" d="' + d + '" marker-end="' + marker + '" ' +
              'data-edge-from="' + fromId + '" data-edge-to="' + toTech.id + '" data-edge-implicit="' + (isImplicit ? '1' : '0') + '"></path>' +
            '<path class="tech-edge-hit" d="' + d + '" ' +
              'data-edge-from="' + fromId + '" data-edge-to="' + toTech.id + '" data-edge-implicit="' + (isImplicit ? '1' : '0') + '"></path>';
        }
      };

      drawLinks(toTech.preTechs, false);
      if (self.el.showImplicit.checked) drawLinks(toTech.preTechsImplicit, true);
    });

    this.el.edgesGroup.innerHTML = svgHtml;
  };

  TechWorkspace.prototype._renderValidatorBar = function () {
    var v = this._validation;
    var chips = [
      { cat: 'cycles', label: '循环依赖', count: v.cycles.length, level: v.cycles.length > 0 ? 'error' : 'ok' },
      { cat: 'overlaps', label: '坐标重叠', count: v.overlaps.length, level: v.overlaps.length > 0 ? 'warn' : 'ok' },
      { cat: 'broken', label: '断链前置', count: v.broken.length, level: v.broken.length > 0 ? 'error' : 'ok' },
      { cat: 'vanilla', label: '已改原版', count: v.modifiedVanilla.length, level: v.modifiedVanilla.length > 0 ? 'warn' : '' }
    ];

    var html = '';
    for (var i = 0; i < chips.length; i++) {
      var c = chips[i];
      html += '<button class="val-chip ' + c.level + '" data-val-cat="' + c.cat + '">' +
        '<span>' + c.label + '</span>' +
        '<span class="mono" style="font-weight:700;">' + c.count + '</span>' +
      '</button>';
    }
    this.el.validatorChips.innerHTML = html;
  };

  TechWorkspace.prototype._renderValidatorPopover = function () {
    var cat = this.openValidatorCategory;
    if (!cat || !this._validation) {
      this.el.validatorPopover.classList.add('hidden');
      return;
    }

    var v = this._validation;
    var title = '';
    var rows = [];

    if (cat === 'cycles') {
      title = '循环依赖检测 (' + v.cycles.length + ')';
      rows = v.cycles.map(function (c) {
        return {
          focusId: c.path[0],
          text: c.path.map(function (id) { return '#' + id; }).join(' → '),
          badge: '环路'
        };
      });
    } else if (cat === 'overlaps') {
      title = '同页坐标重叠 (' + v.overlaps.length + ')';
      rows = v.overlaps.map(function (o) {
        return {
          focusId: o.bId,
          text: '#' + o.aId + ' ' + o.aName + ' 与 #' + o.bId + ' ' + o.bName,
          badge: '(' + o.x + ',' + o.y + ')'
        };
      });
    } else if (cat === 'broken') {
      title = '缺失 / 断链前置 ID (' + v.broken.length + ')';
      rows = v.broken.map(function (b) {
        return {
          focusId: b.techId,
          text: '#' + b.techId + ' ' + b.techName + ' 引用了不存在的 #' + b.missingId,
          badge: b.isImplicit ? '隐式' : '显式'
        };
      });
    } else if (cat === 'vanilla') {
      title = '已修改的原版科技 (' + v.modifiedVanilla.length + ')';
      rows = v.modifiedVanilla.map(function (m) {
        return {
          focusId: m.techId,
          text: '#' + m.techId + ' ' + m.techName,
          badge: m.page === 1 ? '升级页' : '科技页'
        };
      });
    }

    var html =
      '<div class="validator-popover-head">' +
        '<span>' + NS.escapeHtml(title) + '</span>' +
        '<button class="btn-close" data-action="close-val">×</button>' +
      '</div>';

    if (rows.length === 0) {
      html += '<div style="padding:14px;text-align:center;color:var(--ok);font-size:12px;">✓ 当前未检测到此类问题</div>';
    } else {
      for (var i = 0; i < rows.length; i++) {
        html += '<div class="validator-issue-row" data-focus-tech="' + rows[i].focusId + '">' +
          '<span>' + NS.escapeHtml(rows[i].text) + '</span>' +
          '<span class="tag mono">' + NS.escapeHtml(rows[i].badge) + ' ↗</span>' +
        '</div>';
      }
    }

    this.el.validatorPopover.innerHTML = html;
    this.el.validatorPopover.classList.remove('hidden');
  };

  TechWorkspace.prototype._renderInspector = function () {
    // If an edge is selected
    if (this.selectedEdge) {
      var fromT = this.store.getTech(this.selectedEdge.fromId);
      var toT = this.store.getTech(this.selectedEdge.toId);
      this.el.inspectorId.textContent = 'LINK';
      this.el.inspectorBody.innerHTML =
        '<div class="section-box">' +
          '<div class="section-title"><span>已选中前置连线</span></div>' +
          '<div class="kv-list">' +
            '<div class="kv-row"><span class="kv-key">类型</span><span class="kv-val">' +
              (this.selectedEdge.implicit ? '<span class="accent-amber">隐式前置 (PreTechsImplicit)</span>' : '<span class="accent-cyan">显式前置 (PreTechs)</span>') +
            '</span></div>' +
            '<div class="kv-row"><span class="kv-key">前置节点</span><span class="kv-val mono">#' + this.selectedEdge.fromId + ' ' + NS.escapeHtml(fromT ? fromT.name : '') + '</span></div>' +
            '<div class="kv-row"><span class="kv-key">后置节点</span><span class="kv-val mono">#' + this.selectedEdge.toId + ' ' + NS.escapeHtml(toT ? toT.name : '') + '</span></div>' +
          '</div>' +
          '<button class="btn btn-danger" data-action="delete-selected-edge">删除此连线 (Delete)</button>' +
        '</div>';
      return;
    }

    if (this.selectedIds.size > 1) {
      this.el.inspectorId.textContent = '×' + this.selectedIds.size;
      this.el.inspectorBody.innerHTML =
        '<div class="section-box">' +
          '<div class="section-title"><span>已多选 ' + this.selectedIds.size + ' 个科技节点</span></div>' +
          '<div style="font-size:12px;color:var(--text-secondary);">直接拖拽任意已选节点可同步平移所有选中节点，并自动按吸附步长对齐坐标。</div>' +
        '</div>';
      return;
    }

    var tech = this._getPrimarySelectedTech();
    if (!tech) {
      this.el.inspectorId.textContent = '—';
      this.el.inspectorBody.innerHTML =
        '<div class="inspector-empty">点击任意科技节点或前置连线以编辑坐标、显隐、前置依赖与解锁配方；也可点击顶部“+ 新建科技”添加节点。</div>';
      return;
    }

    this.el.inspectorId.textContent = '#' + tech.id;
    var base = this.store.getBaselineTech(tech.id);
    var isDirty = this.store.isTechDirty(tech.id);
    var modColor = NS.getModColor(tech.sourceModGuid);

    // Build selector options for adding prerequisites
    var allTechs = this.store.state.techs.slice().sort(function (a, b) { return a.id - b.id; });
    var techOptions = '<option value="0">选择前置科技...</option>';
    for (var i = 0; i < allTechs.length; i++) {
      if (allTechs[i].id === tech.id) continue;
      techOptions += '<option value="' + allTechs[i].id + '">#' + allTechs[i].id + ' ' + NS.escapeHtml(allTechs[i].name) + '</option>';
    }

    var allRecipes = this.store.state.recipes.slice().sort(function (a, b) { return a.id - b.id; });
    var recipeOptions = '<option value="0">添加解锁配方...</option>';
    for (var r = 0; r < allRecipes.length; r++) {
      if (tech.unlockRecipes.indexOf(allRecipes[r].id) !== -1) continue;
      recipeOptions += '<option value="' + allRecipes[r].id + '">#' + allRecipes[r].id + ' ' + NS.escapeHtml(allRecipes[r].name) + '</option>';
    }

    var self = this;
    var renderPrereqList = function (arr, isImp) {
      if (!arr.length) return '<div style="font-size:11px;color:var(--text-muted);">无</div>';
      var out = '<div class="prereq-list">';
      for (var k = 0; k < arr.length; k++) {
        var pid = arr[k];
        var pt = self.store.getTech(pid);
        var broken = !pt;
        var crossPage = pt && pt.page !== tech.page;
        out += '<div class="prereq-chip' + (broken ? ' broken' : '') + '">' +
          '<span class="prereq-chip-link" data-action="focus-tech" data-tech-id="' + pid + '">' +
            '#' + pid + ' ' + NS.escapeHtml(pt ? pt.name : '缺失 ID!') +
            (crossPage ? ' <span class="accent-amber">[跨页]</span>' : '') +
          '</span>' +
          '<button class="btn btn-sm btn-ghost" data-action="remove-prereq" data-pre-id="' + pid + '" data-implicit="' + (isImp ? '1' : '0') + '" title="移除此依赖">×</button>' +
        '</div>';
      }
      out += '</div>';
      return out;
    };

    var unlocksHtml = '';
    if (!tech.unlockRecipes.length) {
      unlocksHtml = '<div style="font-size:11px;color:var(--text-muted);">未直接解锁配方</div>';
    } else {
      unlocksHtml = '<div class="prereq-list">';
      for (var u = 0; u < tech.unlockRecipes.length; u++) {
        var urid = tech.unlockRecipes[u];
        var rec = this.store.getRecipe(urid);
        unlocksHtml += '<div class="prereq-chip">' +
          '<span class="prereq-chip-link" data-action="jump-recipe" data-recipe-id="' + urid + '">#' + urid + ' ' + NS.escapeHtml(rec ? rec.name : '未知配方') + ' ↗</span>' +
          '<button class="btn btn-sm btn-ghost" data-action="remove-unlock" data-recipe-id="' + urid + '">×</button>' +
        '</div>';
      }
      unlocksHtml += '</div>';
    }

    this.el.inspectorBody.innerHTML =
      '<div class="inspector-hero">' +
        '<div class="inspector-icon">' + this.atlas.renderIconHtml(tech) + '</div>' +
        '<div style="min-width:0;flex:1;">' +
          '<div class="inspector-title">' + NS.escapeHtml(tech.name) + '</div>' +
          '<div class="inspector-sub mono">' +
            '<span class="tag ' + (tech.isVanilla ? 'tag-vanilla' : 'tag-mod') + '">' +
              '<span class="mod-dot" style="background:' + modColor + ';"></span>' +
              NS.escapeHtml(tech.sourceModGuid) +
            '</span>' +
            (tech.isNew ? '<span class="tag tag-dirty">新建</span>' : (isDirty ? '<span class="tag tag-dirty">已修改</span>' : '')) +
          '</div>' +
        '</div>' +
      '</div>' +

      '<div class="section-box">' +
        '<div class="section-title">' +
          '<span>坐标与基础属性</span>' +
          '<span class="mono" style="color:var(--text-secondary);">' + (base ? ('快照: (' + base.x + ', ' + base.y + ')') : '新建节点') + '</span>' +
        '</div>' +
        '<div>' +
          '<label class="field-label">科技名称</label>' +
          '<input type="text" class="input" data-field="name" value="' + NS.escapeHtml(tech.name) + '">' +
        '</div>' +
        '<div class="coord-grid-2">' +
          '<div><label class="field-label">X 坐标 (向右为正)</label><input type="number" step="0.5" class="input mono" data-field="x" value="' + tech.x + '"></div>' +
          '<div><label class="field-label">Y 坐标 (向上为正)</label><input type="number" step="0.5" class="input mono" data-field="y" value="' + tech.y + '"></div>' +
        '</div>' +
        '<div class="coord-grid-2">' +
          '<div><label class="field-label">所属页面 (TechPage)</label>' +
            '<select class="select" style="width:100%;" data-field="page">' +
              '<option value="0"' + (tech.page === 0 ? ' selected' : '') + '>0 · 科技页 (Technology)</option>' +
              '<option value="1"' + (tech.page === 1 ? ' selected' : '') + '>1 · 升级页 (Upgrade)</option>' +
            '</select>' +
          '</div>' +
          '<div><label class="field-label">Hash 需求</label><input type="number" step="1" min="1" max="9007199254740991" class="input mono" data-field="hashNeeded" value="' + tech.hashNeeded + '"></div>' +
        '</div>' +
        '<label style="display:flex;align-items:center;gap:7px;font-size:12px;cursor:pointer;">' +
          '<input type="checkbox" data-field="isHidden"' + (tech.isHidden ? ' checked' : '') + '>' +
          '<span>隐藏科技节点 (IsHiddenTech)</span>' +
        '</label>' +
        '<div class="action-row">' +
          (tech.isNew
            ? '<button class="btn btn-sm btn-danger" data-action="delete-new-tech">删除新建科技</button>'
            : '<button class="btn btn-sm btn-ghost" data-action="reset-tech"' + (!isDirty ? ' disabled' : '') + '>重置为快照值</button>') +
        '</div>' +
      '</div>' +

      '<div class="section-box">' +
        '<div class="section-title"><span>显式前置 PreTechs (' + tech.preTechs.length + ')</span></div>' +
        renderPrereqList(tech.preTechs, false) +
        '<div class="prereq-add-row">' +
          '<select class="select" data-role="add-exp-select">' + techOptions + '</select>' +
          '<button class="btn btn-sm" data-action="add-prereq" data-implicit="0">+ 添加</button>' +
        '</div>' +
      '</div>' +

      '<div class="section-box">' +
        '<div class="section-title"><span>隐式前置 PreTechsImplicit (' + tech.preTechsImplicit.length + ')</span></div>' +
        renderPrereqList(tech.preTechsImplicit, true) +
        '<div class="prereq-add-row">' +
          '<select class="select" data-role="add-imp-select">' + techOptions + '</select>' +
          '<button class="btn btn-sm btn-amber" data-action="add-prereq" data-implicit="1">+ 添加</button>' +
        '</div>' +
      '</div>' +

      '<div class="section-box">' +
        '<div class="section-title"><span>解锁配方 UnlockRecipes (' + tech.unlockRecipes.length + ')</span></div>' +
        unlocksHtml +
        '<div class="prereq-add-row">' +
          '<select class="select" data-role="add-unlock-select">' + recipeOptions + '</select>' +
          '<button class="btn btn-sm" data-action="add-unlock">+ 添加</button>' +
        '</div>' +
      '</div>';
  };

  NS.TechWorkspace = TechWorkspace;
})(window);
