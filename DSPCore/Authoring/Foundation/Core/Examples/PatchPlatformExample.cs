using DSPCore;

namespace ExampleMod;

// 本文件是文档示例，不参与 DSPCore 编译。
// This file is a documentation example and is excluded from DSPCore compilation.
//
// 用途：
// - mod.Patch 声明普通条件补丁。
// - mod.PatchForPlugin 声明依赖其他插件的补丁。
// - descriptor 路径仍保留给批量注册或高级配置。
//
// Usage:
// - Use mod.Patch for normal conditional patches.
// - Use mod.PatchForPlugin for integration patches that require another plugin.
// - Keep concrete Harmony patch code in your mod runtime or owning DSPCore system.
public static class PatchPlatformExample
{
    public static void Register(ModContext mod)
    {
        mod.Patch(
            id: "example.core-patch",
            apply: ApplyCorePatch,
            description: "Apply example runtime patch.",
            isEnabled: IsFeatureEnabled,
            getDisabledReason: GetDisabledReason);

        mod.PatchForPlugin(
            id: "example.target-plugin-integration",
            requiredPluginGuid: "com.example.target-plugin",
            apply: ApplyTargetPluginIntegration,
            description: "Enable integration when the target plugin is loaded.",
            minimumPluginVersion: "1.2.0");
    }

    private static void ApplyCorePatch()
    {
        // Create or use your own Harmony instance here when the integration needs method patches.
    }

    private static void ApplyTargetPluginIntegration()
    {
    }

    private static bool IsFeatureEnabled()
    {
        return true;
    }

    private static string GetDisabledReason()
    {
        return "example feature is disabled";
    }
}
