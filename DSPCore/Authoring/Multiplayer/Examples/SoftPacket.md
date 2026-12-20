# 软联机边界示例 / Soft Packet Example

当功能需要联机状态，但模组不应直接依赖 Nebula 时使用本场景。

Use this when a mod needs multiplayer state without depending directly on Nebula.

## 适用时机 / When to Use

- 联机传输由 DSPCore 的可选适配器提供，模组只声明自己的稳定 packet、主机转发、星球数据和客户端缺档初始化边界。
- 需要在单机环境安全降级，且只在检测到可用 transport 时发送联机数据。
- 需要主机权威同步值、状态变更或定时快照，但不想编写网络层样板代码。

## 主路径 / Primary API

- `mod.RegisterPacket(packetId, handler)`：声明由本模组拥有的普通 packet 处理器。
- `mod.RegisterHostRelay(packetId, handleOnHost)`：声明需要主机处理的转发 packet 处理器。
- `mod.RegisterPlanetData(requestId, exportPlanetData, importPlanetData, autoSyncOnPlanetLoad)`：声明星球数据导出与客户端导入边界。
- `mod.RegisterClientIntoOtherSave(intoOtherSave)`：声明客户端缺失联机存档数据时的初始化回调。
- `mod.RegisterModSync(...)` / `mod.RegisterModSyncWhenWorldReady(...)`：声明本模组的入房版本与设置交换。
- `mod.RegisterAutoSync(...)`、`mod.SyncValue<T>(...)`、`mod.RegisterHostCommand(...)`：声明主机权威自动同步通道、托管同步值和主机命令。
- `mod.RegisterStateChange(...)` 配合 `Multiplayer.SendStateChange(...)`：发送带主机校验和自动转发的双向状态变更。
- 所有 `mod.*` 调用会自动使用 `DspCore.Bind(...)` 绑定的本模组归属，不需要再次传入自身 GUID。

## 运行时查询与发送 / Runtime Queries and Sends

- 用 `Multiplayer.IsNebulaAvailable` 与 `Multiplayer.HasTransport` 判断当前环境，再调用 `Multiplayer.SendPacket(...)`、`SendHostRelay(...)`、`RequestPlanetData(...)`、`SendPacketToPlayer(...)`、`SendPacketToOthers(...)` 或 `SendStateChange(...)`。
- `Multiplayer.Session`、`IsMultiplayerActive`、`IsHost`、`IsClient`、`LocalPlayerId` 提供当前会话状态。
- `Multiplayer.TryGetPlayerState(...)`、`TryGetPlayerLocation(...)`、`TryGetPlayerInventory(...)` 查询远程玩家信息。
- `OnSessionChanged`、`OnPlayerJoined`、`OnPlayerLeft`、`OnPlanetLoadRequest`、`OnPlanetLoadFinished` 直接返回 `IDisposable`；模组卸载或不再需要事件时释放返回值即可退订。
- `Multiplayer.Write(...)` / `Read(...)` 用于统一二进制负载编解码；`SnapshotPublisher` 与 `HostRequestStream` 分别处理节流全量快照和有序主机请求。

## 边界 / Boundaries

- 联机适配器的声明快照、dispatch 和 transport 注册属于 DSPCore 内部集成，不是模组作者公开 API。
- `Send*` / `RequestPlanetData` 在未接入 transport 或发送被拒绝时返回 `false`，调用方应保留单机行为。
- packet ID 与 request ID 必须跨版本稳定，避免联机协议不兼容。
- 回调异常由 DSPCore 报告并隔离，但作者仍应在写入状态前校验负载长度与内容。

完整示例见 `SoftPacketExample.cs`。
