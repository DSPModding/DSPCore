# 可选联机桥

Nebula 提前导入入房设置时，回调所在的线程可通过 `Multiplayer.IsClient` 判断客机身份，玩家编号尚未分配时为 0。所有即时导入成功后才登记延迟导入和跳过清理的标记。模组自行写入的数据由模组负责回滚。

实现 `IMultiplayerSessionTransport` 的适配器提供 `Multiplayer.Session`、`SendPacketToPlayer` 和 `SendPacketToOthers`。通过 `OnSessionChanged`、`OnPlayerJoined`、`OnPlayerLeft` 监听会话与主机侧成员变化。`RegisterPacket` 的双参数回调接收负载与 `MultiplayerPacketContext`。无连接身份时玩家编号为 0。处理主机快照前检查客户端角色与 `SenderIsHost`。

Nebula 仅允许活动主机调用 `SendPacketToPlayer` 和 `SendPacketToOthers`。客户端调用时记录警告并返回 `false`。客户端调用 `SendPacket(..., MultiplayerSendTarget.All)` 时会经主机转发给其余客户端（不包含原发送者），转发结果保留原 `SenderPlayerId` 且 `SenderIsHost` 为 `false`。目标玩家编号为 0、不在已连接名单或排除后没有匹配玩家时，定向发送返回 `false`。主机本地调用 `SendHostRelay` 时直接派发，回调收到本机玩家 ID，`SenderIsHost` 和 `IsLocalEcho` 均为 `true`。找不到处理器时本地派发返回 `false`。

卸载时用原委托调用 `OffSessionChanged`、`OffPlayerJoined` 或 `OffPlayerLeft`。每次移除一个匹配订阅，成功返回 `true`。通知开始时已取得的回调快照仍执行完毕。跨线程读取角色和玩家编号时，先保存一份 `Multiplayer.Session` 快照。

Multiplayer 模块提供软联机声明和发送抽象，不让 DSPCore 主程序集硬依赖 Nebula。运行时会检测已加载的 Nebula，并按需条件懒加载 DSPCore 包内自带的 `bridges/DSPCore.NebulaAdapter.bridge`（由 `DSPCore.NebulaAdapter` 项目构建），无 Nebula 时零加载、零依赖。注册或注销 transport 会拒绝 null 并刷新 `IsNebulaAvailable`；已有自定义 transport 时不会占用懒加载状态，注销后可再次激活桥接；桥接重试或注销后重新激活会复用已载入的程序集，不重复调用 `Assembly.Load`。

## 这个模块带来什么便利

- 单机模组不会因为 DSPCore 引入 Nebula 编译或运行依赖。
- 联机适配可以先声明 packet ID 和处理边界，再由专门适配器接入 Nebula API。
- `Multiplayer.IsNebulaAvailable` 可用于运行时分支。
- `Multiplayer.HasTransport` 可判断是否已有真实联机 transport 接入；没有 transport 时发送方法返回 `false`。
- `RegisterHostRelay(...)` 描述需要主机处理并转发的 packet。
- `RegisterPlanetData(...)` 描述客户端向主机请求某个星球数据的导出/导入边界。
- `RegisterClientIntoOtherSave(...)` 描述客户端缺失联机存档数据时的初始化回调。
- `GetAdapterSnapshot()`、`TryGetPacket(...)`、`TryGetHostRelay(...)`、`TryGetPlanetDataRequest(...)` 和 `TryGetClientSaveInitializer(...)` 让独立联机适配器不用直接读取内部 registry 细节。
- `DispatchPacket(...)`、`DispatchHostRelay(...)`、`TryExportPlanetData(...)` 和 `ImportPlanetData(...)` 让适配器把收到的数据交回 DSPCore 统一调用作者处理器，异常会进入 Errors。
- `ApplyClientIntoOtherSaveInitializers()` 可由适配器在客户端缺失联机存档数据时调用。
- `SendPacket(...)`、`SendHostRelay(...)` 和 `RequestPlanetData(...)` 通过当前 transport 发出请求；主项目不直接引用 Nebula 类型。

## 功能：声明联机边界

```csharp
Multiplayer.RegisterPacket(
    packetId: "com.example.sync-mode",
    ownerModGuid: "com.example.my-mod",
    handler: HandlePacket);

Multiplayer.RegisterHostRelay(
    packetId: "com.example.sync-mode",
    ownerModGuid: "com.example.my-mod",
    handleOnHost: HandleOnHost);

if (Multiplayer.HasTransport)
{
    Multiplayer.SendPacket("com.example.sync-mode", payload, MultiplayerSendTarget.LocalPlanet);
    Multiplayer.SendHostRelay("com.example.sync-mode", payload);
    Multiplayer.RequestPlanetData("com.example.planet-state", planetId);
}
```

