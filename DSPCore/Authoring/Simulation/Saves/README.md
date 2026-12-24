# 存档

Saves 模块让模组把自己的状态保存到 DSPCore 独立的 `.dspcore` 旁路存档里，并在新游戏、读档、删档和自动存档轮换时跟随原版流程处理。它也提供 `mod.GlobalSave.Register(...)` 和 `mod.GlobalSave.RegisterAuto(...)` 入口保存跨存档数据。

## 这个模块带来什么便利

- 你不需要自己 patch `GameSave`、管理旁路文件名、处理自动存档轮换或删档同步。
- 每个模组按 GUID 拥有自己的存档段，导入/导出异常会记录到 Errors，不会要求所有模组共享一个脆弱的二进制布局。
- 注册单个存档的处理器时，模组 GUID 按 UTF-8 编码最多占 1024 字节。超过上限会抛出 `ArgumentException`。
- `IntoOtherSave()` 会在新游戏或当前存档没有本模组数据时调用，减少“上一份存档状态泄漏到另一份存档”的风险。
- 已覆盖的旧 DSPModSave 处理器会桥接进同一套 SaveRegistry，便于迁移。
- 需要让旧的 DSPModSave `.moddsv` 数据在升级后继续可用时，可以按模组选择开启缺失块兜底；`.dspcore` 里已有的数据始终优先。
- `mod.Save.RegisterAuto<TState>(...)` 可以直接创建并保存带 `[CoreSaveField]` 标记的简单状态对象；需要先填默认值或注入依赖时，也可以传入已有实例。
- `mod.GlobalSave.RegisterAuto<TState>(...)` / `mod.GlobalSave.Register(...)` 保存跨存档数据，适合成就统计、全局解锁记录或玩家 profile 级状态；它不是 Config，DSPCore 不提供玩家窗口或编辑 UI。
- tagged block 工具可以让可演进字段按标签读写，未知字段会跳过，降低版本升级成本。

## 功能：自动 schema 保存简单状态

```csharp
private sealed class ExampleState
{
    [CoreSaveField("selected_item"), CoreSaveProtoId(ProtoKind.Item)]
    public int SelectedItemId { get; set; }

    [CoreSaveField("recipes"), CoreSaveProtoKey(ProtoKind.Item), CoreSaveProtoValue(ProtoKind.Recipe)]
    public Dictionary<int, int> RecipesByItem { get; set; } = new();

    [CoreSaveField("counter")]
    public int Counter { get; set; }

    [CoreSaveField("enabled")]
    public bool Enabled = true;
}

private static ExampleState Register(ModContext mod) => mod.Save.RegisterAuto<ExampleState>();
```

`mod.Save.RegisterAuto<TState>(...)` 会用无参构造函数创建状态对象，并注册成存档处理器。导出时写入 schema version 和每个 `[CoreSaveField]` 成员；导入时先恢复注册时的默认值，再按 tag 读取已有字段，缺失字段保持默认值。需要迁移旧版本时传入 `options => { options.Version = 2; options.Migrate = Migrate; }`。已知字段读取失败时仍恢复其他可读字段，但跳过迁移。缺少字段不影响旧档迁移。

字符串保留 `null` 和空串的区别，旧档已写成空串的值仍读为空串。`HashSet` 和 `Dictionary` 字段沿用注册时默认实例的比较器，比较器本身不写入存档。

如果状态对象需要构造参数、依赖注入或注册前先填充默认值，使用实例重载：`mod.Save.RegisterAuto(state)`。

自动存档支持 `bool`、`byte`、`short`、`int`、`long`、`float`、`double`、`string`、枚举，以及由受支持类型组成的一维数组、`List`、`HashSet`、`Dictionary` 和带字段标记的嵌套对象。注册时会拒绝循环引用的类型定义。

### 自动转换存档中的原型编号

`mod.Save.RegisterAuto` 在读入每个已标注的编号时使用本次读档的 `ProtoIds.CurrentRemap` 转换一次。`Migrate` 收到本机编号。无映射时保留原值，缺失字段的默认值也不转换。标注不改变写入格式，沿用原 tag 和类型即可读取旧档。`mod.GlobalSave.RegisterAuto` 始终保留原值。

