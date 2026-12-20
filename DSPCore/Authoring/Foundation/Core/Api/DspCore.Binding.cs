using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;

namespace DSPCore;

public static partial class DspCore
{
    /// <summary>从插件取得 GUID、配置和资源目录，一次声明模组类型和附加独占域。Binds plugin identity, config and assets with its required kind and optional exclusive domains.</summary>
    public static ModContext Bind(BaseUnityPlugin plugin, ModKind kind, string? assetsSubdir = null, params string[] exclusiveDomains) =>
        ModContext.FromPlugin(plugin, kind, assetsSubdir, exclusiveDomains);

    /// <summary>用模组 GUID 和调用方程序集绑定，适用于无法传入插件实例的入口。Binds a GUID and the calling assembly when no plugin instance is available.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static ModContext Bind(string modGuid, ModKind kind, params string[] exclusiveDomains) =>
        new(modGuid, kind, string.Empty, Assembly.GetCallingAssembly(), null, exclusiveDomains);

    /// <summary>绑定指定程序集、配置和资源根目录的模组。Binds a mod with an explicit assembly, configuration and resource root.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static ModContext Mod(string modGuid, ModKind kind, string? rootPath = null, Assembly? assembly = null,
        ConfigFile? config = null, params string[] exclusiveDomains) =>
        new(modGuid, kind, rootPath ?? string.Empty, assembly ?? Assembly.GetCallingAssembly(), config, exclusiveDomains);
}