普通模组应优先使用参数短入口。`MultiplayerPacketDescriptor`、`MultiplayerRelayDescriptor`、`MultiplayerPlanetDataDescriptor` 和 `MultiplayerClientSaveDescriptor` 也可以直接传给对应 `Register...(...)`，适合配置驱动或批量构造。

## 功能：适配器读取并消费声明

```csharp
MultiplayerBridgeSnapshot snapshot = Multiplayer.GetAdapterSnapshot();
foreach (MultiplayerPacketDescriptor packet in snapshot.Packets)
{
    // Adapter maps packet.PacketId to its own network transport.
}

// 收到 transport packet 后，把稳定 ID 和 payload 交回 DSPCore。
Multiplayer.DispatchPacket("com.example.sync-mode", payload);

// 主机收到需要主机处理的 packet 后调用。
Multiplayer.DispatchHostRelay("com.example.sync-mode", payload);

// 主机导出星球数据，客户端收到后导入。
if (Multiplayer.TryExportPlanetData("com.example.planet-state", planetId, out byte[] data))
{
    Multiplayer.ImportPlanetData("com.example.planet-state", planetId, data);
}
```

适配器也可以用 `TryGetPacket(...)`、`TryGetHostRelay(...)`、`TryGetPlanetDataRequest(...)` 按稳定 ID 查询单个声明，或用 `TryGetClientSaveInitializer(...)` 按 owner GUID 查询客户端缺失存档初始化声明。

`TryExportPlanetData(...)` 在导出异常时返回 `false`，适配器应跳过回复。成功导出允许空负载。客户端缺档初始化按本次调用开始时的快照执行，回调中新注册的处理器下次生效。

声明校验与并发：`Register...` 拒绝空描述、空稳定 ID、空所属模组 GUID 及必需回调为空的描述。同一 ID 或请求 ID 已属于其他模组时抛出 `InvalidOperationException` 并保留原声明，同一模组重复注册则替换自己的声明。`dspcore.mp.` 前缀为 DSPCore 内置通道保留，其他模组不能注册或覆盖，DSPCore 仍可替换自己的内置处理器。注册表内部加锁，快照返回副本，派发在锁外调用处理器，因此回调内可安全重入注册、查询、嵌套派发及框架内部的自动同步声明清理。`TryGet...` 和 `Dispatch...` 对 null 或空白 ID 返回 `false`；`Dispatch...` 会把 null 负载转为空数组、null 上下文转为本机上下文，避免内置处理器空引用，未知 ID 返回 `false`。

## 边界

- `DSPCore` 主项目不直接引用 Nebula；真实 Nebula packet 发送和接收由 `DSPCore.NebulaAdapter` 完成。
- 未安装或未启用 transport 时，发送方法返回 `false`，调用方应按单机逻辑降级。
- 适配器入口只暴露声明、dispatch 和初始化边界，不把 Nebula 类型带入 DSPCore 主项目。
- `Dispatch...` 和星球数据导入导出只负责调用作者处理器，不负责网络传输、权限判断、主客机判断或可靠性策略。
- 使用 Nebula 时，`MultiplayerSendTarget.Host` 只发给主机。主机自己发送时会在本地同步调用普通 packet 处理器，`SenderIsHost` 和 `IsLocalEcho` 均为 `true`。
- packet ID 必须稳定，避免联机协议不兼容。

## 示例

- `Examples/SoftPacket.md`
- `Examples/SoftPacketExample.cs`

## 入房前核对原型编号

双方安装 DSPCore 与 Nebula 后（DSPCore 内置的 `DSPCore.NebulaAdapter.bridge` 会自动按需懒加载），Nebula 先核对 DSPCore 版本、快照协议和 SHA-256 映射摘要。任何一项不一致都会拒绝连接。此时双方只交换过版本字符串，请先核对模组、配置和 `StableProtoIds.tsv`。核心版本较长时版本串使用带 `+ids` 的紧凑身份摘要，仍绑定协议、核心版本与原型摘要；`checkVersion` 策略只延后模组声明差异。

版本通过后，适配器在设置流中写入 32 位字节长度和 `ProtoIds.GetSnapshot()` 的完整内容，最大 16 MiB。客户端用 `ProtoIds.Compare(remote)` 复核，失败时记录差异总数和前 32 项身份、编号、连续段或绑定差异并抛出异常。客户端保留本地分配。其他联机实现可直接使用 `ProtoIdSnapshot.Write`、`Read` 和 `Compare`，主框架只依赖自己的快照类型。

## 入房设置与星球加载

启动时调用 `Multiplayer.RegisterModSync(guid, version, exportJoinState, importJoinState, checkVersion)`，也可以用 `mod.RegisterModSync(version, ...)` 复用模组 GUID。同一 GUID 以最后一次登记为准。没有模组登记时，适配器沿用原来的版本号和快照格式。

