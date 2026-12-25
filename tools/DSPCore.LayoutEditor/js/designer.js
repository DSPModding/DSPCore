/* UI snapshots have their own undo history: proto exports never include window text. */
(function (NS) {
  'use strict';
  const format = 'dspcore-ui-v1';
  const copy = obj => JSON.parse(JSON.stringify(obj));
  const esc = NS.escapeHtml;
  const labels = {window:'窗口', label:'文本', input:'输入框', button:'按钮', panel:'面板', image:'图片', slider:'滑条', toggle:'复选框', dropdown:'下拉框'};
  const alignments = ['左上','上中','右上','左中','居中','右中','左下','下中','右下'];
  const rect = ['x','y','w','h'];
  const anchors = ['left','bottom','right','top','pivotX','pivotY'];
  const group = ['padLeft','padTop','padRight','padBottom','gapX','gapY','cellW','cellH'];
  const attr = k => rect.includes(k) ? 'rect' : anchors.includes(k) ? 'anchors' : group.includes(k) ? 'layout' : k === 'key' ? 'text' : k;
  function set(n,k,v) {
    n[k] = v;
    if (!n.fields.includes(attr(k))) n.fields.push(attr(k));
  }
  function node(kind,id,parent) {
    const root = kind === 'window';
    return {kind,id,parent,name:id,created:!root,visible:true,driven:false,fields:root ? ['rect'] : [],
      x:root ? 0 : 24,y:root ? 0 : 54,w:root ? 640 : 160,h:root ? 420 : 34,
      left:0,right:0,top:1,bottom:1,pivotX:0,pivotY:1,font:16,align:4,
      text:kind === 'label' || kind === 'button' ? labels[kind] : '', key:'',placeholder:'',
      color:kind === 'panel' || kind === 'input' ? '#224461ff' : '#eeffffff'};
  }
  function validate(panel) {
    if (!panel || typeof panel.owner !== 'string' || !panel.owner.trim() || typeof panel.id !== 'string' || !panel.id.trim() ||
        !Array.isArray(panel.nodes) || !panel.nodes.length || panel.nodes.length > 4096) throw Error('面板缺少来源、编号或控件，单面板上限 4096 个控件');
    const depth = new Map();
    for (const n of panel.nodes) {
      if (!n || !Object.hasOwn(labels,n.kind) || typeof n.id !== 'string' || !n.id.trim() || depth.has(n.id) || !Array.isArray(n.fields)) throw Error('控件类型、编号或属性列表无效');
      if (!depth.size ? n.id !== '$' || n.kind !== 'window' || n.created : !depth.has(n.parent) || depth.get(n.parent) >= 64) throw Error('父子层级无效：' + n.id);
      depth.set(n.id,n.id === '$' ? 0 : depth.get(n.parent)+1);
      if (!rect.concat(anchors).every(k => Number.isFinite(n[k])) || Math.abs(n.x)>100000 || Math.abs(n.y)>100000 ||
          n.w<0 || n.h<0 || n.w>32768 || n.h>32768 || anchors.some(k => n[k]<0 || n[k]>1) || n.left>n.right || n.bottom>n.top) throw Error('位置、尺寸或锚点越界：' + n.id);
      if ((n.color || n.fields.includes('color')) && !/^#[0-9a-f]{6}([0-9a-f]{2})?$/i.test(n.color)) throw Error('颜色请填写 #RRGGBB 或 #RRGGBBAA');
      if (n.created && (n.id.includes('/') || !['label','button','input','panel'].includes(n.kind))) throw Error('新增控件编号或类型无效：' + n.id);
    }
  }
  function download(name,text) {
    const a = document.createElement('a');
    a.href = URL.createObjectURL(new Blob([text],{type:'text/plain;charset=utf-8'}));
    a.download = name;
    a.click();
    setTimeout(() => URL.revokeObjectURL(a.href), 1000);
  }
  class Designer {
    constructor(host, toast, refresh) {
      this.toast = toast;
      this.refresh = refresh;
      this.el = selector => host.querySelector(selector);
      this.panels = [];
      this.index = 0;
      this.selection = new Set();
      this.history = new Map();
      host.innerHTML = `<div class="ui-workbench">
        <div class="tech-toolbar"><div class="tech-toolbar-group">
          <button class="btn" data-ui="new">新建窗口</button><button class="btn" data-ui="load">载入 UI 快照</button>
          <select class="select" id="ui-panel" aria-label="模组和窗口"></select>
          <select class="select" id="ui-page" aria-label="聚焦页面或容器"></select>
          <select class="select" id="ui-zoom" aria-label="预览比例">${[25,50,75,100,125,150,200].map(v => `<option ${v===100?'selected':''} value="${v}">${v}%</option>`).join('')}</select>
          <select class="select" id="ui-screen" aria-label="分辨率"><option value="0">适合面板</option><option>1280×720</option><option>1920×1080</option><option>2560×1440</option></select>
          <select class="select" id="ui-language" aria-label="翻译预览"></select>
          <label><input id="ui-snap" type="checkbox" checked> 8px 吸附</label><label><input id="ui-preview" type="checkbox"> 预览</label>
        </div><div class="tech-toolbar-group"><button class="btn" data-ui="reset">恢复原布局</button><button class="btn" data-ui="cs">导出 C#</button><button class="btn btn-primary" data-ui="json">导出 UI JSON</button></div></div>
        <div class="ui-columns"><div class="ui-side"><h3>控件层级</h3><div class="tech-toolbar-group">
          <select id="ui-kind" class="select"><option value="label">文本</option><option value="button">按钮</option><option value="input">输入框</option><option value="panel">面板</option></select>
          <button class="btn" data-ui="add">新增</button><button class="btn" data-ui="clone">复制</button><button class="btn" data-ui="delete">删除</button>
        </div><p>按住 Ctrl 或 Shift 多选。拖右下角缩放。</p><div id="ui-tree"></div></div>
        <div id="ui-view"><div id="ui-sheet"></div></div>
        <div class="ui-side"><h3>属性</h3><div id="ui-props"></div></div></div></div>`;
      const el = this.el;
      el('#ui-panel').onchange = e => this.selectPanel(+e.target.value);
      for (const s of ['#ui-zoom','#ui-screen','#ui-preview','#ui-language','#ui-page']) el(s).onchange = () => this.draw();
      host.addEventListener('click', e => {
        const btn = e.target.closest('[data-ui]');
        if (btn) this.action(btn.dataset.ui);
        const row = e.target.closest('[data-row]');
        if (row) { this.select(row.dataset.row,e); this.draw(); }
      });
      el('#ui-props').onchange = e => this.change(e.target);
      el('#ui-view').onpointerdown = e => this.startDrag(e);
      this.load({format,panels:[{owner:'com.example.mod',id:'production',nodes:[
        {...node('window','$',''),text:'生产设置',fields:['rect','text']},
        {...node('input','rate','$'),x:224,y:104,placeholder:'生产倍率'},
        {...node('button','apply','$'),x:224,y:304,text:'应用设置'}]}]},false);
    }
    get panel() { return this.panels[this.index]; }
    get state() { return this.history.get(this.index); }
    get selected() { return this.panel.nodes.filter(n => this.selection.has(n.id)); }
    changedCount() {
      const base = new Map(this.state.initial.nodes.map(n => [n.id,JSON.stringify(n)]));
      let count = 0;
      for (const n of this.panel.nodes) {
        if (base.get(n.id) !== JSON.stringify(n)) count++;
        base.delete(n.id);
      }
      return count + base.size;
    }
    get scale() { return +this.el('#ui-zoom').value / 100; }
    get preview() { return this.el('#ui-preview').checked; }
    load(data,notify=true) {
      if (data.format !== format || !Array.isArray(data.panels) || !data.panels.length) throw Error('没有可编辑的窗口，请先在游戏创建窗口或登记面板再导出');
      const invalid = [];
      const valid = data.panels.filter(p => {
        try { validate(p); return true; }
        catch (e) { invalid.push(e.message); return false; }
      });
      if (!valid.length) throw Error(invalid[0]);
      if (invalid.length) this.toast(`跳过 ${invalid.length} 个无效面板：${invalid[0]}`, 'warn');
      if (notify && [...this.history.values()].some(h => h.undo.length) && !confirm('载入快照将替换当前 UI 设计，继续？')) return;
      this.sprites = new Map();
      this.translations = new Map();
      for (const asset of Array.isArray(data.assets) ? data.assets : []) {
        if (!asset || typeof asset.value !== 'string') continue;
        if (asset.language) {
          if (!this.translations.has(asset.language)) this.translations.set(asset.language,new Map());
          this.translations.get(asset.language).set(asset.key,asset.value);
        } else if (asset.value.length < 100000 && /^iVBORw0KGgo[A-Za-z0-9+/=]+$/.test(asset.value)) this.sprites.set(asset.key,asset.value);
      }
      this.el('#ui-language').replaceChildren(new Option('原始文本',''),...[...this.translations.keys()].map(l => new Option(l,l)));
      this.panels = valid;
      this.history.clear();
      this.selectPanel(0,notify);
    }
    selectPanel(i,notify=true) {
      this.index = i;
      if (!this.state) this.history.set(i,{undo:[],redo:[],initial:copy(this.panel)});
      this.selection = new Set(['$']);
      this.el('#ui-panel').replaceChildren(...this.panels.map((p,i) => new Option(p.owner + ' / ' + p.id, i)));
      this.el('#ui-panel').value = i;
      this.el('#ui-preview').checked = false;
      this.el('#ui-page').value = '';
      if (notify) this.refresh();
    }
    commit(before) {
      try { validate(this.panel); }
      catch (e) { this.panels[this.index] = before; this.toast(e.message,'error'); this.draw(); return; }
      if (JSON.stringify(before) === JSON.stringify(this.panel)) return this.draw();
      this.state.undo.push(before);
      if (this.state.undo.length > 40) this.state.undo.shift();
      this.state.redo = [];
      this.refresh();
    }
    step(redo) {
      const from = redo ? this.state.redo : this.state.undo;
      if (!from.length) return;
      (redo ? this.state.undo : this.state.redo).push(this.panel);
      this.panels[this.index] = from.pop();
      this.selection.clear();
      this.refresh();
    }
    select(id,e) {
      if (e.ctrlKey || e.shiftKey || e.metaKey) {
        if (!this.selection.delete(id)) this.selection.add(id);
      } else this.selection = new Set([id]);
    }
    static generateCSharp(json) {
      const literal = json.replace(/"/g,'""');
      return `// Call UiLayoutOverrides.ApplyUiLayout(window) after creating the window.
internal static class UiLayoutOverrides
{
    internal static System.Collections.Generic.IReadOnlyDictionary<string, UnityEngine.RectTransform> ApplyUiLayout(DSPCore.UiWindow window)
        => DSPCore.Ui.ApplyLayout(window, @"${literal}");
}
`;
    }
    export(cs) {
      validate(this.panel);
      const json = JSON.stringify({format,panels:[this.panel]});
      if (new Blob([json]).size > 8388608) return this.toast('面板 JSON 超过 8 MiB，请拆分','error');
      if (!cs) return download('ui-layout.json',json);
      download('ApplyUiLayout.cs', Designer.generateCSharp(json));
    }
    action(action) {
      if (action === 'load') return document.getElementById('btnLoadSnapshot').click();
      if (action === 'json' || action === 'cs') return this.export(action === 'cs');
      if (action === 'new') {
        const owner = prompt('模组 GUID',this.panel.owner)?.trim();
        if (!owner) return;
        const id = prompt('窗口稳定编号')?.trim();
        if (!id) return;
        if (this.panels.some(p => p.owner===owner && p.id===id)) return this.toast('窗口编号重复','error');
        this.panels.push({id,owner,nodes:[node('window','$','')]});
        return this.selectPanel(this.panels.length-1);
      }
      const list = this.panel.nodes, chosen = this.selected, n = chosen[0];
      const before = copy(this.panel);
      if (action === 'reset') this.panels[this.index] = copy(this.state.initial);
      if (action === 'add' || action === 'clone') {
        if (action === 'clone' && (!n || !['label','button','input','panel'].includes(n.kind))) return this.toast('选择文本、按钮、输入框或面板进行复制');
        const kind = action === 'clone' ? n.kind : this.el('#ui-kind').value;
        const id = prompt('控件稳定编号',kind + '-' + list.length)?.trim();
        if (!id) return;
        if (id.includes('/') || list.some(x => x.id===id)) return this.toast('编号重复或包含 /','error');
        const parent = n && ['panel','window'].includes(n.kind) ? n : list[0];
        const item = node(kind,id,parent.id);
        if (parent.layout) item.driven = true;
        if (action === 'clone') {
          for (const k of ['x','y','w','h','parent','align','text','placeholder','color','key','font']) item[k]=n[k];
          item.driven = !!list.find(x => x.id === item.parent)?.layout;
          item.x += 16; item.y += 16;
        }
        list.push(item);
        this.selection = new Set([id]);
      }
      if (action === 'delete') {
        if (!chosen.length || chosen.some(n => !n.created)) return this.toast('已有业务控件请取消“显示”，仅新建控件可删除');
        const remove = new Set(this.selection);
        for (const x of list) if (remove.has(x.parent)) remove.add(x.id);
        this.panel.nodes = list.filter(x => !remove.has(x.id));
        this.selection.clear();
      }
      if (action === 'align' || action === 'space') {
        if (!n || chosen.some(x => x.parent!==n.parent || x.driven)) return this.toast('请选同一父级下的自由布局控件');
        chosen.sort((a,b) => a.y-b.y);
        const gap = (chosen.at(-1).y+chosen.at(-1).h-chosen[0].y-chosen.reduce((s,x)=>s+x.h,0))/(chosen.length-1);
        let y = chosen[0].y;
        for (const x of chosen) {
          if (action === 'align') set(x,'x',n.x);
          else { set(x,'y',y); y += x.h + gap; }
        }
      }
      this.commit(before);
    }
    change(input) {
      const k = input.dataset.field;
      if (!k) return;
      if (!input.checkValidity()) { input.reportValidity(); return; }
      const before = copy(this.panel), n = this.selected[0];
      if (!n) return;
      const value = input.type === 'checkbox' ? input.checked : input.type === 'number' || k === 'align' ? Number(input.value) : input.value;
      if (k === 'parent') {
        const parent = this.panel.nodes.find(x => x.id === value);
        if (!parent) return;
        n.parent = parent.id;
        n.driven = !!parent.layout;
      } else set(n,k,value);
      this.commit(before);
    }
    startDrag(e) {
      if (this.preview || e.button !== 0) return;
      const dom = e.target.closest('[data-node]');
      if (!dom) { this.selection.clear(); this.draw(); return; }
      const id = dom.dataset.node;
      if (e.ctrlKey || e.shiftKey || e.metaKey || !this.selection.has(id)) this.select(id,e);
      const resize = e.target.matches('.ui-grip');
      this.draw();
      const targets = this.selected.filter(n => !n.driven && (resize ? n.id===id : n.id!=='$' && (n.parent==='$' || !this.selection.has(n.parent))));
      if (!targets.length || !this.selection.has(id)) return;
      const view = this.el('#ui-view'), start = copy(this.panel), initial = targets.map(copy), scale = this.scale;
      const snap = this.el('#ui-snap').checked ? 8 : 1;
      const siblings = this.panel.nodes.filter(n => n.parent===targets[0].parent && !this.selection.has(n.id));
      const round = x => Math.round(x/snap)*snap;
      view.setPointerCapture(e.pointerId);
      view.onpointermove = ev => {
        const dx = (ev.clientX-e.clientX)/scale, dy = (ev.clientY-e.clientY)/scale;
        if (Math.abs(dx)+Math.abs(dy) < 1) return;
        this.guides = [];
        targets.forEach((n,i) => {
          const o = initial[i];
          if (resize) { set(n,'w',Math.max(1,round(o.w+dx))); set(n,'h',Math.max(1,round(o.h+dy))); }
          else {
            set(n,'x',round(o.x+dx)); set(n,'y',round(o.y+dy));
            if (i === 0) for (const axis of ['x','y']) {
              const other = siblings.find(s => Math.abs(s[axis]-n[axis]) < 3);
              if (other) {
                if (snap > 1 && targets.length === 1) n[axis] = other[axis];
                this.guides.push({axis,parent:n.parent,pos:other[axis]});
              }
            }
          }
        });
        this.canvas();
      };
      view.onpointercancel = () => { this.guides = []; view.onpointermove = view.onlostpointercapture = view.onpointercancel = null; this.panels[this.index] = start; this.draw(); };
      view.onlostpointercapture = () => { this.guides = []; view.onpointermove = view.onlostpointercapture = view.onpointercancel = null; this.commit(start); };
    }
    render() { this.draw(); }
    draw() {
      const page = this.el('#ui-page'), previous = page.value;
      const parents = new Set(this.panel.nodes.map(n => n.parent));
      const containers = this.panel.nodes.filter(n => n.id !== '$' && parents.has(n.id));
      page.replaceChildren(new Option('全部页面',''),...containers.map(n => new Option(n.name + ' · ' + n.id,n.id)));
      if (containers.some(n => n.id === previous)) page.value = previous;
      const depths = new Map();
      this.el('#ui-tree').innerHTML = this.panel.nodes.map(n => {
        const depth = (depths.get(n.parent) ?? -1)+1;
        depths.set(n.id,depth);
        return `<button class="ui-row ${this.selection.has(n.id)?'picked':''}" data-row="${esc(n.id)}" style="padding-left:${6+depth*12}px" title="${esc(n.id)}">${n.visible?'':'○ '}${labels[n.kind]} · ${esc(n.name || n.id)}</button>`;
      }).join('');
      this.canvas();
      this.properties();
    }
    canvas() {
      const page = this.el('#ui-sheet'), root = this.panel.nodes[0], elements = new Map();
      const language = this.translations.get(this.el('#ui-language').value);
      const layouts = new Map();
      const branch = this.el('#ui-page').value;
      const path = new Set(), subtree = new Set();
      if (branch) {
        const parents = new Map(this.panel.nodes.map(n => [n.id,n.parent]));
        for (let id = branch; id && id !== '$'; id = parents.get(id)) path.add(id);
      }
      const [w,h] = this.el('#ui-screen').value.split('×').map(Number);
      page.style.width = (w || root.w)+'px'; page.style.height = (h || root.h)+'px';
      page.style.transform = `scale(${this.scale})`;
      page.replaceChildren();
      for (const n of this.panel.nodes) {
        if (branch) {
          if (n.id === branch || subtree.has(n.parent)) subtree.add(n.id);
          if (n.id !== '$' && !subtree.has(n.id) && !path.has(n.id)) continue;
        }
        const box = document.createElement('div');
        box.dataset.node = n.id;
        box.className = 'ui-box ui-' + n.kind + (this.selection.has(n.id) && !this.preview ? ' picked' : '');
        const style = box.style;
        const isRoot = n.id === '$';
        let {x,y,w:width,h:height} = n;
        const layout = layouts.get(n.parent);
        if (layout && n.visible) {
          const p = layout.parent;
          x = p.padLeft; y = p.padTop;
          if (p.layout === 'grid') {
            width = p.cellW; height = p.cellH;
            const cols = Math.max(1,Math.floor((p.w-p.padLeft-p.padRight+p.gapX)/Math.max(1,width+p.gapX)));
            x += (layout.index%cols)*(width+p.gapX);
            y += Math.floor(layout.index/cols)*(height+p.gapY);
            layout.index++;
          } else if (p.layout === 'row') { x += layout.offset; layout.offset += width+p.gapX; }
          else { y += layout.offset; layout.offset += height+p.gapX; }
        }
        if (n.layout && n.fields.includes('layout')) layouts.set(n.id,{parent:n,offset:0,index:0});
        style.left = (isRoot ? w ? (w-n.w)/2 : 0 : x)+'px';
        style.top = (isRoot ? h ? (h-n.h)/2 : 0 : y)+'px';
        style.width = width+'px'; style.height = height+'px';
        if (!isRoot && !n.visible && !path.has(n.id)) {
          if (this.preview) style.display = 'none'; else style.opacity = '.35';
        }
        if (n.color) style[n.kind==='label' || n.kind==='button' && n.created ? 'color':'backgroundColor'] = n.color;
        if (this.sprites.has(n.asset)) {
          style.backgroundImage = 'url(data:image/png;base64,' + this.sprites.get(n.asset) + ')';
          style.backgroundSize = '100% 100%';
        }
        if (n.font) style.fontSize = n.font+'px';
        const positions = ['flex-start','center','flex-end'];
        style.justifyContent = positions[n.align%3]; style.alignItems = positions[Math.floor(n.align/3)];
        const caption = document.createElement('span');
        if (isRoot) caption.className = 'ui-title';
        caption.textContent = isRoot && this.panel.nodes.some(c => c.name === 'title-text') ? '' : language?.get(n.key) ?? (n.text || n.placeholder || (this.preview || this.sprites.has(n.asset) ? '' : n.sprite || ''));
        box.append(caption);
        if (this.selection.has(n.id) && !this.preview && !n.driven) {
          const handle = document.createElement('i'); handle.className = 'ui-grip'; box.append(handle);
        }
        (elements.get(n.parent) || page).append(box);
        elements.set(n.id,box);
      }
      for (const g of this.guides || []) {
        const line = document.createElement('i');
        line.className = 'ui-guide guide-' + g.axis;
        line.style[g.axis === 'x' ? 'left' : 'top'] = g.pos + 'px';
        elements.get(g.parent)?.append(line);
      }
    }
    properties() {
      const props = this.el('#ui-props'), list = this.selected;
      if (list.length !== 1) {
        props.innerHTML = list.length ? `<p>已选 ${list.length} 项</p><button class="btn" data-ui="align">左对齐</button> <button class="btn" data-ui="space">纵向等距</button>` : '在画布或层级中选择控件';
        return;
      }
      const n = list[0];
      const input = (k,label,type='text',options='') => `<label>${label}<input class="input" type="${type}" data-field="${k}" value="${esc(n[k])}" ${options}></label>`;
      const num = (k,label,min=-100000,max=100000,step='any') => input(k,label,'number',`required min="${min}" max="${max}" step="${step}"`);
      let html = `<p>${labels[n.kind]} · ${esc(n.id)}</p>`;
      if (n.created) {
        const parents = this.panel.nodes.slice(0,this.panel.nodes.indexOf(n)).filter(x => ['window','panel'].includes(x.kind));
        html += '<label>父级<select class="select" data-field="parent">' + parents.map(p => `<option value="${esc(p.id)}" ${p.id===n.parent?'selected':''}>${esc(p.name)}</option>`).join('') + '</select></label>';
      }
      if (n.id !== '$') html += input('visible','显示','checkbox',n.visible?'checked':'');
      if (n.driven) html += '<p>由 Unity 布局组件控制，请调整父级布局。</p>';
      else {
        if (n.id !== '$') html += num('x','X') + num('y','Y');
        html += num('w','宽度',0,32768)+num('h','高度',0,32768);
        if (n.id !== '$') html += '<details><summary>锚点与轴心</summary>'+anchors.map((k,i)=>num(k,['左','下','右','上','轴心 X','轴心 Y'][i],0,1)).join('')+'</details>';
      }
      if (n.kind === 'window') html += this.panel.nodes.some(c => c.name === 'title-text') ? '<p>在 title-text 子控件中编辑窗口标题。</p>' : input('text','窗口标题');
      if (n.kind === 'label' || n.created && n.kind === 'button') {
        html += `<label>文本<textarea class="input" data-field="text">${esc(n.text)}</textarea></label>` + input('key','翻译键') + num('font','字号',1,512,1);
        html += '<label>对齐<select class="select" data-field="align">'+alignments.map((a,i)=>`<option value="${i}" ${i===n.align?'selected':''}>${a}</option>`).join('')+'</select></label>';
      }
      if (n.kind === 'input') html += input('placeholder','占位提示') + (n.created ? input('text','初始值') : '保留玩家输入');
      if (n.color) html += input('color','颜色');
      if (n.layout) html += '<h4>自动布局 · ' + esc(n.layout) + '</h4>'+group.slice(0,n.layout==='grid'?8:5).map((k,i)=>num(k,['左边距','上边距','右边距','下边距','间距','纵间距','格宽','格高'][i],i>=6?0:-32768,32768,i<4?1:'any')).join('');
      props.innerHTML = html;
    }
  }
  NS.Designer = Designer;
})(window.DSPLayoutEditor);
