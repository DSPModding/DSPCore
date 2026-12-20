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
        RootPath = ResourcePaths.Normalize(rootPath);
        Assembly = assembly ?? throw new ArgumentNullException(nameof(assembly));
        DspCore.Diagnostics.Bind(Guid, kind, Assembly, exclusiveDomains);
        Kind = kind;
        Config = configFile;
        Resources = ModResources.Pack(Guid, RootPath, Assembly);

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

    /// <summary>绑定时声明的模组类型。The mod kind declared at binding.</summary>
    public ModKind Kind { get; }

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

    /// <summary>为当前模组声明独占域和兼容模组。Claims an exclusive domain and lists compatible mods for this mod.</summary>
    public void ClaimExclusiveDomain(string domainId, string? reason = null, params string[] compatibleModGuids) =>
        DspCore.Diagnostics.ClaimExclusiveDomain(Guid, domainId, reason, compatibleModGuids);

    /// <summary>追加当前模组在指定域内的兼容列表。Adds compatible mods to this mod's domain claim.</summary>
    public void DeclareDomainCompatibleWith(string domainId, params string[] compatibleModGuids) =>
        DspCore.Diagnostics.DeclareDomainCompatibleWith(Guid, domainId, compatibleModGuids);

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
    public string RootPath { get; }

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

    internal static ModContext FromPlugin(BaseUnityPlugin plugin, ModKind kind, string? assetsSubdir, string[] exclusiveDomains)
    {
        if (plugin == null)
        {
            throw new ArgumentNullException(nameof(plugin));
        }

        var guid = plugin.Info?.Metadata?.GUID;
        if (string.IsNullOrWhiteSpace(guid))
        {
            throw new ArgumentException("Plugin metadata GUID is required.", nameof(plugin));
        }

        var pluginDirectory = !string.IsNullOrWhiteSpace(plugin.Info?.Location)
            ? Path.GetDirectoryName(plugin.Info!.Location) ?? string.Empty
            : string.Empty;
        var rootPath = string.IsNullOrWhiteSpace(assetsSubdir)
            ? pluginDirectory
            : string.IsNullOrWhiteSpace(pluginDirectory)
                ? assetsSubdir!
                : Path.Combine(pluginDirectory, assetsSubdir!);
        return new ModContext(guid!, kind, rootPath, plugin.GetType().Assembly, plugin.Config, exclusiveDomains);
    }
}