适配器按 GUID 排序后计算模组和版本摘要，并在原型快照后写入带长度前缀的设置块，整块上限为 16 MiB。每项都带有 GUID、版本和独立的负载长度。默认要求两端登记相同的模组和版本。提供 `checkVersion(主机版本, 本机版本)` 后，适配器可以把模组摘要差异留到逐项校验时处理。

客户端校验完全部声明后才按 GUID 顺序执行导入回调。每个回调只能读取自己的负载。如果回调抛出异常，适配器会报告模组并中止加入。已经执行的回调不会自动回滚，建议先读完并校验数据再写入状态。

用 `Multiplayer.Write` 和 `Read` 编解码负载。`SendPacket`、`SendHostRelay`、`SendPacketToPlayer` 和 `SendPacketToOthers` 都能接收写入回调。`RegisterHostRelay` 的双参数回调可以读取负载和发送方信息。

`RegisterPlanetData` 默认手动请求。传入 `autoSyncOnPlanetLoad: true` 后，客户端开始加载星球时会自动请求该项数据。工厂就绪前，同一星球和请求 ID 只保留最后一次响应。加载完成时，DSPCore 先应用暂存数据，再通知 `OnPlanetLoadFinished` 订阅者。加载期间即使工厂对象已创建，也要等到加载完成通知才导入。当前没有加载请求时立即导入。退出游戏或会话会清空暂存数据。

用 `OnPlanetLoadRequest` 和 `OnPlanetLoadFinished` 订阅加载事件，卸载时向对应的 `Off` 方法传入原委托。见[联机示例](Examples/SoftPacketExample.cs)。

## 双向状态变更、延迟入房导入与玩家状态查询

- **双向状态变更原语**：使用 `Multiplayer.RegisterStateChange(packetId, guid, Func<BinaryReader, bool> apply)`（或 `mod.RegisterStateChange`）与 `Multiplayer.SendStateChange(packetId, write)`。客户端自动经主机中继，主机校验远端客户端身份并应用，回调返回 `true` 时自动转发给其余客户端，并内置防回环保护（处理远端请求期间 `SendStateChange` 自动跳过）。客户端会话尚未发布时收到的状态变更会按到达顺序暂存，客户端会话激活后依次应用；暂存上限为 1024 条或 4 MiB，超出时丢弃新项并记录一次警告；单个回调抛异常只报告该模组并继续后续项；切换为主机或退出会话会丢弃暂存，应用过程中即使仍为客户端但切换了会话或更换了 transport，也会中止旧队列的剩余项，避免旧状态覆盖新会话。
- **入房同步与 `IntoOtherSave` 保护**：默认情况下（`ModSyncDescriptor.SkipIntoOtherSaveOnClient = true`），若客户端在握手阶段已通过 `ImportJoinState` 导入数据，随后客户端触发 `GameData.NewGame` 时会自动跳过该模组本次的 `IntoOtherSave`，避免刚导入的联机数据被清空。若需要等星系创建完成后再应用主机数据，改用 `Multiplayer.RegisterModSyncWhenWorldReady(...)`（或 `mod.RegisterModSyncWhenWorldReady(...)`）：DSPCore 会在客户端先执行 `IntoOtherSave` 清理旧状态，再在星系就绪后立即触发 `ImportWhenWorldReady`，无需手写 `Update()` 轮询。
- **只读玩家位置与状态查询**：使用 `Multiplayer.TryGetPlayerState(playerId, out MultiplayerPlayerState state)` 或 `Multiplayer.TryGetPlayerLocation(playerId, out planetId, out uPosition)` 查询已连接玩家的星球 ID、星系 ID、宇宙坐标与名称（由适配器实现 `IMultiplayerPlayerStateProvider` 提供，模组无需反射 Nebula 内部类）。
- **主机侧远程玩家背包读写与离线待领队列**：
  - `Multiplayer.TryGetPlayerInventory(playerId, out PlayerInventorySnapshot snapshot)` 读取本地或远程玩家的背包、配送栏与连接存活态；
  - `Multiplayer.RequestGivePlayerItem(playerId, itemId, count, inc, onResult, reconnectDeliveryKey)` 发起带客户端回执的发物事务；若提供 `reconnectDeliveryKey` 且玩家离线或在途断线，未送达物品进入主机存档待领队列。键与玩家名一致时重连自动补发；自定义键由主机确认远端玩家身份后调用 `Multiplayer.DeliverPendingPlayerItems(playerId, key)`。玩家编号为 0 或本机编号时保留队列；超时、断线或入房未就绪会定时重试并使用新的请求编号，同时以稳定的投递令牌在客户端缓存回执，客机仍持有回执时重发只回 ACK，不重复入包（最近 256 条，退出进程会丢失）；部分入包或满包拒绝会保留剩余数量与未计入的增产点数继续排队；
  - 切档时仍未确认的背包请求会以 `Disconnected` 收尾，旧回执和超时不再向新世界补发。读档时先检查全部待领记录的数量、物品、增产点和令牌，重复令牌或截断数据会使整个待领块导入失败。
  - `Multiplayer.RequestTakePlayerItem(playerId, itemId, count, onResult)` 发起带回执的远程扣物事务。
