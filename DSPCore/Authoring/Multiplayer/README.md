# 可选联机桥

Nebula 提前导入入房设置时，回调所在的线程可通过 `Multiplayer.IsClient` 判断客机身份，玩家编号尚未分配时为 0。所有即时导入成功后才登记延迟导入和跳过清理的标记。模组自行写入的数据由模组负责回滚。

联机 transport 由 DSPCore 内置适配器在检测到 Nebula 并按需加载后接入，普通模组不实现内部传输接口。通过 `mod.OnSessionChanged`、`mod.OnPlayerJoined`、`mod.OnPlayerLeft` 监听会话与主机侧成员变化，返回值 `IDisposable` 用于退订。`mod.RegisterPacket` 的双参数回调接收负载与 `MultiplayerPacketContext`。无连接身份时玩家编号为 0。处理主机快照前检查客户端角色与 `SenderIsHost`。

Nebula 仅允许活动主机调用 `packet.SendToPlayer` 和 `packet.SendToOthers`。客户端调用时记录警告并返回 `false`。客户端调用 `packet.Send(payload)` 时会经主机转发给其余客户端（不包含原发送者），转发结果保留原 `SenderPlayerId` 且 `SenderIsHost` 为 `false`。目标玩家编号为 0、主机自身、名单缺失或没有匹配的在线远端玩家时，定向发送返回 `false`。主机本地调用 `relay.Send` 时直接派发，回调收到本机玩家 ID，`SenderIsHost` 和 `IsLocalEcho` 均为 `true`。找不到处理器时本地派发返回 `false`。

订阅句柄释放后即退订，可在回调内重复释放；通知开始时已取得的回调快照仍执行完毕。跨线程读取角色和玩家编号时，先保存一份 `Multiplayer.Session` 快照。

Multiplayer 模块提供面向作者的软联机声明和发送抽象，不让 DSPCore 主程序集硬依赖 Nebula。运行时会检测已加载的 Nebula，并按需条件懒加载 DSPCore 包内自带的 `bridges/DSPCore.NebulaAdapter.bridge`（由 `DSPCore.NebulaAdapter` 项目构建），无 Nebula 时零加载、零依赖。内部 transport 生命周期由框架管理，已有自定义 transport 时不会占用懒加载状态，桥接重试或重新激活会复用已载入的程序集。

## 这个模块带来什么便利

- 单机模组不会因为 DSPCore 引入 Nebula 编译或运行依赖。
- 联机适配可以先声明 packet ID 和处理边界，再由专门适配器接入 Nebula API。
- `Multiplayer.IsNebulaAvailable` 可用于运行时分支。
- `Multiplayer.HasTransport` 可判断是否已有真实联机 transport 接入；没有 transport 时发送方法返回 `false`。
- `mod.RegisterHostRelay(...)` 描述需要主机处理并转发的 packet。
- `mod.RegisterPlanetData(...)` 描述客户端向主机请求某个星球数据的导出/导入边界。
- `mod.RegisterClientIntoOtherSave(...)` 描述客户端缺失联机存档数据时的初始化回调。
- `mod.RegisterAutoSync(...)`、`mod.RegisterSyncedValue<T>(...)` 和 `mod.RegisterHostCommand(...)` 提供主机权威同步与命令入口。
- `mod.OnSessionChanged`、`mod.OnPlayerJoined`、`mod.OnPlayerLeft`、`mod.OnPlanetLoadRequest`、`mod.OnPlanetLoadFinished` 返回 `IDisposable`，释放即可退订。
- 注册时返回的发送器和星球请求对象记住协议编号。直接复用返回值，发送时无需再次拼写编号。

## 注册与发送

```csharp
var mod = DspCore.Bind(this);
var packet = mod.RegisterPacket("factory-mode.v1", HandlePacket);
var relay = mod.RegisterHostRelay("factory-action.v1", HandleOnHost);
var planet = mod.RegisterPlanetData("factory-levels.v1", ExportLevels, ImportLevels);

if (Multiplayer.HasTransport)
{
    packet.Send(PacketTarget.LocalPlanet, payload);
    relay.Send(payload);
    planet.Request(planetId);
}
```