- 在 `[CoreSaveField]` 成员上加 `[CoreSaveProtoId(ProtoKind.Item)]` 可标注 `int`、`int?` 或由它们组成的一维数组、`List`、`HashSet`，包括这些容器的嵌套组合。嵌套对象在自己的成员上标注。
- 字典分别用 `[CoreSaveProtoKey(...)]` 和 `[CoreSaveProtoValue(...)]` 标注键和值，可只标一侧。两侧支持上述编号类型和集合。物品数量表只标物品键，计数等普通整数照原样读取。类型不匹配、缺少 `[CoreSaveField]` 或原型类别无效时注册失败。
- 字典的 `null` 键、重复键和 `HashSet` 的重复元素会使该字段读取失败，其他字段仍可恢复，并跳过 `Migrate`。空字符串键合法。若转换导致键或集合元素碰撞，或映射表无法解析已标注的受管编号，DSPCore 会抛出 `SaveImportRejectedException` 拒绝本次读档。

## 功能：保存跨存档全局数据

跨存档数据也可以用 `[CoreSaveField]` 或读写回调保存。数据写入 BepInEx config 下的 `DSPCore/GlobalSaves.dspcore`，不会跟随某一个游戏存档轮换或删除。

```csharp
private sealed class GlobalState
{
    [CoreSaveField("total_runs")]
    public int TotalRuns { get; set; }
}

private static GlobalState RegisterGlobal(ModContext mod) => mod.GlobalSave.RegisterAuto<GlobalState>(
    options => options.Initialize = state => state.TotalRuns = 0);
```

委托写法：

```csharp
mod.GlobalSave.Register(
    export: writer => writer.Write(totalRuns),
    import: reader => totalRuns = reader.ReadInt32(),
    initialize: () => totalRuns = 0);
```

DSPCore 在启动时导入全局数据。稍后注册时，框架会立即导入已有数据或执行初始化回调。复用现有对象时可调用 `mod.GlobalSave.Register(state.Export, state.Import, state.Initialize)`。导入或初始化期间的保存请求会合并到整批导入结束后执行，导出期间的重复请求会被忽略。插件销毁时会自动保存一次，调用 `DspCore.SaveGlobal()` 可请求立即写入所有模组的全局数据。GlobalSaves 不提供玩家窗口，可通过模组或 DSPCore 日志排查问题。

## 注册存档回调

`mod.Save.Register(export, import)` 直接接收读写方法，无需实现接口或创建额外的状态类。第三个参数可以传入无参重置方法，用于清除上一份存档的状态。需要指定加载阶段或导入旧存档时，第三个参数改用 `configure`，在其中设置 `SaveOptions.IntoOtherSave`。

```csharp
mod.Save.Register(
    export: writer => writer.Write(counter),
    import: reader => counter = reader.ReadInt32(),
    reset: () => counter = 0);
```

已有读写方法时，在启动或功能注册阶段直接传入方法。自动存档用 `options.IntoOtherSave = state => ...` 接收已恢复默认值的状态对象。

```csharp
mod.Save.Register(state.Export, state.Import, state.IntoOtherSave);
```

`CoreLoadOrder.Preload` 会在游戏主要加载流程前导入，`CoreLoadOrder.Postload` 会在主要加载流程后导入。多数普通模组状态使用 `Postload`。

每个模组在 `mod.Save` 和 `mod.GlobalSave` 下各有一个处理器。对同一作用域再次调用 `Register` 或 `RegisterAuto` 会替换原处理器，并记录包含模组和作用域的 `Save.HandlerReplaced` 警告。`mod.Save.Remove()` 只注销本模组的每存档处理器，成功返回 `true`，重复移除返回 `false`。全局处理器和 `mod.Save.OnProtoIdsRemapped(...)` 回调保持有效。同一模组可以多次订阅，即使传入同一方法，每个句柄也只取消对应的一次订阅。

## 调用后 DSPCore 会怎么处理

