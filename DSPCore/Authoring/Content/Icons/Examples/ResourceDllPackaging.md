# 打包纯资源 DLL / Packaging a resource DLL

将 PNG 嵌入一个无插件入口的类库，和插件一起分发。设置 `LogicalName` 可以精确控制清单名。

Embed PNG files in a class library without a plugin entry point. Ship it alongside the plugin. Set `LogicalName` for predictable manifest names.

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net472</TargetFramework>
    <AssemblyName>MyMod.Icons</AssemblyName>
  </PropertyGroup>
  <ItemGroup>
    <EmbeddedResource Include="icons\*.png" LogicalName="MyMod.Icons.%(Filename)%(Extension)" />
  </ItemGroup>
</Project>
```

在 Awake 打开资源 DLL。 / Open the DLL in Awake.

```csharp
var mod = DspCore.Bind(this);
var source = mod.Resources.FromAssembly("MyMod.Icons.dll");
var sprite = source.Load<UnityEngine.Sprite>("icons/super-coil");
```

将 DLL 放在插件旁。`icons/super-coil.png` 的清单名为 `MyMod.Icons.super-coil.png`。

Place the DLL next to the plugin. The manifest name for `icons/super-coil.png` is `MyMod.Icons.super-coil.png`.
