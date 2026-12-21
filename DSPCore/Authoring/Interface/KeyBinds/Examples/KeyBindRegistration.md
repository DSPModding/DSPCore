# KeyBindRegistration

本场景用于注册可轮询的默认按键和触发回调。

## 适用时机

- 模组需要一个默认快捷键触发 UI、状态切换或轻量命令。
- 希望玩家可以在原版按键页里修改模组按键。

## 关键参数

- `Id`：稳定按键 ID。
- `DefaultKey`：默认按键，当前支持单键和简单 `Ctrl`、`Alt`、`Shift` 修饰。
- `Action`：触发动作，例如按下。
- `ConflictGroup`：冲突分组；写入原版 `BuiltinKey.conflictGroup` 后交给原版按键页提示。
- `CanOverride`：为 true 时注入原版按键页。
- `Callback`：触发后的回调。

## 运行时前提

在启动阶段注册一次。使用 `mod.KeyBind(...)` 登记，使用 `KeyBinds.GetAll()` 读取声明快照。回调应保持短小，重逻辑应交给模组自己的状态机或后续 update 处理。原版按键页在打开时会读取 DSPCore 注入的 `BuiltinKey` 条目。

Register with `mod.KeyBind(...)` at startup. The same local ID replaces this mod’s declaration and leaves other mods’ keys unchanged. Players rebind on the vanilla controls page.

示例用回调打开设置，用另一个按键的 `IsPressed` 控制预览。一次性操作可用 `WasPressed` 或 `WasReleased`，输入文字时这三个状态均为假。提示文字应重新读取 `CurrentKey`，这样玩家改键后会显示新组合键。

The example opens settings from a callback and shows a preview while another binding’s `IsPressed` is true. Use `WasPressed` or `WasReleased` for one-frame actions. All three are false during text entry. Read `CurrentKey` each time the hint refreshes so it follows player rebindings.

## 常见误用

- 不要在回调里执行昂贵扫描。
- 不要期待 `ConflictGroup` 自动解决冲突；它只提示同组同键，具体改成哪个键仍由玩家或模组作者决定。

代码示例见 `KeyBindRegistrationExample.cs`。