- 原版保存成功后，DSPCore 按当前注册的 `modGuid` 重建同名 `.dspcore`，不从被覆盖的旧文件合并未注册模组的独立块。模组成功导出零字节也算有效块，读档时调用 `Import` 而非 `IntoOtherSave`。
- 内置处理器没有数据时省略对应块。未加载工厂的组件、星球系统及尚未匹配的银河和恒星系统记录仍会保存。若没有任何块，DSPCore 不创建侧车，并清除同名旧侧车，自动存档临时槽也遵循此规则。
- 全局保存使用 `DSPCore/GlobalSaves.dspcore`，按 `modGuid` 保存每个全局处理器的数据块；DSPCore 不提供读取或展示二进制内容的玩家 UI。
- 读档前会打开 `.dspcore` 文件并读取 header，然后按 `CoreLoadOrder` 调用对应处理器的 `Import`。
- 如果当前存档没有该模组的数据，DSPCore 会调用该处理器的 `IntoOtherSave()`。
- `GameData.NewGame` 成功后，DSPCore 先执行 `IntoOtherSave()`，再调用 `mod.OnNewGame` 和 `Lifecycle.OnNewGame`。创建失败保留旧存档状态。客机对受保护的握手导入跳过一次重置，主机的延迟数据在本地初始化后应用。
- Preload 处理器在原版导入前执行。原版返回 false 或抛错时跳过 Postload 和 `Lifecycle.OnAfterLoad`。在 `OnBeforeLoad` 中获取的临时状态请在 `Lifecycle.OnLoadFinished` 中释放。单个块的可恢复错误仍按处理器单独回退。
- 自动存档会同步轮换 `_autosave_0`、`_autosave_1`、`_autosave_2`、`_autosave_3` 的 `.dspcore` 文件。
- 删除原版存档时，DSPCore 会删除对应 `.dspcore` 文件。

- 每个 `.dspcore` 文件先写入同目录的临时文件，写完后再替换目标。全局存档会保留暂未注册或本次导出失败的模组上次保存的数据。
- 主存档和侧车先分别写入临时文件。模组处理器导出失败会取消保存，文件替换或轮换失败会尝试回滚并返回失败。两个文件替换之间突然断电仍有风险。即使主存档尾块有效，侧车被锁定、文件头损坏、块重叠或越界也会在读档回调前阻止加载。没有侧车的存档仍可正常读取。

## 强校验：拒绝不兼容的读档

默认情况下，字段损坏只跳过该字段，整块导入抛出 `InvalidDataException` 等普通异常则只重置该模组。只有继续载入会破坏数据时，才显式抛出 `SaveImportRejectedException`。例如，在 Preload 的 `Import` 中读取必需的格式版本：

```csharp
int version;
try { version = reader.ReadInt32(); }
catch (EndOfStreamException ex) { throw new SaveImportRejectedException("缺少格式版本。", ex); }
if (version != 1)
    throw new SaveImportRejectedException("当前模组只支持版本 1，请恢复写入存档的模组版本。");
```

- `ReadBlocks` 的元组和 `SaveField` 重载、`ReadList` 和 `mod.Save.RegisterAuto` 都会传递显式拒绝。可在字段、列表元素、属性 setter、迁移或 `onBlockError` 中抛出，用 `(message, innerException)` 保留原始错误。缺失字段不会调用字段回调，必填项需在读取后自行检查。
- `Lifecycle.OnBeforeLoad` 的订阅者仍会全部收到通知。在此阶段、旧档 `BeforeGameImport` 预读或 Preload 导入时拒绝，都会阻止原版导入。原生或旧档正式导入时显式拒绝，DSPCore 会先调用该处理器的 `IntoOtherSave()` 清理部分状态，再停止剩余导入；预检拒绝不做这种重置。
- Postload 拒绝同样使 `GameSave.LoadCurrentGame` 返回 `false`。拒绝后跳过 `OnProtoIdsRemapped` 和 `OnAfterLoad`，释放读档上下文后调用一次 `OnLoadFinished(false)`。不会回滚已经发生的原版或其他模组副作用，请尽早校验。
- `OnProtoIdsRemapped` 是事后通知，订阅者异常仍逐个隔离，不能否决读档。全局存档不参与游戏读档的拒绝机制。

## 功能：使用 tagged block 保存可演进字段

在写入和读取回调中用相同的稳定标签标识字段。字段增删时，读取端会跳过未知标签。

```csharp
mod.Save.Register(
    writer => writer.WriteBlocks(("Counter", w => w.Write(counter))),
    reader =>
    {
        counter = 0;
        reader.ReadBlocks(("Counter", r => counter = r.ReadInt32()));
    },
    () => counter = 0);
```

需要观察单个字段的读取错误时，使用 `reader.ReadBlocks(fields, onBlockError)`，其中 `fields` 是 `SaveField` 序列。

### 具名字段、历史别名与恢复状态

字段改名但仍保持同一载荷时，用 `SaveField.Read(name, import, params string[] aliases)` 声明当前名称和历史别名：

```csharp
SaveRecoveryStatus status = reader.ReadBlocks(
    SaveField.Read("Counter", r => counter = r.ReadInt32(), "LegacyCounter"),
    SaveField.Read("Settings", r => settings = r.ReadInt32()));
```

