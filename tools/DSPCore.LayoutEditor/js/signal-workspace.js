/* DSPCore Layout Editor — Workspace 4: Signal Icons (Preview / Coming Soon) */
(function (root) {
  'use strict';

  var NS = root.DSPLayoutEditor = root.DSPLayoutEditor || {};

  function SignalWorkspace(options) {
    this.container = options.container;
    this.store = options.store;
    this.atlas = options.atlas;
  }

  SignalWorkspace.prototype.render = function () {
    if (!this.store.state) return;
    var signals = this.store.state.signals || [];
    var options = [new Option('全部来源', '')].concat(this.store.getAllModGuids().map(m => new Option(m, m)));
    if (!options.some(o => o.value === this.owner)) this.owner = '';
    if (this.owner) signals = signals.filter(s => s.sourceModGuid === this.owner);
    var modSignals = signals.filter(function (s) { return !s.isVanilla && s.sourceModGuid !== 'unknown'; });

    var cardsHtml = '';
    if (signals.length === 0) {
      cardsHtml = '<div class="inspector-empty" style="margin-top:12px;">当前快照未包含信号条目 (signals: [])</div>';
    } else {
      cardsHtml = '<div class="signal-cards">';
      for (var i = 0; i < signals.length; i++) {
        var sig = signals[i];
        var modColor = NS.getModColor(sig.sourceModGuid);
        cardsHtml +=
          '<div class="signal-card">' +
            '<div class="list-item-icon" style="width:42px;height:42px;">' + this.atlas.renderIconHtml(sig) + '</div>' +
            '<div style="font-size:12px;font-weight:600;max-width:100%;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;">' + NS.escapeHtml(sig.name || ('Signal #' + sig.id)) + '</div>' +
            '<div class="mono" style="font-size:10px;color:' + modColor + ';">#' + NS.escapeHtml(sig.id) + ' · ' + NS.escapeHtml(sig.sourceModGuid || 'vanilla') + '</div>' +
          '</div>';
      }
      cardsHtml += '</div>';
    }

    this.container.innerHTML =
      '<div class="signal-ws">' +
        '<div class="signal-hero">' +
          '<select class="select" aria-label="信号来源"></select>' +
          '<h2>信号图标排布区 <span class="tag tag-mod mono">COMING SOON · STAGE 4</span></h2>' +
          '<p>本工作区已为 DSPCore 信号图标体系预留。后续版本将支持独立 <code class="mono">SignalProto</code>（编号 &lt; 1000）与编码通用信号（最高 59999）的可视化分页排布、图集槽位检查与冲突排查。</p>' +
          '<div class="signal-stats">' +
            '<div class="stat-card">' +
              '<div class="stat-label">已载入信号总数 (signals)</div>' +
              '<div class="stat-value mono">' + signals.length + '</div>' +
            '</div>' +
            '<div class="stat-card">' +
              '<div class="stat-label">模组自定义信号</div>' +
              '<div class="stat-value mono accent-amber">' + modSignals.length + '</div>' +
            '</div>' +
            '<div class="stat-card">' +
              '<div class="stat-label">计划能力</div>' +
              '<div class="stat-value mono" style="font-size:14px;padding-top:6px;color:var(--text-primary);">信号选择器网格 + 编号段校验</div>' +
            '</div>' +
          '</div>' +
        '</div>' +
        '<div class="signal-preview-grid">' +
          '<div class="section-title">' +
            '<span>快照信号只读预览</span>' +
            '<span class="mono" style="color:var(--text-secondary);">共 ' + signals.length + ' 项</span>' +
          '</div>' +
          cardsHtml +
        '</div>' +
      '</div>';
    var select = this.container.querySelector('select');
    select.replaceChildren(...options);
    select.value = this.owner;
    select.onchange = () => { this.owner = select.value; this.render(); };
  };

  NS.SignalWorkspace = SignalWorkspace;
})(window);
