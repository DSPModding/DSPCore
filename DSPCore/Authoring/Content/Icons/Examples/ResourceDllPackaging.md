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

在插件 Awake 中选择程序集并挂载。 / Select and mount the assembly in the plugin's Awake.

```csharp
var mod = DspCore.Bind(this).UseResourceAssembly("MyMod.Icons.dll");
mod.Resources.MountResourceAssembly("MyMod.Icons", "Assets/mymod/icons/");
var sprite = UnityEngine.Resources.Load<UnityEngine.Sprite>("Assets/mymod/icons/super-coil");
```

将 `icons/super-coil.png` 编译为 `MyMod.Icons.super-coil.png`，放置 DLL 时选择资源根或插件目录。检查清单名的大小写，虚拟路径省去 `.png`。另一种写法是向 `UseResourceAssembly` 传入已加载的 `Assembly`。

The example embeds `icons/super-coil.png` as `MyMod.Icons.super-coil.png`. Place the DLL in the resource root or plugin directory. Match the manifest prefix's case and omit `.png` from the virtual path. `UseResourceAssembly` also accepts a loaded `Assembly`.
