/* DSPCore Layout Editor — Sprite Atlas Cropper & Mod Color Registry */
(function (root) {
  'use strict';

  var NS = root.DSPLayoutEditor = root.DSPLayoutEditor || {};

  var MOD_PALETTE = [
    '#f5a642', // Amber
    '#3cd08b', // Emerald
    '#c782ff', // Violet
    '#ff6e9c', // Coral Pink
    '#4de6d9', // Teal
    '#f2dc5d', // Gold
    '#ff8b4d', // Orange
    '#7aa8ff'  // Sky
  ];

  var modColorMap = new Map();
  modColorMap.set('vanilla', '#5cd1ff');

  function getModColor(modGuid) {
    var key = modGuid || 'vanilla';
    if (modColorMap.has(key)) return modColorMap.get(key);
    var hash = 0;
    for (var i = 0; i < key.length; i++) {
      hash = ((hash << 5) - hash + key.charCodeAt(i)) | 0;
    }
    var color = MOD_PALETTE[Math.abs(hash) % MOD_PALETTE.length];
    modColorMap.set(key, color);
    return color;
  }

  function escapeHtml(str) {
    return String(str == null ? '' : str)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  function IconAtlas() {
    this.image = null;
    this.fileName = '';
    this.gridCount = 32;
    this.iconSize = 80;
    this.originBottomLeft = true;
    this.cache = new Map();
    this.canvas = document.createElement('canvas');
    this.ctx = this.canvas.getContext('2d');
    this.listeners = [];
  }

  IconAtlas.prototype.subscribe = function (fn) {
    this.listeners.push(fn);
  };

  IconAtlas.prototype._emit = function () {
    for (var i = 0; i < this.listeners.length; i++) {
      this.listeners[i](this);
    }
  };

  IconAtlas.prototype.configureFromSnapshot = function (iconSet) {
    if (!iconSet) return;
    if (typeof iconSet.gridCount === 'number' && iconSet.gridCount > 0) {
      this.gridCount = iconSet.gridCount;
    }
    if (typeof iconSet.iconSize === 'number' && iconSet.iconSize > 0) {
      this.iconSize = iconSet.iconSize;
    }
    if (typeof iconSet.originBottomLeft === 'boolean') {
      this.originBottomLeft = iconSet.originBottomLeft;
    } else {
      this.originBottomLeft = true;
    }
    this.cache.clear();
    this._emit();
  };

  IconAtlas.prototype.setOriginBottomLeft = function (flag) {
    this.originBottomLeft = !!flag;
    this.cache.clear();
    this._emit();
  };

  IconAtlas.prototype.loadFile = function (file) {
    var self = this;
    return new Promise(function (resolve, reject) {
      var reader = new FileReader();
      reader.onload = function (ev) {
        var img = new Image();
        img.onload = function () {
          self.image = img;
          self.fileName = file.name || 'layout-iconset.png';
          // Auto-check iconSize consistency if snapshot gridCount divides image cleanly
          if (self.gridCount > 0 && img.width > 0) {
            var derived = Math.round(img.width / self.gridCount);
            if (derived > 0 && derived * self.gridCount === img.width) {
              self.iconSize = derived;
            }
          }
          self.cache.clear();
          self._emit();
          resolve(self);
        };
        img.onerror = function () {
          reject(new Error('无法解码图标图集 PNG 图片'));
        };
        img.src = ev.target.result;
      };
      reader.onerror = function () {
        reject(new Error('读取图集文件失败'));
      };
      reader.readAsDataURL(file);
    });
  };

  IconAtlas.prototype.isLoaded = function () {
    return !!this.image;
  };

  IconAtlas.prototype.getIconDataUrl = function (iconIndex) {
    if (!this.image) return null;
    if (typeof iconIndex !== 'number' || iconIndex < 0) return null;
    var maxSlots = this.gridCount * this.gridCount;
    if (iconIndex >= maxSlots) return null;

    if (this.cache.has(iconIndex)) {
      return this.cache.get(iconIndex);
    }

    var col = iconIndex % this.gridCount;
    var rawRow = Math.floor(iconIndex / this.gridCount);
    var row = this.originBottomLeft ? (this.gridCount - 1 - rawRow) : rawRow;

    var sx = col * this.iconSize;
    var sy = row * this.iconSize;
    var sw = this.iconSize;
    var sh = this.iconSize;

    if (sx + sw > this.image.width || sy + sh > this.image.height || sx < 0 || sy < 0) {
      return null;
    }

    this.canvas.width = sw;
    this.canvas.height = sh;
    this.ctx.clearRect(0, 0, sw, sh);
    this.ctx.drawImage(this.image, sx, sy, sw, sh, 0, 0, sw, sh);

    var url = this.canvas.toDataURL('image/png');
    this.cache.set(iconIndex, url);
    return url;
  };

  IconAtlas.prototype.renderIconHtml = function (entry, opts) {
    opts = opts || {};
    var url = (entry && typeof entry.iconIndex === 'number' && entry.iconIndex > 0)
      ? this.getIconDataUrl(entry.iconIndex)
      : null;

    if (url) {
      var cls = opts.imgClass || 'cell-icon-img';
      return '<img class="' + cls + '" src="' + url + '" alt="' + escapeHtml(entry.name || entry.id) + '" draggable="false">';
    }

    var shortName = (entry && entry.name) ? String(entry.name) : ('#' + (entry ? entry.id : '?'));
    var idText = entry && entry.id != null ? String(entry.id) : '';
    var accent = getModColor(entry ? entry.sourceModGuid : 'vanilla');
    if (opts.compact) {
      return (
        '<div class="cell-fallback" style="border-top:2px solid ' + accent + ';">' +
        '<span class="cell-fallback-id">' + escapeHtml(idText) + '</span>' +
        '</div>'
      );
    }
    return (
      '<div class="cell-fallback">' +
      '<span class="cell-fallback-id" style="color:' + accent + ';">' + escapeHtml(idText) + '</span>' +
      '<span class="cell-fallback-name">' + escapeHtml(shortName) + '</span>' +
      '</div>'
    );
  };

  NS.IconAtlas = IconAtlas;
  NS.getModColor = getModColor;
  NS.escapeHtml = escapeHtml;
})(window);