- 当前名称优先于别名；别名之间按声明顺序优先，不受文件中块的先后顺序影响。
- 同一字段出现多个匹配块时只应用一次，重复的同名块只保留优先级最高的那一块。
- 字段回调按声明顺序执行，不按文件里的块顺序执行。
- 未知块按自身长度跳过，属于正常版本差异；缺失的声明字段保持调用方当前值。
- 单个块载荷损坏或字段回调抛普通异常只影响该字段，其他字段继续读取；错误可通过 `onBlockError` 回调观察。
- 返回的 `SaveRecoveryStatus` 为 `Complete`（列表结构完整且没有字段失败）、`Partial`（列表被截断或个别字段失败，但仍有字段恢复成功）或 `Failed`（数量无效、列表头损坏或没有任何字段恢复成功）。

### 列表与字节兼容

`writer.WriteList(items, (w, item) => ...)` 与 `reader.ReadList(...)` / `reader.ReadList<T>(...)` 为每个元素写入独立的 `Item` 块和长度边界，格式与 FE3.x 完全一致：

```csharp
writer.WriteList(entries, (w, entry) => w.WriteBlocks(
    ("Id", bw => bw.Write(entry.Id)),
    ("Name", bw => bw.Write(entry.Name))));
List<Entry> restored = reader.ReadList(r =>
{
    int id = 0;
    string name = string.Empty;
    r.ReadBlocks(
        SaveField.Read("Id", f => id = f.ReadInt32()),
        SaveField.Read("Name", f => name = f.ReadString()));
    return new Entry(id, name);
});
```

- 每个元素有独立长度边界；元素回调抛普通异常只跳过该元素，后续元素继续读取；非 `Item` 标签按长度跳过。
- `maximumCount` 默认 1000000；负数或超过上限的元素数量会抛出 `InvalidDataException`，不会按声明数量预分配。
- 可寻址流写入时原位回填每个块的长度；不可寻址流回退到临时缓冲后写出相同字节。
- 所有块统一使用 `Int32 数量 + String tag + Int32 载荷长度 + 载荷字节` 布局，可与 FE3.x 已有存档互相读取。

## 功能：兼容旧 DSPModSave

旧版 DSPModSave 的 `crecheng.DSPModSave.IModCanSave`、`ModSaveSettingsAttribute` 和 `DSPModSavePlugin.AddModSaveManually(...)` 用于兼容旧模组。DSPCore 会把已接管的处理器接入同一套存档流程。新代码使用 `mod.Save.RegisterAuto` 或 `mod.Save.Register(export, import, configure)`。

## 功能：从旧 DSPModSave 文件兜底导入缺失存档块

这是严格选择性开启的能力，只对显式传入 `DspModSaveImport` 的处理器生效。

```csharp
mod.Save.Register(
    export: writer => writer.Write(counter),
    import: reader => counter = reader.ReadInt32(),
    configure: options =>
    {
        options.IntoOtherSave = () => counter = 0;
        options.LegacyDspModSaveImport = new DspModSaveImport(reader => counter = reader.ReadInt32())
        {
            FileKey = "com.example.old-mod-guid"
        };
    });
```

`DspModSaveImport` 的回调收到旧 `.moddsv` 里该模组的原始字节，相当于旧 `IModCanSave.Import` 的入参：旧格式仍由模组自己解析，DSPCore 只负责定位和读取字节。`mod.Save.RegisterAuto(state, ...)` 同样接受 `LegacyDspModSaveImport`。

需要转换原版实体时，可设置 `BeforeGameImport`，在原版导入实体前预读已选中的旧块。正式回调从同一块开头重新读取。预读抛出异常时通常只跳过该块。如果注册存档的模组声明了历史编号规则，即使预读在激活前抛错，DSPCore 也会阻止本次读档。判断依据是注册时的 `modGuid`，与旧块的 `FileKey` 和预读顺序无关。

- 只有当前 `.dspcore` 没有该 `modGuid` 的数据块时，才读取同目录同名 `.moddsv`；原生数据存在时永远以原生为准。
- 原生数据块存在但读取或导入失败时，不会改用旧文件，仍和以前一样记录错误并调用 `IntoOtherSave()`。
- 旧文件里没有该模组条目时，行为与未开启兜底一致，调用 `IntoOtherSave()`。
- 新游戏不读取旧文件；兜底导入成功后，下一次保存会把数据写进 `.dspcore`，此后旧文件不再参与。
- 联机客户端只按本机文件判断：本机没有 `.moddsv` 时行为不变，DSPCore 不会向房主索取该文件。

