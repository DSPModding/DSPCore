# 按键

先登记多语词条，再将词条键传给 `displayName`。按键页会复用该键的所有语言。找不到词条时，中文和英文均显示传入的文字。

KeyBinds 模块让模组声明默认快捷键、触发时机和回调，由 DSPCore 在运行时轮询并调用你的逻辑。普通快捷键用 `KeyBinds.Register(id, ownerModGuid, displayName, defaultKey, callback, ...)`；需要传递完整描述对象时再使用 `KeyBindDescriptor`。

## 这个模块带来什么便利

- 你不需要每个模组自己写 `Input.GetKeyDown` / `GetKey` / `GetKeyUp` 轮询。
- 默认按键和 `Ctrl` / `Alt` / `Shift` 修饰键解析集中在 DSPCore。
- 主菜单、演示和过场期间不会触发玩法回调；修饰键按精确匹配处理。
- `CanOverride=true` 的按键会注入原版 `BuiltinKey` / `overrideKeys` 数据模型，直接出现在原版按键页。
- 玩家改键、恢复默认和冲突提示都复用原版 `UIKeyEntry` 行为。
- 回调异常会记录到 ErrorWindow 系统，不会静默吞掉或直接打断整条 update 流程。
- 同一套 descriptor 能表达按下、按住、释放三种触发时机。
- 按键身份由 `OwnerModGuid` 和 `Id` 共同确定，不同模组可以使用同名 `Id` 而互不覆盖。

## 功能：注册按键绑定

```csharp
KeyBinds.Register(
    id: "example-toggle",
    ownerModGuid: "com.example.my-mod",
    displayName: "ExampleToggle",
    defaultKey: "Ctrl+K",
    callback: TogglePanel,
    action: CoreKeyAction.Press,
    conflictGroup: 100,
    displayPageId: "com.example.settings");
```

`DefaultKey` 使用 Unity `KeyCode` 名称，可带简单 `Ctrl`、`Alt`、`Shift` 修饰。`Action` 可以是 `Press`、`Hold` 或 `Release`。`ConflictGroup` 会写入原版 `BuiltinKey.conflictGroup`，冲突判断交给原版按键页。`displayPageId` 只作为旧 API 兼容参数保留，不再控制显示位置。需要先构造或缓存完整声明时，仍可使用 `KeyBinds.Register(new KeyBindDescriptor(...))`。

## 调用后 DSPCore 会怎么处理

- 注册阶段按 `OwnerModGuid` + `Id` 保存 descriptor；同一模组的同一 `Id` 后一次注册会替换前一次，不同模组的同名 `Id` 各自保留。null 描述、空 `Id` 或空归属 GUID 会在 registry 入口抛参数异常且不改变版本和快照。
- `CanOverride=true` 时，DSPCore 会在原版按键列表里追加一个 `BuiltinKey`，并扩展 `GameOption.overrideKeys` / `VFInput.override_keys` 容量。
- 原版按键页会创建对应 `UIKeyEntry`，玩家改键后 DSPCore 把自定义键保存到 `BepInEx/config/DSPCore/keybinds.dat`，不写入原版 options.xml 的 256 以内键区。
- 每帧 update 时，DSPCore 会优先读取原版 overrideKeys 中的玩家覆盖值；未覆盖时回落 `DefaultKey`。
- 仅当游戏正在运行、已加载 `GameMain.data`，且不在主菜单演示、过场或 `LoadDemoIndex != 0` 的演示中时才触发回调；主菜单期间仍会完成按键注册和数组扩容，供按键页显示。
- 修饰键精确匹配：绑定声明了 `Ctrl` / `Alt` / `Shift` 时，额外按住未声明的修饰键不会触发按下或按住；释放类绑定在额外修饰键仍按住时也不会触发。
- 主键本身是 `LeftControl`、`LeftAlt`、`LeftShift` 等修饰键时，触发判定会把主键自身的修饰位算作合法修饰位。
- 玩家改键按按键名称保存和恢复；即使多个模组晚注册或注册顺序变化，保存的覆盖值仍会匹配到当前按键 ID。
- 根据 `Action` 调用 `Input.GetKeyDown`、`Input.GetKey` 或 `Input.GetKeyUp`。
- 回调抛异常时，DSPCore 会按 `OwnerModGuid` 记录错误报告。

## 这个模块不负责什么

- `ConflictGroup` 交给原版 UI 做同组冲突提示，不会自动改键、禁用回调或决定哪个模组优先。
- `displayPageId` 不再影响玩家 UI；按键绑定统一显示在原版按键页。
- 回调应保持短小；昂贵扫描或复杂状态机应交给你的模组后续 update 处理。
- 无效玩家配置会写 warning 并回落默认键；默认键也无效时会跳过该绑定。

## 示例

- `Examples/KeyBindRegistration.md`
- `Examples/KeyBindRegistrationExample.cs`
