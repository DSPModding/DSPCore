/* Read-only project index. Source locations are hints, never executable input. */
(function (NS) {
  'use strict';
  const kinds = {items:'物品', recipes:'配方', techs:'科技', signals:'信号'};
  const esc = NS.escapeHtml;
  const key = (kind, id) => kind + ':' + id;
  const table = /(?:^|\/)(items|recipes|techs|signals)(_mod|_vanilla)?\.json$/i;
  const eligible = path => !/(^|\/)(bin|obj|node_modules|\.git|\.codex|packages|vendor)\//i.test(path) && (/\.cs$/i.test(path) || table.test(path));
  const maxFile = 8 * 1024 * 1024;

  async function github(url, branch, read) {
    const match = /^https:\/\/github\.com\/([\w.-]+)\/([\w.-]+?)\/?$/.exec(url.replace(/\.git$/, ''));
    if (!match || match.slice(1).some(s => /^\.+$/.test(s))) throw Error('请输入 https://github.com/作者/仓库');
    const repo = match[1] + '/' + match[2];
    async function get(url) {
      const response = await fetch(url, {credentials:'omit', referrerPolicy:'no-referrer', signal:AbortSignal.timeout(30000)});
      if (!response.ok) throw Error('GitHub HTTP ' + response.status + '，请核对公开仓库、分支或改用本地目录');
      return response;
    }
    const api = 'https://api.github.com/repos/' + repo;
    const commit = await (await get(api + '/commits/' + encodeURIComponent(branch || 'HEAD'))).json();
    const tree = await (await get(api + '/git/trees/' + commit.sha + '?recursive=1')).json();
    if (tree.truncated) throw Error('GitHub 文件树不完整，请选择本地目录');
    const paths = tree.tree.filter(f => f.type === 'blob' && eligible(f.path));
    if (paths.length > 1200 || paths.reduce((sum,f) => sum + f.size, 0) > 48 * 1024 * 1024) throw Error('仓库过大，请改选本地子目录');
    let next = 0;
    await Promise.all(Array.from({length:4}, async () => {
      while (next < paths.length) {
        const f = paths[next++];
        const raw = 'https://raw.githubusercontent.com/' + repo + '/' + commit.sha + '/' + f.path.split('/').map(encodeURIComponent).join('/');
        await read(f.path, f.size, async () => (await get(raw)).text());
      }
    }));
  }

  async function scan(source) {
    const files = [], constants = new Map(), plugins = new Set(), hits = new Map();
    let bytes = 0;
    async function read(path, size, load) {
      if (!eligible(path)) return;
      if (size > maxFile || (bytes += size) > 48 * 1024 * 1024) throw Error('文件过大，请缩小目录：' + path);
      let text = (await load()).replace(/^\uFEFF/, '');
      if (!table.test(path)) {
        text = text.replace(/\/\*[\s\S]*?\*\/|\/\/[^\n]*|"(?:\\.|[^"\\])*"/g, s => s.startsWith('/') ? s.replace(/[^\n]/g,' ') : s);
        for (const m of text.matchAll(/\bconst\s+(?:int|string)\s+(\w+)\s*=\s*(\d+|"[^"\r\n]+")\s*;/g)) {
          const value = m[2].replace(/"/g,'');
          constants.set(m[1], constants.has(m[1]) && constants.get(m[1]) !== value ? null : value);
        }
      }
      files.push({path,text});
    }
    if (source.url) await github(source.url, source.branch, read);
    else if (source.handle) {
      async function walk(dir, prefix) {
        for await (const child of dir.values()) {
          const name = prefix + child.name;
          if (child.kind === 'directory') {
            if (eligible(name + '/x.cs')) await walk(child, name + '/');
          } else if (eligible(name)) {
            const file = await child.getFile();
            await read(name, file.size, () => file.text());
          }
        }
      }
      await walk(source.handle, '');
    } else for (const file of source.files) await read(file.webkitRelativePath, file.size, () => file.text());
    if (!files.length) throw Error('目录中没有 C# 文件或支持的 JSON 表');
    function resolve(token) { return /^"|^\d+$/.test(token) ? token.replace(/"/g,'') : constants.get(token.split('.').pop()); }
    for (const {path,text} of files) {
      function add(kind, id, line, role) {
        if (!Number.isSafeInteger(id) || id <= 0) return;
        const k = key(kind,id);
        if (!hits.has(k)) hits.set(k, []);
        hits.get(k).push({role, path:path + (line ? ':' + line : '')});
      }
      const type = table.exec(path);
      if (type) {
        let rows;
        try { rows = JSON.parse(text); } catch { throw Error('无法解析 ' + path); }
        if (!Array.isArray(rows)) continue;
        const role = type[2] ? (type[2].toLowerCase() === '_vanilla' ? '修改' : '创建') : '数据表';
        const locations = new Map();
        text.split('\n').forEach((s,i) => {
          for (const m of s.matchAll(/"(?:ID|id)"\s*:\s*(\d+)/g)) locations.set(+m[1],i+1);
        });
        for (const row of rows) {
          const id = Number(row?.ID ?? row?.id);
          add(type[1].toLowerCase(), id, locations.get(id), role);
        }
        continue;
      }
      for (const m of text.matchAll(/\bBepInPlugin\s*\(\s*("[^"\n]+"|[\w.]+)/g)) {
        const guid = resolve(m[1]);
        if (guid) plugins.add(guid);
      }
      const code = text.replace(/"(?:\\.|[^"\\])*"/g, s => s.replace(/[^\n]/g,' '));
      const declarations = /\b(?:(?:Register|Create|Add)(Item|Recipe|Tech|Signal)\s*\(\s*(?:id\s*:\s*)?|new\s+(Item|Recipe|Tech|Signal)Proto\s*(?:\(\s*\))?\s*\{[^{};]{0,800}?\bID\s*=\s*|LDB\.(items|recipes|techs|signals)\.Select\(\s*)([\w.]+)\s*(?=[,)}])/g;
      let offset = 0, line = 1;
      for (const m of code.matchAll(declarations)) {
        line += code.slice(offset,m.index).split('\n').length - 1;
        offset = m.index;
        const kind = m[3] || (m[1] || m[2]).toLowerCase() + 's';
        if (m[3] && !/^\)\s*\.\w+\s*=(?!=)/.test(code.slice(m.index + m[0].length))) continue;
        add(kind, Number(resolve(m[4])), line, m[3] ? '修改' : '创建');
      }
    }
    return {hits, plugins, count:files.length};
  }

  class Projects {
    constructor(host, store, toast) {
      this.store = store;
      this.host = host;
      this.projects = new Map();
      this.manual = new Map();
      this.toast = toast;
      host.innerHTML = `<div class="project-page"><h2>工程管理</h2>
        <div class="tech-toolbar-group"><button class="btn" id="add-local">添加本地工程</button><input hidden type="file" webkitdirectory multiple id="folder">
        <input class="input" id="repo" placeholder="https://github.com/作者/仓库"><input class="input" id="branch" placeholder="分支（默认 HEAD）">
        <button class="btn" id="add-github">添加 GitHub</button><button class="btn" id="base">载入纯原版快照</button><input hidden id="base-file" type="file" accept=".json">
        <button class="btn" id="clear-base">清除原版对照</button></div>
        <p id="progress">仅在当前页面读取源码。混合数据表须配合同版本纯原版快照区分新增与修改。</p><div id="projects"></div>
        <div class="tech-toolbar-group"><select class="select" id="kind">${Object.entries(kinds).map(([k,v]) => `<option value="${k}">${v}</option>`).join('')}</select>
        <select class="select" id="owner"></select><input class="input" id="find" placeholder="名称、编号、文件或修改方"><span id="summary"></span></div>
        <table><thead><tr><th>编号 / 名称</th><th>来源（点击修正）</th><th>修改方 / 候选与源码位置</th></tr></thead><tbody></tbody></table></div>`;
      const el = this.el = s => host.querySelector(s);
      const run = fn => async () => {
        if (this.busy) return;
        this.busy = true;
        el('#progress').textContent = '正在读取…';
        try { await fn(); el('#progress').textContent = '读取结束。所有工程只在本页生效。'; }
        catch (e) { el('#progress').textContent = e.name === 'AbortError' ? '已取消' : e.message; }
        finally { this.busy = false; }
      };
      el('#add-local').onclick = run(async () => {
        if (!window.showDirectoryPicker) return el('#folder').click();
        const handle = await window.showDirectoryPicker({mode:'read'});
        await this.add({handle,name:handle.name});
      });
      el('#folder').onchange = run(async () => {
        const files = Array.from(el('#folder').files);
        el('#folder').value = '';
        if (files.length) await this.add({files,name:files[0].webkitRelativePath.split('/')[0]});
      });
      el('#add-github').onclick = run(() => {
        const url = el('#repo').value.trim(), branch = el('#branch').value.trim();
        if (!url) throw Error('请填写 GitHub 地址');
        return this.add({url,branch,name:url + ' @ ' + (branch || 'HEAD')});
      });
      el('#base').onclick = () => el('#base-file').click();
      el('#base-file').onchange = run(async () => {
        const file = el('#base-file').files[0];
        el('#base-file').value = '';
        if (!file) return;
        const raw = JSON.parse(await file.text());
        if (!raw.gameVersion || !['items','recipes','techs'].every(k => Array.isArray(raw[k]) && raw[k].length)) throw Error('请载入仅启用 DSPCore 导出的原版快照');
        const ids = new Set();
        for (const k in kinds) for (const row of raw[k] || []) {
          if (row.sourceModGuid && !['unknown','vanilla'].includes(row.sourceModGuid)) throw Error('对照文件含其他模组：' + row.sourceModGuid);
          ids.add(key(k,row.id));
        }
        this.base = {ids,version:raw.gameVersion};
        this.update();
      });
      el('#clear-base').onclick = () => { this.base = null; this.update(); };
      el('#kind').onchange = el('#owner').onchange = el('#find').oninput = () => this.rows();
      el('#projects').onclick = e => {
        const btn = e.target.closest('button');
        if (!btn || this.busy) return;
        const guid = btn.dataset.guid;
        if (btn.dataset.remove) { this.projects.delete(guid); this.update(); }
        else {
          const source = this.projects.get(guid).source;
          if (source.files) { toast('请重新选择该文件夹并替换原工程'); el('#folder').click(); }
          else run(() => this.add(source,guid))();
        }
      };
      el('tbody').onclick = e => {
        const btn = e.target.closest('button');
        if (!btn) return;
        if (!this.original.has(btn.dataset.key)) return toast('新增科技请在科技树中编辑');
        const value = prompt('来源 GUID（vanilla 为原版，unknown 为未知，留空恢复自动识别）',btn.textContent);
        if (value === null) return;
        if (value.trim() && !/^[\w.-]+$/.test(value.trim())) return toast('无效的来源 GUID','error');
        if (value.trim()) this.manual.set(btn.dataset.key,value.trim()); else this.manual.delete(btn.dataset.key);
        this.update();
      };
      store.subscribe((s,reason) => {
        if (reason === 'load') {
          this.manual.clear();
          this.original = new Map();
          for (const k in kinds) for (const row of s.baseline[k]) this.original.set(key(k,row.id), row.sourceModGuid || 'unknown');
          this.resolve();
        } else if (reason === 'undo' || reason === 'redo') this.apply();
      });
    }
    async add(source, guid) {
      const result = await scan(source);
      if (!guid) {
        guid = prompt('确认此工程的模组 GUID（多插件请按子目录分别添加）',result.plugins.size === 1 ? [...result.plugins][0] : '');
        if (!guid) return;
        guid = guid.trim();
        if (!/^[\w.-]+$/.test(guid) || ['vanilla','unknown','__all__','__modified__'].includes(guid)) throw Error('请填写有效的模组 GUID');
        if (this.projects.has(guid) && !confirm('替换 ' + guid + ' 的工程索引？')) return;
      }
      this.projects.set(guid,{source,...result});
      this.update();
    }
    update() { this.resolve(); this.store._emit('sources'); }
    resolve() {
      const baseline = this.base && this.base.version === this.store.state.gameVersion ? this.base.ids : null;
      this.resolved = new Map();
      for (const [k,original] of this.original) {
        const vanilla = baseline?.has(k);
        const candidates = new Set(), notes = [];
        for (const [guid,p] of this.projects) for (const hit of p.hits.get(k) || []) {
          const role = hit.role === '数据表' && baseline ? (vanilla ? '修改' : '创建') : hit.role;
          if (role === '创建') candidates.add(guid);
          notes.push(guid + ' · ' + role + ' · ' + hit.path);
        }
        let owner = original;
        if (original === 'unknown' || original === 'vanilla') {
          if (vanilla) owner = 'vanilla';
          else if (candidates.size) owner = candidates.size === 1 ? [...candidates][0] : 'unknown';
          else if (baseline) owner = 'unknown';
        }
        if (candidates.size > 1) notes.unshift('来源冲突');
        this.resolved.set(k,{owner:this.manual.get(k) || owner, notes});
      }
      this.apply();
    }
    apply() {
      for (const state of [this.store.baseline,this.store.state]) for (const kind in kinds) for (const row of state[kind]) {
        const data = this.resolved.get(key(kind,row.id));
        if (!data || row.isNew) continue;
        row.sourceModGuid = data.owner;
        row.isVanilla = data.owner === 'vanilla';
      }
    }
    render() {
      const el = this.el;
      el('#projects').innerHTML = (this.base ? `<p>原版 ${esc(this.base.version)} · ${this.base.version === this.store.state.gameVersion ? '已匹配' : '版本不同，未使用'}</p>` : '') +
        [...this.projects].map(([id,p]) => `<p><button class="btn" data-guid="${esc(id)}">重新扫描</button> <button class="btn" data-remove="1" data-guid="${esc(id)}">移除</button> ${esc(id)} · ${esc(p.source.name)} · ${p.count} 文件 · ${p.hits.size} 条</p>`).join('');
      const old = el('#owner').value;
      el('#owner').replaceChildren(new Option('全部来源',''), ...this.store.getAllModGuids().map(m => new Option(m,m)));
      el('#owner').value = old;
      this.rows();
    }
    rows() {
      const el = this.el, kind = el('#kind').value, owner = el('#owner').value, q = el('#find').value.toLowerCase();
      const html = [];
      for (const row of this.store.state[kind]) {
        if (owner && owner !== row.sourceModGuid) continue;
        const k = key(kind,row.id), data = this.resolved.get(k);
        const notes = [...(row.modifiedBy || []).map(m => '运行时修改：' + m), ...(data?.notes || [])];
        if (![row.id,row.name,...notes].join(' ').toLowerCase().includes(q)) continue;
        html.push(`<tr><td>#${esc(row.id)} ${esc(row.name)}</td><td><button class="btn" data-key="${esc(k)}">${esc(row.sourceModGuid)}</button>${this.manual.has(k) ? ' 手动' : ''}</td><td>${notes.map(esc).join('<br>')}</td></tr>`);
      }
      el('#summary').textContent = html.length + ' 项';
      el('tbody').innerHTML = html.join('');
    }
  }
  NS.Projects = Projects;
})(window.DSPLayoutEditor);
