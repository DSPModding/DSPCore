using System;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;

namespace DSPCore;

/// <summary>
/// 绑定单个模组的作用域上下文，自动复用模组 GUID、资源根、程序集与配置文件，大幅减少重复模板参数。
/// Scoped authoring context bound to a single mod, automatically reusing its GUID, asset root, assembly, and ConfigFile to eliminate boilerplate.
/// </summary>
public sealed partial class ModContext
{
    internal ModContext(string modGuid, ModKind kind, string rootPath, Assembly assembly, ConfigFile? configFile, params string[] exclusiveDomains)
    {
        if (string.IsNullOrWhiteSpace(modGuid))
        {
            throw new ArgumentException("Mod GUID cannot be empty.", nameof(modGuid));
        }

        Guid = modGuid.Trim();
        PluginDirectory = ResourcePaths.Normalize(rootPath);
        Assembly = assembly ?? throw new ArgumentNullException(nameof(assembly));
        DspCore.Diagnostics.Bind(Guid, kind, Assembly, exclusiveDomains);
        Config = configFile;
        Resources = ModResources.Pack(Guid, PluginDirectory, Assembly);

        if (!string.IsNullOrWhiteSpace(RootPath))
        {
            Resources.Root(Guid + ".root", Guid);
        }
    }

    /// <summary>
    /// 所属模组 GUID。
    /// Owning mod GUID.
    /// </summary>
    public string Guid { get; }

    /// <summary>读取当前模组类型，未声明整体重制时为普通模组。Reads the current mod kind, defaulting to Standard until an overhaul is declared.</summary>
    internal ModKind Kind => DspCore.Diagnostics.GetKind(Guid);

    /// <summary>本模组是否已声明整体重制。Indicates whether this mod claims a total overhaul.</summary>
    public bool IsVanillaOverhaul => Kind == ModKind.VanillaOverhaul;

    /// <summary>
    /// 指定当前模组在 DSPCore 界面（如「模组开局设定」「模组设置」）中显示的本地化键或显示名。
    /// Sets the localization key or display name shown for this mod across DSPCore UI surfaces such as Mod Start Options and Mod Settings.
    /// </summary>
    /// <param name="displayNameKey">模组显示名称的本地化键。Localization key for the mod display name.</param>
    /// <returns>当前模组上下文以支持链式调用。Current mod context for fluent chaining.</returns>
    public ModContext SetDisplayName(string displayNameKey)
    {
        ModDisplayNameRegistry.Register(Guid, displayNameKey);
        return this;
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> localKeys = new(StringComparer.Ordinal);

    internal string LocalKey(string key)
    {
        var local = RequireText(key, nameof(key));
        if (local.IndexOf(':') >= 0) throw new ArgumentException("Expected a local key without a GUID prefix.", nameof(key));
        return localKeys.TryGetValue(local, out var id) ? id : localKeys.GetOrAdd(local, Guid + ":" + local);
    }

    internal static string QualifySimulationKey(string ownerModGuid, string key)
    {
        if (string.IsNullOrWhiteSpace(ownerModGuid))
        {
            throw new ArgumentException("Mod GUID cannot be empty.", nameof(ownerModGuid));
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("Simulation key cannot be empty.", nameof(key));
        }

        var trimmed = key.Trim();
        if (trimmed.StartsWith(":", StringComparison.Ordinal) || trimmed.EndsWith(":", StringComparison.Ordinal) ||
            trimmed.IndexOf("::", StringComparison.Ordinal) >= 0)
        {
            throw new ArgumentException("Simulation key cannot contain an empty segment.", nameof(key));
        }

        var prefix = ownerModGuid.Trim() + ":";
        return trimmed.StartsWith(prefix, StringComparison.Ordinal) ? trimmed : prefix + trimmed;
    }

    internal static string RequireText(string? value, string paramName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value cannot be empty.", paramName);
        }

        return value!.Trim();
    }

    /// <summary>
    /// 模组资源根路径。
    /// Mod asset root path.
    /// </summary>
    public string RootPath => Resources.RootPath;

    internal string PluginDirectory { get; }

    /// <summary>
    /// 模组程序集。
    /// Mod assembly.
    /// </summary>
    public Assembly Assembly { get; }

    /// <summary>
    /// 模组自身的 BepInEx 配置文件（若已绑定）。
    /// The mod's own BepInEx ConfigFile, when bound.
    /// </summary>
    public ConfigFile? Config { get; }

    /// <summary>
    /// 模组资源包短入口。
    /// Mod resource pack short entry.
    /// </summary>
    public ModResourcePack Resources { get; }

    internal static ModContext FromPlugin(BaseUnityPlugin plugin)
    {
        var guid = plugin.Info?.Metadata?.GUID;
        if (string.IsNullOrWhiteSpace(guid))
        {
            throw new ArgumentException("Plugin metadata GUID is required.", nameof(plugin));
        }

        var pluginDirectory = !string.IsNullOrWhiteSpace(plugin.Info?.Location)
            ? Path.GetDirectoryName(plugin.Info!.Location) ?? string.Empty
            : string.Empty;
        return new ModContext(guid!, ModKind.Standard, pluginDirectory, plugin.GetType().Assembly, plugin.Config);
    }
}

public static partial class ModExtensions
{
    private static string Owner(ModContext mod) => mod?.Guid ?? throw new ArgumentNullException(nameof(mod));
}

// Legacy saves and blueprints stored only the local ID. Never guess between owners.
internal sealed class LocalKeyIndex
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> aliases = new(StringComparer.Ordinal);

    internal void Register(string id)
    {
        var separator = id.LastIndexOf(':');
        if (separator < 0) return;
        string local = id.Substring(separator + 1);
        if (!aliases.TryAdd(local, id) && aliases[local] != id) aliases[local] = string.Empty;
    }

    internal string Resolve(string id) => id != null && aliases.TryGetValue(id, out var full) ? full : id!;

    internal static string Local(string id) => id.Substring(id.LastIndexOf(':') + 1);
    internal static string Owner(string id)
    {
        int separator = id.LastIndexOf(':');
        return separator > 0 ? id.Substring(0, separator) : id;
    }
}
