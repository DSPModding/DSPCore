# 用纯资源 DLL 打包模组图标（适配 Thunderstore）

Thunderstore 安装包解压时会把 zip 内所有文件**扁平平铺**到插件目录（且部分非标准目录结构会被忽略），因此将 PNG 图片打包成独立的**纯资源 DLL**（如 `MyMod.Icons.dll`）是最稳妥、免打 Unity AssetBundle 的方案。DSPCore 原生支持一行挂载此类资源 DLL，并自动把 PNG 归一化为带 mipmap 的 `ARGB32` 贴图供原型图标图集与 `Resources.Load<Sprite>` 使用。

## 第一步：创建纯图片资源 DLL 项目（`.csproj` 模板）

新建一个不含业务代码的类库项目（例如 `MyMod.Icons.csproj`），只嵌入 PNG 文件：

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net472</TargetFramework>
    <AssemblyName>MyMod.Icons</AssemblyName>
    <RootNamespace>MyMod.Icons</RootNamespace>
    <GenerateAssemblyInfo>false</GenerateAssemblyInfo>
  </PropertyGroup>

  <ItemGroup>
    <!-- 将 icons/ 目录下所有 PNG 嵌入 DLL -->
    <!-- 例如 icons/super-coil.png 会生成嵌入资源名：MyMod.Icons.icons.super-coil.png -->
    <EmbeddedResource Include="icons\**\*.png" />
  </ItemGroup>
</Project>
```

> **推荐做法（去掉多余子目录前缀）**：如果希望嵌入名更短、且避免子目录里的 `-` 或空格被 MSBuild 自动转成 `_`，可以直接使用 `LogicalName`：
> ```xml
> <ItemGroup>
>   <EmbeddedResource Include="icons\*.png" LogicalName="MyMod.Icons.%(Filename)%(Extension)" />
> </ItemGroup>
> ```
> 这样 `icons/super-coil.png` 的嵌入资源名固定为 `MyMod.Icons.super-coil.png`。

## 第二步：Thunderstore 打包放置位置

把编译产物 `MyMod.Icons.dll` 与主插件 `MyMod.dll` 放在同一个发布包内即可（无论扁平平铺在同一目录，还是放到子目录）：

- 不含 `[BepInPlugin]` 的纯资源 DLL 不会被 BepInEx 报错加载；
- DSPCore 调用 `mod.Resources.MountResourceAssembly("MyMod.Icons.dll", ...)` 时会自动按以下顺序查找文件：
  1. 模组登记的资源根路径；
  2. 插件 DLL 所在目录（含 Thunderstore 平铺目录）；
  3. 已加载到当前 `AppDomain` 的同名程序集。

## 第三步：在插件 `Awake` 中一行挂载并使用

```csharp
using BepInEx;
using DSPCore;
using UnityEngine;

[BepInPlugin(Guid, "MyMod", "1.0.0")]
[BepInDependency(DSPCorePlugin.PluginGuid)]
public sealed class MyModPlugin : BaseUnityPlugin
{
    public const string Guid = "com.example.mymod";

    private void Awake()
    {
        var mod = DspCore.Bind(this, ModKind.Standard);

        // 参数1：资源 DLL 文件名（同目录自动查找）或直接传已加载的 Assembly
        // 参数2：DLL 内嵌入资源名前缀（须包含末尾点号，如 "MyMod.Icons."）
        // 参数3：映射成的 Unity Resources.Load 虚拟路径前缀（必须以 / 结尾）
        mod.Resources.MountResourceAssembly("MyMod.Icons.dll", "MyMod.Icons.", "Assets/mymod/icons/");

        // 在数据阶段直接引用虚拟路径（去掉 .png 后缀）：
        mod.Resources.Text("super-coil", "zhCN", "超级线圈");
        mod.Resources.Text("super-coil", "enUS", "Super Coil");
        mod.Data(data =>
        {
            data.CreateItem("super-coil", EItemType.Component, 100,
                "Assets/mymod/icons/super-coil", "scoil", GridIndexes.From(1, 8, 1));
        });
    }

    // 任意自定义 UI 代码里也可以直接加载同一个缓存 Sprite：
    public static Sprite GetCoilSprite() => Resources.Load<Sprite>("Assets/mymod/icons/super-coil");
}
```

## 常见踩坑提醒

1. **子目录连字符转义**：若未使用 `LogicalName`，文件夹名 `my-icons/a.png` 会被 C# 编译器转成 `MyMod.Icons.my_icons.a.png`（连字符 `-` 变下划线 `_`），但**文件名本身不转义**。推荐用上面展示的 `LogicalName` 写法一劳永逸。
2. **前缀末尾符号**：`resourcePrefix` 通常以 `.` 结尾（如 `"MyMod.Icons."`），虚拟路径前缀必须使用正斜杠且以 `/` 结尾（如 `"Assets/mymod/icons/"`）。
3. **挂载时机**：务必在插件 `Awake`（原型预加载前）完成挂载。
4. **零分配与图集安全**：DSPCore 对未命中的 `Resources.Load` 路径保持零分配，并在解码 PNG 后自动转为带 mipmap 的 `ARGB32`，可直接进原版物品图集而不会出现黑图或压缩失真。