- **低代码务实联机同步层（允许适度误差、极少样板代码）**：
  - `mod.RegisterAutoSync(saveHandler, minIntervalSeconds: 1.0f)` 或 `mod.RegisterAutoSync(id, write, read, minIntervalSeconds)`：主机侧调用 `sync.MarkDirty()` 后按最小间隔节流推送快照，新玩家进房自动同步，单机零开销；
  - `mod.SyncValue<T>(id, defaultValue)`：主机权威托管同步值，赋值自动节流广播并在客户端触发 `Changed`；
  - `mod.RegisterHostCommand(id, executeOnHost, dirtyChannel)`：客机点按钮自动发往主机执行并自动标脏同步。

`RegisterAutoSync` 和 `SyncValue` 的最短广播间隔为 50 毫秒。`minIntervalSeconds` 为 NaN、无穷大或换算成计时器刻度后超出 `Int64` 范围时，注册抛出 `ArgumentOutOfRangeException`，不会替换已有通道。

同一模组重复注册同类、同 ID 的通道会停用旧通道，请改用新返回的通道。同步值 ID 去除首尾空白后必须非空。不同模组拼出相同包名，或普通通道与 `SyncValue` 的 `val.` 前缀冲突时，注册抛出 `InvalidOperationException` 并保留原通道。内置字符串编解码器区分 `null` 和空串，旧版接收方仍将 `null` 读为空串。启用入房同步时，每个通道以自己的包 ID 交换快照，与模组版本声明独立，主客机应同时更新。关闭 `registerJoinSync` 时，主机仍会在玩家加入时定向补发。

`FlushNow()` 忽略节流；`SyncToPlayer()` 只发送给指定玩家，不消耗待广播标记。同一通道发送期间重入这两个方法会返回 `false`，期间新调用的 `MarkDirty()` 仍然有效。传输层返回 `false` 拒绝广播时按原间隔重试；导出或发送抛异常时记录错误并返回 `false`，不自动重试，修复后可重新标脏或立即发送。退出主机角色、更换传输实例或已知主机编号改变（包括归零）会清空待发标记；首次取得编号和成员列表刷新不会清空。`FlushNow()` 导出或发送期间若角色、传输或主机编号变化，本次旧会话发送会中止并返回 `false`。客户端会话尚未发布时（例如握手阶段）收到的 `AutoSync`/`SyncedValue` 主机快照会保留最新一份，并在客户端会话激活后应用一次；切换为其他角色或更换传输会丢弃暂存。

`Changed` 在本地改值或客户端收到主机新值时触发。单个监听器抛异常不会阻止后续监听器；监听器再次改值时，剩余监听器只收到新值。主机在通知前标脏，监听器内立即发送不会让同一次赋值重复排队。

有参和无参 `HostCommand` 都会在主机端先核对远端身份，再解码或执行。与 `RegisterStateChange`、`HostRequestStream` 一样，只接受已连接的远端成员：成员表非空时只接受名单内成员；成员表为空时接受编号非零、非本机、非回显且未标记为主机发送的有效远端身份，用于握手与 `Connected` 之间的窗口；成员表缺失时拒绝写请求。编号 0、本机、回显及标记为主机的发送方同样会被拒绝。

## 有序请求与批量扣物

同一组请求共用一个 `HostRequestStream`。正文前写两个 Int64，分别是非零房间号和从 1 开始递增的序号。主机确认世界就绪后，在转发回调里调用 `requests.Dispatch(bytes, context, room, maxLength, handle)`。长度上限包含 16 字节包头。框架拒绝回显、错误角色、错误房间和重复序号；发送者须通过远端身份校验：成员表非空时须在表中，为空时接受有效远端身份，缺失时拒绝。序号按玩家分别记录，在执行处理器前消耗。离开时调用 Remove，切档时调用 Clear。

`Multiplayer.RequestTakePlayerItems(player, costs, complete)` 接受物品编号和数量的键值对列表。全部回执到达后，回调收到是否付清以及按请求顺序排列的实际扣款。部分扣款也会保留，模组须复核报价并按需退款。本地请求可以同步回调。

定期比较完整状态时，创建 `new SnapshotPublisher(write, body => Send(name, body))`，在同一线程调用 `Publish()`。发送函数须在返回前写完正文。缓冲区重复利用，内容相同就跳过发送，发送失败保留旧基准。切档时调用 `Invalidate()`。
