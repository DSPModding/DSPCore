# 按键

`mod.BindKey(...)` 返回 `KeyBindHandle`。需要执行一次操作时传入回调，需要在自己的 `Update` 中读取状态时保存句柄。两种方式可以同时使用。

`displayName` 可传原版已有的翻译键、模组词条键或普通文字。按键页按各语言表中的实际译文显示，找不到译文就显示原文。晚注册、更新词条和玩家覆盖会刷新已加载的语言表。针对按键名称的本语言覆盖优先。

## 这个模块带来什么便利

- 你不需要每个模组自己写 `Input.GetKeyDown` / `GetKey` / `GetKeyUp` 轮询。
- 默认按键和 `Ctrl` / `Alt` / `Shift` 修饰键解析集中在 DSPCore。
- 主菜单、演示、过场、输入文字和原版按键页等待改键时都会暂停玩法回调。
- `CanOverride=true` 的按键会注入原版 `BuiltinKey` / `overrideKeys` 数据模型，直接出现在原版按键页。
- 玩家改键、恢复默认和冲突提示都复用原版 `UIKeyEntry` 行为。
- 回调异常会记录到 ErrorWindow 系统，不会静默吞掉或直接打断整条 update 流程。
- 同一套 descriptor 能表达按下、按住、释放三种触发时机。
- 按键身份由 `OwnerModGuid` 和 `Id` 共同确定，不同模组可以使用同名 `Id` 而互不覆盖。

## 功能：注册按键绑定

```csharp
mod.BindKey(
    id: "example-toggle",
    displayName: "ExampleToggle",
    defaultKey: "Ctrl+K",
    callback: TogglePanel,
    configure: options => options.ConflictGroup = 100);
```

`defaultKey` 可用一个 Unity `KeyCode` 名称，或单个数字 `0`–`9` 表示键盘顶排数字键。用 `+` 组合 `Ctrl`、`Alt`、`Shift`，也可只写修饰键，如 `Ctrl+Shift`，左右两侧均可。`LeftControl` 这类名称指定单侧主键。`K+J`、`Ctrl++K`、`None` 和枚举数值 `107` 会抛出 `ArgumentException`，同 ID 已有绑定不变。

`Action` 可以是 `Press`、`Hold` 或 `Release`。`ConflictGroup` 会写入原版 `BuiltinKey.conflictGroup`，由原版按键页检查冲突。

## 在自己的 Update 中轮询

```csharp
// 初始化时保存句柄
var preview = mod.BindKey("preview", "Example.Preview", "Shift+P");

// 每帧使用同一份句柄
bool showPreview = preview.IsPressed;
bool started = preview.WasPressed;
bool finished = preview.WasReleased;
string shortcut = preview.CurrentKey.ToTokenString(0);
```

`IsPressed` 表示当前按住，`WasPressed` 和 `WasReleased` 只在按下或释放的那一帧为真。读取状态不会消耗事件。输入文字、原版按键页等待改键、主菜单、演示、过场或尚未进入游戏时，三个状态均为假，回调也暂停。`CurrentKey` 始终可读，返回含修饰键的 `CombineKey` 副本，玩家改键或恢复默认后再次读取即可。

仅轮询时省略 `callback`。同一模组重新登记相同 ID 后，已有句柄会跟随新声明。在 `configure` 回调中设置 `options.Action` 为 `CoreKeyAction.Hold` 或 `CoreKeyAction.Release` 可改变默认的按下触发。

## 调用后 DSPCore 会怎么处理

- 注册阶段按 `OwnerModGuid` + `Id` 保存 descriptor；同一模组的同一 `Id` 后一次注册会替换前一次，不同模组的同名 `Id` 各自保留。空白 `id` 或空 `callback` 会抛参数异常，已有声明保持不变。
- `CanOverride=true` 时，DSPCore 会在原版按键列表里追加一个 `BuiltinKey`，并扩展 `GameOption.overrideKeys` / `VFInput.override_keys` 容量。
- 原版按键页会创建对应 `UIKeyEntry`，玩家改键后 DSPCore 把自定义键保存到 `BepInEx/config/DSPCore/keybinds.dat`，不写入原版 options.xml 的 256 以内键区。
- 每帧 update 时，DSPCore 会优先读取原版 overrideKeys 中的玩家覆盖值；未覆盖时回落 `DefaultKey`。
- 仅当游戏正在运行、已加载 `GameMain.data`，且不在主菜单演示、过场或 `LoadDemoIndex != 0` 的演示中时才触发回调；主菜单期间仍会完成按键注册和数组扩容，供按键页显示。
- 默认按键精确匹配修饰键，额外按住的修饰键也会阻止释放回调。玩家改键后遵循该组合键的 `modifierExact`。
- 主键本身是 `LeftControl`、`LeftAlt`、`LeftShift` 等修饰键时，触发判定会把主键自身的修饰位算作合法修饰位。
- 玩家改键按按键名称保存和恢复；即使多个模组晚注册或注册顺序变化，保存的覆盖值仍会匹配到当前按键 ID。
- 根据 `Action` 调用 `Input.GetKeyDown`、`Input.GetKey` 或 `Input.GetKeyUp`。
- 回调抛异常时，DSPCore 会按 `OwnerModGuid` 记录错误报告。

## 这个模块不负责什么

- `ConflictGroup` 交给原版 UI 做同组冲突提示，不会自动改键、禁用回调或决定哪个模组优先。
- 回调应保持短小；昂贵扫描或复杂状态机应交给你的模组后续 update 处理。
- 保存时先写同目录临时文件再原子替换。写入失败会记录错误，保留上次完整文件。读取失败时整份回落默认键并暂停本次运行的文件写入，修复或移走损坏文件后重启即可恢复保存。

## 示例

- `Examples/KeyBindRegistration.md`
- `Examples/KeyBindRegistrationExample.cs`
