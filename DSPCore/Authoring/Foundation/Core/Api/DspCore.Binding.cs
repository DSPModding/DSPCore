using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;

namespace DSPCore;

public static partial class DspCore
{
    /// <summary>从插件取得身份、配置和资源目录，重复绑定同一实例返回原上下文。Binds a plugin with its identity, configuration and directory, reusing the context for the same instance.</summary>
    public static ModContext Bind(BaseUnityPlugin plugin)
    {
        if (plugin == null) throw new ArgumentNullException(nameof(plugin));
        return Diagnostics.PluginContexts.GetValue(plugin, ModContext.FromPlugin);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static ModContext Bind(string modGuid, ModKind kind, string? rootPath = null, Assembly? assembly = null,
        ConfigFile? config = null, params string[] exclusiveDomains) =>
        new(modGuid, kind, rootPath ?? string.Empty, assembly ?? Assembly.GetCallingAssembly(), config, exclusiveDomains);
}