隔离与上限：

- 旧文件头损坏、版本不支持、键重复或条目超过 4096 时跳过整个旧文件。区间越界只跳过对应块。原生目录损坏时阻止读档。
- 单个块默认上限 8 MB，可用 `MaxBlockBytes` 调整，最大 64 MB；超限只跳过该模组并记录警告。
- 旧块导入回调抛普通异常只影响该模组：记录到 Errors 后回落到 `IntoOtherSave()`。显式拒绝会阻止整次读档。
- 旧键名默认等于注册的模组 GUID；改过 GUID 的模组用 `FileKey` 指定旧键名。

## 这个模块不负责什么

- 不替你设计二进制格式版本；复杂数据仍应自己写版本号或使用 tagged block。
- 不保证旧 DSPModSave 的所有边缘行为完全复刻；兼容目标是把已覆盖处理器桥接进 DSPCore 生命周期。
- 只读取旧 `.moddsv` 文件，不会写回、迁移后清理或删除它。
- 如果 `Import` 抛出异常，DSPCore 会记录错误并调用 `IntoOtherSave()`。请在该回调中清除已写入的部分状态。
- 模组私有数据留在 `.dspcore`。生效的受管原型非空时，DSPCore 把身份快照和 SHA-256 校验值追加到 `.dsv`，原版随后回填包含尾块的总长度。
- 跨存档数据没有配置编辑界面，玩家不应直接修改全局二进制文件。

## 读档前的身份检查

DSPCore 先读 `.dsv` 尾块，缺少尾块才读取 `.dspcore` 的身份记录（兼容 v1）。已识别的尾块损坏、身份缺失、模型段或绑定不兼容都会在 `GameData.Import` 前中止读档。检查覆盖整个快照，旧版可能包含已停用的身份。请按日志中的类型、模组、键和旧编号恢复所需模组。游戏导入方法发生不兼容变化时，DSPCore 会拒绝需要换号的存档。

身份齐全时，DSPCore 在原版查询数据库、检查库存前转换相关编号，按新编号重建统计索引。原版手搓配方和采集物品共用的历史计数键若有歧义，会保留原键并记录诊断。另存后，新快照记录本机编号。

### 转换私有数据中的编号

已用 `mod.Save.RegisterAuto` 标注的字段不要再在 `Migrate` 或 `mod.Save.OnProtoIdsRemapped` 中转换。交换编号时二次转换会恢复成旧值。自定义二进制格式可在 `Import` 中读取 `ProtoIds.CurrentRemap`，或在启动时注册 `mod.Save.OnProtoIdsRemapped(callback)`，每个字段只选一种方式。`ProtoKind.Signal` 对应独立信号原型，编码信号请手动使用 `MapEncodedSignal`。实例编号、数量和增产点数保持原值。

1. 读档前，DSPCore 按存档身份建立映射。没有编号变化时，当前表为 `null`，本次跳过 `OnProtoIdsRemapped`，不影响 `mod.Save.RegisterAuto` 的版本迁移。存档列表读取也看不到映射。
2. 原版导入后，DSPCore 执行 Postload 处理器，编号变化时按订阅顺序通知每个订阅一次，然后执行 `AfterLoad` 并清理映射。通知开始时会保存订阅快照，回调内新增或取消的订阅从下次通知起生效。即使模组没有私有块，也可能收到回调，请在 `IntoOtherSave` 中清空旧状态。
3. 对于没有快照的旧格式，先在数据阶段声明历史规则。只在 `DspModSaveImport.BeforeGameImport` 或 `Lifecycle.OnBeforeLoad` 确认来源版本后调用 `mod.Save.ActivateLegacyProtoIds(migration)`。规则仅对本次读档生效。没有快照或已启用的规则时，DSPCore 沿用原版编号。
4. 如果同一个回调在激活规则后抛出异常，包括重复激活同一规则，DSPCore 会在原版导入前阻止读档。`OnBeforeLoad` 没有注册者 GUID，除显式拒绝外，只有该回调自己的激活操作会让它的异常阻止读档。

## 示例

- `Examples/SaveHandler.md`
- `Examples/SaveHandlerExample.cs`
- `Examples/SaveBlocks.md`
- `Examples/SaveBlocksExample.cs`

全局存档的注册、查询和保存都在游戏主线程执行。初始化后从后台线程调用会在修改状态前抛出 `InvalidOperationException`。
