# 图标

把嵌入 PNG、本地 PNG 目录或 AssetBundle 挂载为 Unity 资源路径。DSPCore 负责加载和缓存精灵，并在创建图集前把最终路径对应的图标应用到原型。模组无需给每个图标分配独立编号。

## 在构建器中选择图标

物品、配方和科技构建器都支持 `.Icon("Assets/example/icons/iron", fallbackPath: "Icons/Tech/1134")`。两个参数都接受挂载路径、原版 Resources 路径或相对于模组资源根目录的 PNG 文件。主图加载失败才会尝试备用路径。再次调用 `Icon` 会同时替换主图和备用图，旧路径迟挂也不会覆盖新选择。

原版或挂载图标解析成功后，可从 `Proto.IconPath` 取出路径复用。直接读取 PNG 文件时只绑定精灵，路径留空。需要复用路径时请先挂载目录。配方要继承首个产物的图标时，省略 `Icon` 调用。

## 已有原型换图

```csharp
var mod = DspCore.Bind(this);
var source = mod.Resources.FromAssembly("Example.Resource.dll");
mod.ModifyProtos(data =>
{
    var item = data.GetItem(1001);
    if (item != null) item.IconPath = source.Path("icons/iron");
});
```

示例使用清单名 `Example.Icons.iron.png`。若图片在插件内，用 `mod.Resources.FromAssembly(mod.Assembly)`。也可用 `FromAssetBundle` 或 `FromDirectory` 打开其他来源，详见[路径规则](../../Foundation/Resources/README.md#虚拟图标路径)。新原型创建时同样可以传入完整虚拟路径。UI 可用 `ModResources.TryGetIcon(path, out var sprite)` 或 `Resources.Load<Sprite>(path)` 复用精灵。

请在插件 Awake 挂载资源，在 ModifyProtos 或 FinalizeProtos 修改已有原型。虚拟路径忽略大小写，使用正斜杠并省去扩展名。框架在图集生成前检查物品、配方、科技和信号的 `IconPath`。命中挂载时更新已缓存的精灵，未命中时保留原有处理。原版教程没有图标字段。

独立配方图标优先，路径为空且未单独绑定图标的配方继承首个产物的精灵。物品只给缺少图标的建筑模型补图。重新挂载会替换同一模组在该前缀下的缓存，其他模组不能占用同一前缀。图集生成后改路径或重新挂载不会自动重建图集。

## 传送带货物材质

用 `item.SetCargoIconDesc(desc)` 配置 `IconToolNew.IconDesc`。框架复制材质字段，可在分配最终编号前调用。重复设置以最后一次为准。`SetCargoColors(face, side)` 只指定正面和侧面颜色，其余字段使用默认值。图集创建时框架按最终物品编号写入材质参数，图片像素保持不变。

```csharp
desc.metallic = 0.8f;
desc.smoothness = 0.5f;
item.SetCargoIconDesc(desc);
```

## 图集容量与贴图格式

创建或重建 IconSet 时，DSPCore 统计物品、矿脉、配方、科技和信号的图标。同一精灵或同一贴图区域只算一次。预留 0 号空格后，选能容纳全部图标的最小正方形，单边 25 至 64 格。624 个图标用 25×25，625 个用 26×26，700 个用 27×27。每格 80×80 像素。已加载的图集要等销毁并重新创建时才会调整大小。

材质缓冲区、文本 UV、UI 与世界着色器使用同一实际网格。D3D11 补丁不可用或失败时沿用当前着色器的网格，初始为 25。64×64 最多容纳 4095 个图标。容量不足时信号优先于科技，溢出图标指向 0 号空格并记录警告。

PNG 解码后转为带 mipmap 的 `ARGB32`，使用双线性过滤和 Clamp 边界。包内纹理保留导入格式。图集写入时，非 `ARGB32` 或非 `80×80` 图标通过临时 `RenderTexture` 采样。请在使用期间保持 AssetBundle 已加载。

[换图示例](Examples/IconSetRegistration.md) · [挂载三类来源](Examples/VirtualIconMounts.md) · [打包资源 DLL](Examples/ResourceDllPackaging.md)