`packet.Send(payload)` 默认广播。限定目标时先传 `PacketTarget.Host`、`LocalPlanet`、`LocalStar`、`Planet(planetId)` 或 `Star(starId)`，再传字节或写入回调。`packet.SendToPlayer(playerId, payload)` 和 `packet.SendToOthers(excludedPlayerId, payload)` 用于主机定向发送。

保留 `mod.RegisterPacket`、`mod.RegisterHostRelay`、`mod.RegisterStateChange` 或 `mod.RegisterPlanetData` 的返回值，后续发送或请求都复用它。作者只传稳定的本地编号，不能含冒号。DSPCore 自动把绑定的 GUID 和本地编号组成 `modGuid:localId`，注册、发送和星球请求都使用这个完整编号。两端应一起更新。

## 运行时查询与事件订阅

```csharp
var finished = mod.OnPlanetLoadFinished(RefreshPlanetView);
// 模组卸载时执行
finished.Dispose();
```

联机适配器的声明快照、dispatch 和 transport 注册属于 DSPCore 内部集成，不是模组作者公开 API。模组通过 `Multiplayer.Write` / `Read` 编解码负载，使用 `Multiplayer.IsNebulaAvailable`、`HasTransport`、`IsHost`、`IsClient` 和 `Session` 判断运行环境。事件返回值释放后再次释放是安全的；回调内可以安全退订或注册其他处理器。

两个模组可以使用相同的本地编号。同一模组再次注册同一类同名处理器会替换原声明。旧版裸编号只在对应类别中归属唯一时派发，歧义包会被忽略。内置通道仍使用原始编号，`dspcore.mp.` 由框架保留。回调在锁外运行，可以重入注册、查询、发送或退订。

## 边界

- `DSPCore` 主项目不直接引用 Nebula；真实 Nebula packet 发送和接收由 `DSPCore.NebulaAdapter` 完成。
- 发送返回 `false` 表示传输层没有接受请求。远端玩家离线时，切勿把奖励或退款改发到本机。
- 适配器内部入口不对外公开，不把 Nebula 类型带入 DSPCore 主项目。
- 主机只接受当前 `Connected` 名册中的存活连接。客户端核对当前上游连接，主机编号未知时 `SenderPlayerId` 为零。请用 `SenderIsHost` 判断主机身份，业务权限和参数仍由模组校验。
- 客户端发送 `All`、本地或指定星球、恒星时，主机按已登记的普通数据包通道转发，排除原发送者并保留其玩家编号与 `SenderIsHost = false`。本地范围按主机记录的发送者位置确定，指定目标必须存在，主机仅在范围内执行回调。内置状态写入走专属请求通道。Nebula 原生范围广播中的嵌套 DSPCore 信封会被丢弃。
- Nebula 客户端可能在建档前已激活。此时框架暂存来自上游的已登记消息，最多 1024 条、负载合计 4 MiB。每个自动快照通道只保留最新一份，增量按顺序处理。世界与初始玩家数据就绪后再次核对连接，断开或切换会话时清空。
- 使用 Nebula 时，`PacketTarget.Host` 只发给主机。主机自己发送时会在本地同步调用普通 packet 处理器，`SenderIsHost` 和 `IsLocalEcho` 均为 `true`。
- packet ID 必须稳定，避免联机协议不兼容。

## 示例

- `Examples/SoftPacket.md`
- `Examples/SoftPacketExample.cs`

## 入房前核对原型编号

双方安装 DSPCore 与 Nebula 后（DSPCore 内置的 `DSPCore.NebulaAdapter.bridge` 会自动按需懒加载），Nebula 先核对 DSPCore 版本、快照协议和 SHA-256 映射摘要。任何一项不一致都会拒绝连接。此时双方只交换过版本字符串，请先核对模组、配置和 `StableProtoIds.tsv`。核心版本较长时版本串使用带 `+ids` 的紧凑身份摘要，仍绑定协议、核心版本与原型摘要；`CheckVersion` 策略只延后模组声明差异。

版本通过后，适配器在设置流中写入 32 位字节长度和完整的原型编号快照，最大 16 MiB。客户端桥接层自动复核，失败时记录差异总数和前 32 项身份、编号、连续段或绑定差异并中止加入。本地分配保持不变。作者只需通过 `mod.RegisterModSync` 配置本模组的版本和设置交换。

