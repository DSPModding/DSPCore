# 游戏存档与跨档数据

玩家可设置的选项用 Config，随世界回档的进度用 Save，模组自己记录的跨档状态用 GlobalData。

## 游戏存档

```csharp
int counter = 0;
void Load(BinaryReader? reader) => counter = reader?.ReadInt32() ?? 0;
void Save(BinaryWriter writer) => writer.Write(counter);
mod.Save.Register(Load, Save);
```

启动时登记一次。重复登记会替换旧处理器并警告。Remove() 仅注销处理器，编号订阅独立释放。新游戏或确认缺块时调用 Load(null)，成功保存的空块仍传入读取器。把本局默认值放在 Load 开头，仅开局发放奖励时用 mod.OnNewGame。受保护的客机入房数据跳过本地重置。默认在原版成功导入后读取，可用 options.LoadOrder = CoreLoadOrder.Preload 提前到原版导入前。Load 抛出的异常会拒绝这次读档，必需数据应先校验再应用。每次尝试的临时状态在 Lifecycle.OnLoadFinished 释放。

## 跨档数据

```csharp
int lastPage = 0;
mod.GlobalData.Load(reader => lastPage = reader?.ReadInt32() ?? 0);
// Later, when the window closes
mod.GlobalData.Save(writer => writer.Write(lastPage));
```

两条调用在游戏线程立即执行。每个模组独占 BepInEx/config/DSPCore/GlobalData/{guid}.dspcore。仅当文件不存在时从旧 GlobalSaves.dspcore 查询本模组的块。下次主动保存会原子写入新文件，保留旧文件。异常向调用方传递。读取失败后须先成功重读才可保存。禁止同文件重入，不要保留读取器或写入器。关闭游戏时不会自动写入。

## 迁移

旧的写入、读取、重置三个参数改为 Load、Save，在 Load 内处理 null。迁移旧自动存档时先读 Int32 版本，再按原标签和原编码读取字段。保留缺失字段默认值，仅转换一次存入的原型编号。例如整数标签 counter 可用 reader.ReadBlocks(SaveField.Read("counter", r => counter = r.ReadInt32())) 读取。

- 自动存档会同步轮换 `_autosave_0`、`_autosave_1`、`_autosave_2`、`_autosave_3` 的 `.dspcore` 文件。
- 删除原版存档时，DSPCore 会删除对应 `.dspcore` 文件。
- 主存档和侧车先分别写入临时文件。模组处理器导出失败会取消保存，文件替换或轮换失败会尝试回滚并返回失败。两个文件替换之间突然断电仍有风险。即使主存档尾块有效，侧车被锁定、文件头损坏、块重叠或越界也会在读档回调前阻止加载。没有侧车的存档仍可正常读取。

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

## 功能：从旧 DSPModSave 文件兜底导入缺失存档块

这是严格选择性开启的能力，只对显式传入 `DspModSaveImport` 的处理器生效。

```csharp
mod.Save.Register(
    load: reader => counter = reader?.ReadInt32() ?? 0,
    save: writer => writer.Write(counter),
    configure: options =>
    {
        options.LegacyDspModSaveImport = new DspModSaveImport(reader => counter = reader.ReadInt32())
        {
            FileKey = "com.example.old-mod-guid"
        };
    });
```

需要转换原版实体时，可设置 `BeforeGameImport`，在原版导入实体前预读已选中的旧块。正式回调从同一块开头重新读取。预读抛出异常时通常只跳过该块。如果注册存档的模组声明了历史编号规则，即使预读在激活前抛错，DSPCore 也会阻止本次读档。判断依据是注册时的 `modGuid`，与旧块的 `FileKey` 和预读顺序无关。

- 只有当前 `.dspcore` 没有该 `modGuid` 的数据块时，才读取同目录同名 `.moddsv`；原生数据存在时永远以原生为准。
- 新游戏不读取旧文件；兜底导入成功后，下一次保存会把数据写进 `.dspcore`，此后旧文件不再参与。
- 联机客户端只按本机文件判断：本机没有 `.moddsv` 时行为不变，DSPCore 不会向房主索取该文件。

隔离与上限：

- 旧文件头损坏、版本不支持、键重复或条目超过 4096 时跳过整个旧文件。区间越界只跳过对应块。原生目录损坏时阻止读档。
- 单个块默认上限 8 MB，可用 `MaxBlockBytes` 调整，最大 64 MB；超限只跳过该模组并记录警告。
- 旧键名默认等于注册的模组 GUID；改过 GUID 的模组用 `FileKey` 指定旧键名。

## 读档前的身份检查

DSPCore 先读 `.dsv` 尾块，缺少尾块才读取 `.dspcore` 的身份记录（兼容 v1）。已识别的尾块损坏、身份缺失、模型段或绑定不兼容都会在 `GameData.Import` 前中止读档。检查覆盖整个快照，旧版可能包含已停用的身份。请按日志中的类型、模组、键和旧编号恢复所需模组。游戏导入方法发生不兼容变化时，DSPCore 会拒绝需要换号的存档。

身份齐全时，DSPCore 在原版查询数据库、检查库存前转换相关编号，按新编号重建统计索引。原版手搓配方和采集物品共用的历史计数键若有歧义，会保留原键并记录诊断。另存后，新快照记录本机编号。

### 转换私有数据中的编号

在 Load 中通过 ProtoIds.CurrentRemap 转换，或订阅 mod.Save.OnProtoIdsRemapped。每个存入的编号只转换一次，编码信号用 MapEncodedSignal。

1. 对于没有快照的旧格式，先在数据阶段声明历史规则。只在 `DspModSaveImport.BeforeGameImport` 或 `Lifecycle.OnBeforeLoad` 确认来源版本后调用 `mod.Save.ActivateLegacyProtoIds(migration)`。规则仅对本次读档生效。没有快照或已启用的规则时，DSPCore 沿用原版编号。
2. 如果同一个回调在激活规则后抛出异常，包括重复激活同一规则，DSPCore 会在原版导入前阻止读档。`OnBeforeLoad` 没有注册者 GUID，除显式拒绝外，只有该回调自己的激活操作会让它的异常阻止读档。

## 示例

- `Examples/SaveHandler.md`
- `Examples/SaveHandlerExample.cs`
- `Examples/SaveBlocks.md`
- `Examples/SaveBlocksExample.cs`
