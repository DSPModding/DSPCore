# 第一个 DSPCore 模组

[English](README-EN.md)

1. 安装 .NET 8 SDK 或更高版本，在测试配置中安装 BepInEx 和 DSPCore。把 `Templates/Starter` 整个复制到独立的开发目录。在 `plugins` 内构建会让 BepInEx 扫到编译产物。
2. 在 `Starter.csproj` 旁新建 `DefaultPath.props`，按实际位置填写下面的示例。`ProfileDir` 是包含 `BepInEx` 的目录，`DSPGameDir` 是包含 `DSPGAME.exe` 的目录。若模组管理器给包加了外层目录，将 `DSPCoreDir` 指向实际包含 `DSPCore.dll` 和 `DSPCore.xml` 的文件夹。本机路径只在本地保存。

```xml
<Project>
  <PropertyGroup>
    <ProfileDir>D:\DSP-Test</ProfileDir>
    <DSPGameDir>D:\Steam\steamapps\common\Dyson Sphere Program</DSPGameDir>
    <DSPCoreDir>$(ProfileDir)\BepInEx\plugins\DSPCore</DSPCoreDir>
  </PropertyGroup>
</Project>
```

3. 修改 `Plugin.cs` 中的 `BepInPlugin`，换成自己的唯一 GUID、名称和版本。保留 `BepInDependency`。插件在 `Awake` 调用一次 `DspCore.Bind(this)`，后续用 `mod` 注册功能。需要原版编号时，从开发资料的 `Templates/Vanilla` 任选一种语言，只复制该目录的 `Vanilla.cs` 到工程。多份文件会重复定义 `DSPCore.Vanilla`。
4. 在工程目录运行 `dotnet build Starter.csproj -c Release`。模板使用 C# 12 和 .NET Framework 4.7.2。只将 `bin/Release/Starter.dll` 放入测试配置的 `BepInEx/plugins/Starter/`，重启游戏，在 `BepInEx/LogOutput.log` 中查找自己的 GUID 和 `loaded with DSPCore`。

首次运行只记录绑定结果。继续开发时，打开开发资料中的 `DSPCore/Authoring/AI.md` 和各模块的 `Examples` 目录。需要额外 Unity 模块时，从游戏的 `DSPGAME_Data/Managed` 添加引用，并保持 `Private="false"`。

## 可选的独立资源程序集

把 `Templates/Resource` 复制到 Starter 的同级目录。在 Resource 内运行 `dotnet build Resource.csproj -c Release`，将 `bin/Release/Starter.Resource.dll` 放在插件 DLL 旁。在 `Awake` 绑定后加入以下两行即可读取两份语言表。

```csharp
var resources = mod.Resources.FromAssembly("Starter.Resource.dll");
mod.Localization.Load(resources, "Locale");
```
