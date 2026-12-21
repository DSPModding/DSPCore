# 由主机广播模式 / Broadcast a host setting

在模组启动时把已经绑定的 `ModContext` 传给 `new SoftPacketExample(mod)`，保留实例。主机调用 `SetMode(value)` 时先更新本地状态，再把一个 Int32 广播给其他玩家。单机只改本地值，客户端只接受来自主机、长度正确的负载。两端需使用相同的稳定协议编号和二进制格式。

Keep a `new SoftPacketExample(mod)` instance using the context bound at startup. A host call to `SetMode(value)` updates the local setting and broadcasts one Int32. Single-player changes stay local. Clients accept only correctly sized messages from the host. Use the same stable protocol ID and binary format on both peers.

`mod.RegisterPacket` 返回的 `PacketSender` 记住协议编号，主机在 `mod.OnPlayerJoined` 中用它补发当前值。没有可用联机适配器时发送返回 `false`。卸载时释放示例实例可退订加入事件。数据包处理器属于启动声明，同一模组再次注册同一编号时替换。

`mod.RegisterPacket` returns a `PacketSender` that remembers the protocol ID. The host reuses it in `mod.OnPlayerJoined` to send the current value to newcomers. Sending returns `false` without an active adapter. Dispose the example to unsubscribe from player arrivals. The packet handler is a startup declaration, replaced when the same mod registers that ID again.

[SoftPacketExample.cs](SoftPacketExample.cs)
