using System;
using DSPCore;

namespace ExampleMod;

internal static class ModuleDeclarationExample
{
    // 在 Awake 绑定后调用。Call after binding in Awake.
    internal static void Register(ModContext mod, Action initializeMachines, Action initializeCompatibility)
    {
        var machines = mod.RegisterModule(
            id: "machines",
            displayNameKey: "example.module.machines",
            initialize: initializeMachines,
            configure: b => b.Priority(100));

        // 直接复用返回的完整 ID。Reuse the full ID returned by registration.
        mod.RegisterModule(
            id: "compat.target-plugin",
            displayNameKey: "example.module.compat",
            initialize: initializeCompatibility,
            configure: b => b.After(machines));
    }
}