## 入房设置与星球加载

启动时调用 `mod.RegisterModSync(version, configure)` 复用模组 GUID。同一 GUID 以最后一次登记为准。没有模组登记时，适配器沿用原来的版本号和快照格式。

只检查版本时调用 `mod.RegisterModSync("1")`。设置交换示例使用即时导入。延迟导入请只设置 `ImportWhenWorldReady` 作为导入回调，不能与 `ImportJoinState` 或 `OnJoinAborted` 同时配置，否则注册失败并保留原声明。

```csharp
mod.RegisterModSync("1", options =>
{
    options.ExportJoinState = writer => writer.Write(mode);
    options.ImportJoinState = reader => mode = reader.ReadInt32();
});
```

适配器按 GUID 排序后计算模组和版本摘要，并在原型快照后写入带长度前缀的设置块，整块上限为 16 MiB。每项都带有 GUID、版本和独立的负载长度。默认要求两端登记相同的模组和版本。提供 `CheckVersion(主机版本, 本机版本)` 后，适配器可以把模组摘要差异留到逐项校验时处理。

客户端校验完全部声明后才按 GUID 顺序执行导入回调。每个回调只能读取自己的负载。如果回调抛出异常，适配器会报告模组并中止加入。已经执行的回调不会自动回滚，建议先读完并校验数据再写入状态。

用 `Multiplayer.Write` 和 `Read` 编解码负载。`packet.Send`、`relay.Send`、`packet.SendToPlayer` 和 `packet.SendToOthers` 都能接收写入回调。`mod.RegisterHostRelay` 的双参数回调可以读取负载和发送方信息。

`RegisterPlanetData` 默认手动请求。传入 `autoSyncOnPlanetLoad: true` 后，客户端开始加载星球时会自动请求该项数据。工厂就绪前，同一星球和请求 ID 只保留最后一次响应。加载完成时，DSPCore 先应用暂存数据，再通知 `mod.OnPlanetLoadFinished` 订阅者。加载期间即使工厂对象已创建，也要等到加载完成通知才导入。当前没有加载请求时立即导入。退出游戏或会话会清空暂存数据。

Nebula 加载出生星工厂时，主机可能还未把客机列入已连接名册。此时星球请求与建档前收到的消息共用上述缓冲区。客机完成世界和玩家初始化后再请求数据。若工厂已完成加载，响应会在 `OnPlanetLoadFinished` 之后到达，请在导入回调中处理依赖这份数据的更新。

用 `mod.OnPlanetLoadRequest` 和 `mod.OnPlanetLoadFinished` 订阅加载事件，保存返回的 `IDisposable` 并在卸载或不再需要时释放。

## 双向状态变更、延迟入房导入与玩家状态查询

