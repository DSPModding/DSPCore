# 指引注册

Tutorials 是指引或教程原型注册入口。它只表达“注册 TutorialProto 或同类指引 proto”这一个作者能力；四阶段执行时机由 DataPhases 提供，底层写入和缓存重建由 `Systems/Content/ProtoPipeline/` 处理。

## 登记指引

用 `data.RegisterTutorial("machine-guide", tutorialProto)` 分配稳定编号，用 `data.RegisterTutorial(tutorialProto)` 保留原编号。两者都返回原对象。在 `CreateProtos` 中先声明引用的内容，再登记指引。

```csharp
mod.CreateProtos(data => data.RegisterTutorial("machine-guide", tutorialProto));
```

指引内容、触发条件、前后链路和本地化键由作者准备。新指引也可用 `data.CreateTutorial(stableId, layoutFileName, determinatorName, ...)` 直接创建并登记。`stableId` 可传本地键或带优先编号和旧键的 `ProtoStableId`。

## 示例

- `Examples/TutorialAuthoring.md`
- `Examples/TutorialAuthoringExample.cs`
