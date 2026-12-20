# Tutorial Registration

Tutorials is the guide/tutorial proto registration entry point. It only represents the author-facing capability of registering `TutorialProto` or equivalent guide protos; phase timing is owned by DataPhases, and LDB insertion/cache rebuilds are handled by `Systems/Content/ProtoPipeline/`.

## What This Module Provides

- Use `mod.RegisterTutorial(proto, ProtoStableId.Of("key"))` for stable allocation or `data.RegisterTutorial(proto)` in the current phase. Both return the same object.
- `mod.RegisterTutorial(tutorialProto, ...)` registers the guide and returns the same object, so it can be chained with nearby field configuration.

## Capability: Object-Centric Registration

```csharp
mod.RegisterTutorial(
    tutorialProto,
    phase: CoreDataPhase.DataFinalFixes,
    purpose: "Show example machine guide");
```

`RegisterTutorial(...)` only registers the current guide with DSPCore's ProtoPipeline. Guide content, trigger conditions, chain relationships, and localization keys still need to be prepared by the author according to DSP semantics.

## Capability: Registration in a Data Phase

```csharp
mod.DataFinalFixes(data => data.RegisterTutorial(tutorialProto, "Show example machine guide"));
```

When a data phase callback declares several protos together, `ProtoPhaseContext.RegisterTutorial(...)` also remains available.

## Boundaries

- This module does not create `TutorialProto` objects automatically.
- Items, recipes, techs, and localization text belong to Items, Recipes, Techs, and Resources.
- Runtime business UI and player navigation logic are outside this module.

## Examples

- `Examples/TutorialAuthoring.md`
- `Examples/TutorialAuthoringExample.cs`