- **双向状态变更原语**：使用 `var change = mod.RegisterStateChange(packetId, apply)` 与 `change.Send(write)`。客户端自动经主机中继，主机校验远端客户端身份并应用，回调返回 `true` 时自动转发给其余客户端，并内置防回环保护（处理远端请求期间 `change.Send` 会在调用写入回调前返回 `false`）。客户端会话尚未发布时收到的状态变更会按到达顺序暂存，客户端会话激活后依次应用；暂存上限为 1024 条或 4 MiB，超出时丢弃新项并记录一次警告；单个回调抛异常只报告该模组并继续后续项；切换为主机或退出会话会丢弃暂存，应用过程中即使仍为客户端但切换了会话或更换了 transport，也会中止旧队列的剩余项，避免旧状态覆盖新会话。
- **入房同步与 `IntoOtherSave` 保护**：默认情况下，若客户端在握手阶段已通过 `ImportJoinState` 导入数据，随后客户端触发 `GameData.NewGame` 时会自动跳过该模组本次的 `IntoOtherSave`，避免刚导入的联机数据被清空。若需要等星系创建完成后再应用主机数据，改用 `options.ImportWhenWorldReady = import`：DSPCore 会在客户端先执行 `IntoOtherSave` 清理旧状态，再在星系就绪后立即触发延迟导入，无需手写 `Update()` 轮询。
- **只读玩家位置与状态查询**：使用 `Multiplayer.TryGetPlayerState(playerId, out MultiplayerPlayerState state)` 或 `Multiplayer.TryGetPlayerLocation(playerId, out planetId, out uPosition)` 查询活动适配器提供的已连接玩家星球 ID、星系 ID、宇宙坐标与名称，模组无需反射 Nebula 内部类。
- 在 `Multiplayer.Session.Players` 中枚举会话发布时已知的在线玩家。每个对象提供 `Id`、`Username`、`IsLocal`、`IsHost`、`IsConnected`、`PlanetId`、`StarId` 和宇宙坐标 `Position`。本机分配编号后也在名单内。客户端可能只知道自己。需要最新位置时重新查询。
- **奖励、退款与重连补发**
  - `Multiplayer.TryGetPlayerInventory(playerId, out var snapshot)` 返回背包、配送栏和连接状态。`snapshot.IsLocal` 为真时引用本机真实对象，远端则是适配器保存的副本，可能过期，修改它不会同步。单机只接受编号 0，沿用旧联机编号会查询失败，发物返回 `Unavailable`。
  - `mod.RequestGivePlayerItem(playerId, itemId, count)` 默认增产点为零，不持久化补发。配置回调可设置 `Inc`、`OnResult`、`ReconnectDeliveryKey` 和 `TimeoutSeconds`。发放奖励或退款只增加目标库存，不会从来源玩家扣物。只有主机可以向远端发物，默认等待回执 10 秒。本地回执可同步触发。
  - 用 `Multiplayer.TryGetPlayerState` 取得玩家信息后，调用 `mod.RequestGivePlayerItem(playerId, itemId, count, o => o.ReconnectDeliveryKey = state.Username)`。主机会把待发和在途物品一起存档，在玩家重连或读档后已在线时按玩家名自动补发。首次发送和每次重试都要核对远端玩家名。名称缺失、改名、重名或编号已由他人使用时保留待领记录。不要填写自定义订单号。用户名无法区分先后使用同一名字的不同账号。编号为 0 或本机编号时保留队列。超时、掉线、背包未就绪或已满时保留未到账数量和增产点，重试沿用投递令牌。部分到账后仅给余量分配新令牌。
  - 带玩家名发物时，即使传入零或本机编号，也必须核对本机名称。名称不符或暂时未知时，主机为指定名称保留待领记录，客户端返回 `Unavailable`，不会写入本机背包。
  - `OnResult` 只回调一次。带键投递被拒绝、部分到账、目标离线或丢回执时，若余量已入队，状态统一为 `QueuedForReconnect`。`ActualCount` 和 `ActualInc` 表示已确认到账部分，`RemainingCount` 由主机队列负责，调用方不得再退款。无键投递收到 `Rejected` 或 `Partial` 时，调用方才可处理对应未到账余量。在途断线或超时无法证明未到账，切勿盲目重发。
  - 使用 Nebula 时，客机每次确认带键物品到账前会额外同步一次机甲快照。主机核对快照里的回执后才扣减待发数量。每个背包最多保留 16384 条未确认回执，达到上限时暂停接收新投递，重试仍可查询已有回执。已确认和无键回执共用最近 256 条内存缓存。无键发物和扣物请求不写入补发队列。
  - **主客机需一起更新 DSPCore**，握手版本包含 `-inv1-r2` 协议标记。版本串按适配器 GUID、分隔符和两个版本字段的 UTF-8 总长度控制在 WebSocket 关闭原因的 123 字节内。恢复时使用同一次保存的游戏存档、Nebula `.server` 和 DSPCore `.dspcore` 文件（如有）。旧版机甲快照缺少历史回执，升级无法追溯旧版已到账但未确认的物品。
  - 切档时仍未确认的背包请求会以 `Disconnected` 收尾，旧回执和超时不再向新世界补发。读档时先检查全部待领记录的数量、物品、增产点和令牌，重复令牌或截断数据会使整个待领块导入失败。
  - `mod.TakeLocalItem(itemId, count)` 只从本机主背包扣物，同步返回实扣数量、增产点和余量。客户端拒绝旧版远端扣物包。
