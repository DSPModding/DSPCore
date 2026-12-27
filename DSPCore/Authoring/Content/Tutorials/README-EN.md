# Tutorial Registration

Tutorials is the guide/tutorial proto registration entry point. It only represents the author-facing capability of registering `TutorialProto` or equivalent guide protos; phase timing is owned by DataPhases, and LDB insertion/cache rebuilds are handled by `Systems/Content/ProtoPipeline/`.

## Registering a guide

Use `data.RegisterTutorial("machine-guide", tutorialProto)` to assign a stable ID. `data.RegisterTutorial(tutorialProto)` keeps the supplied numeric ID. Both return the same object. Declare the referenced content and register the guide in `CreateProtos`.

```csharp
mod.CreateProtos(data => data.RegisterTutorial("machine-guide", tutorialProto));
```

Supply the content, trigger, relationships and localization. For a new guide `data.CreateTutorial(stableId, layoutFileName, determinatorName, ...)` creates and registers the object directly. Pass a local key or a `ProtoStableId` with a preferred ID and aliases.

## Examples

- `Examples/TutorialAuthoring.md`
- `Examples/TutorialAuthoringExample.cs`
