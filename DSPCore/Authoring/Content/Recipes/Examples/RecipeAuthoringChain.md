# RecipeAuthoringChain

本场景用于把已经准备好的 `RecipeProto` 接入 DSPCore 的作者侧短链路。

## 适用时机

- 配方字段已经由模组按 DSP 语义准备好。
- 需要给配方设置分页位置、绑定图标并注册到 ProtoPipeline。
- 在 `mod.CreateProtos(...)` 回调内先声明物品，再调用 `data.RegisterRecipe`。

## 关键参数

- `RecipeProto`：要注册的配方原型。
- `TabSlot` / `tab`、`row`、`index`：用于生成原版 `GridIndex`。
- `mod.Resources.FromDirectory(".")` 从当前资源根读取本地开发文件。
- 新配方必须在 `CreateProtos` 结束前登记。

## 运行时前提

本地开发时，在资源根下准备 `icons/example-recipe.png`。在 `Awake` 调用 `RecipeAuthoringChainExample.Register(mod, recipeProto, tab)`，当场写入图标路径、文本标签和格位。到 `CreateProtos` 才登记配方。

发行时可将同一张图以 `icons/example-recipe.png` 嵌入 `Example.Icons.dll`，与插件平铺。把来源改为 `mod.Resources.FromAssembly("Example.Icons.dll")` 即可，保留 `source.Path("icons/example-recipe")`。

## 常见误用

- 不要把 Recipes 当成自动构造器；它不填充 `RecipeProto` 的业务字段。
- 不要在 Recipes 中声明机器可用性限制；自定义配方类型和机器过滤属于 GameEnums。

代码示例见 `RecipeAuthoringChainExample.cs`。