- **低代码务实联机同步层（允许适度误差、极少样板代码）**：
  - `var sync = mod.RegisterAutoSync(id, write, read, o => o.MinIntervalSeconds = 0.5f)` 注册快照。主机调用 `sync.MarkDirty()` 后按最小间隔推送，新玩家入房时自动同步。
  - `mod.RegisterSyncedValue<T>(id, defaultValue)`：主机权威托管同步值，赋值自动节流广播并在客户端触发 `value.OnChanged(handler)`；
  - `mod.RegisterHostCommand(id, executeOnHost, dirtyChannel)`：客机点按钮自动发往主机执行并自动标脏同步。

自动快照默认间隔一秒，`RegisterJoinSync` 默认开启。沿用旧存档同步通道时，显式传入原编号和读写方法，如 `mod.RegisterAutoSync("save", state.Export, state.Import)`。同步值默认间隔 0.25 秒。需要自定义二进制格式时，创建 `var codec = new MultiplayerCodec<T>(write, read)`，用 `mod.RegisterSyncedValue(id, defaultValue, codec)` 或 `mod.RegisterHostCommand(id, codec, executeOnHost)`，主机执行回调依次接收参数值和发送玩家编号。释放 `value.OnChanged(handler)` 的返回值即可退订。

Nebula 在创建房间时固定握手模组名单。若本房间未登记 DSPCore 握手，主机会在玩家加入时通过已注册的数据包通道定向补发一次初始快照。桥接在房间内恢复登记后，这个房间仍使用补发，下一房间才改用握手。首次安装时请在开房或加入前加载桥接，确保 Nebula 注册数据包处理器。

`RegisterAutoSync` 和 `RegisterSyncedValue` 的最短广播间隔为 50 毫秒。`minIntervalSeconds` 为 NaN、无穷大或换算成计时器刻度后超出 `Int64` 范围时，注册抛出 `ArgumentOutOfRangeException`，不会替换已有通道。

同一模组重复注册同类、同 ID 的通道会停用旧通道，请改用新返回的通道。同步值 ID 去除首尾空白后必须非空。不同模组拼出相同包名，或普通通道与 `RegisterSyncedValue` 的 `val.` 前缀冲突时，注册抛出 `InvalidOperationException` 并保留原通道。内置字符串编解码器区分 `null` 和空串，旧版接收方仍将 `null` 读为空串。启用入房同步时，每个通道以自己的包 ID 交换快照，与模组版本声明独立，主客机应同时更新。关闭 `RegisterJoinSync` 时，主机仍会在玩家加入时定向补发。

Nebula 未提供或未接受入房同步注册时，主机会在远端玩家完成连接后为每个自动快照通道定向发送一份初始状态。重复的加入通知不会再次发送。此时无法执行 `RegisterModSync` 的版本检查和设置交换。

`FlushNow()` 忽略节流，`SyncToPlayer()` 只发送给指定玩家，不消耗待广播标记。同一通道发送期间重入这两个方法会返回 `false`，期间新调用的 `MarkDirty()` 仍然有效。传输层返回 `false` 拒绝广播时按原间隔重试。导出或发送抛异常时记录错误，不自动重试，修复后可重新标脏或立即发送。退出主机角色、更换传输实例或已知主机编号改变（包括归零）会清空待发标记。首次取得编号和成员列表刷新不会清空。导出期间若角色、传输或主机编号变化，本次旧会话发送会中止并返回 `false`。

`value.OnChanged(handler)` 在本地改值或客户端收到主机新值时触发。单个监听器抛异常不会阻止后续监听器；监听器再次改值时，剩余监听器只收到新值。主机在通知前标脏，监听器内立即发送不会让同一次赋值重复排队。

有参和无参 `HostCommand` 都会在主机端先核对远端身份，再解码或执行。它们与 `RegisterStateChange` 都只接受已连接的远端成员。握手期间成员表为空或缺失时拒绝写请求，等发送者出现在名单后再发。编号 0、本机、回显及标记为主机的发送方同样会被拒绝。

## 批量扣物

`mod.TakeLocalItems(costs, complete)` 接受物品编号和数量的键值对列表。框架检查整批参数后依次从本机主背包扣物，同步回调一次，报告是否付清和按请求顺序排列的回执。部分扣款会保留，模组须复核报价并按需退款。

## 入房中止

`options.OnJoinAborted = cleanup` 在本轮立即导入失败时，按开始导入的逆序通知清理，包括抛错的模组。版本预检失败不触发。模组自行恢复先前保存的状态。
