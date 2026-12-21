using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;

namespace DSPCore;

public static partial class DspCore
{
    /// <summary>从插件取得 GUID、配置和资源目录，一次声明模组类型和附加独占域。Binds plugin identity, config and assets with its required kind and optional exclusive domains.</summary>
    public static ModContext Bind(BaseUnityPlugin plugin, ModKind kind, Action<ModBinding>? configure = null)
    {
        if (plugin == null) throw new ArgumentNullException(nameof(plugin));
        if (kind is not (ModKind.Standard or ModKind.VanillaOverhaul)) throw new ArgumentOutOfRangeException(nameof(kind));
        var binding = new ModBinding();
        configure?.Invoke(binding);
        return binding.Apply(plugin, kind);
    }

    /// <summary>绑定指定程序集、配置和资源根目录的模组。Binds a mod with an explicit assembly, configuration and resource root.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static ModContext Bind(string modGuid, ModKind kind, string? rootPath = null, Assembly? assembly = null,
        ConfigFile? config = null, params string[] exclusiveDomains) =>
        new(modGuid, kind, rootPath ?? string.Empty, assembly ?? Assembly.GetCallingAssembly(), config, exclusiveDomains);
}

/// <summary>在插件绑定时声明资源目录、独占域和初始策略。Configures assets, exclusive domains and initial policies before binding.</summary>
public sealed class ModBinding
{
    private readonly List<(ExclusiveDomain Domain, string? Reason)> claims = new();
    private readonly List<(ExclusiveDomain Domain, string Partner)> partners = new();
    private string? assets;
    private bool blockUpload;
    private bool disableAchievements;
    private string? reason;

    internal ModBinding() { }

    /// <summary>指定相对插件目录的资源根，默认使用插件目录。Sets an asset root relative to the plugin directory, which is the default.</summary>
    public ModBinding Assets(string path)
    {
        assets = ModContext.RequireText(path, nameof(path));
        return this;
    }

    /// <summary>声明额外独占域，可附加玩家可读原因。Claims an additional exclusive domain with an optional reason for players.</summary>
    public ModBinding Exclusive(ExclusiveDomain domain, string? reason = null)
    {
        claims.Add((domain ?? throw new ArgumentNullException(nameof(domain)), reason));
        return this;
    }

    /// <summary>声明指定域中的兼容模组，不影响资源冲突检查。Allows a partner in one domain without waiving resource conflicts.</summary>
    public ModBinding CompatibleWith(ExclusiveDomain domain, string partnerGuid)
    {
        partners.Add((domain ?? throw new ArgumentNullException(nameof(domain)), ModContext.RequireText(partnerGuid, nameof(partnerGuid))));
        return this;
    }

    /// <summary>禁止银河系和排行榜上传，保留成就。Blocks Milky Way and leaderboard uploads independently of achievements.</summary>
    public ModBinding BlockCompetitiveUpload()
    {
        blockUpload = true;
        return this;
    }

    /// <summary>同时禁用本地和平台原版成就写入。Disables both local and platform vanilla achievement writes.</summary>
    public ModBinding DisableVanillaAchievements(string? reason = null)
    {
        disableAchievements = true;
        this.reason = reason;
        return this;
    }

    internal ModContext Apply(BaseUnityPlugin plugin, ModKind kind)
    {
        var mod = ModContext.FromPlugin(plugin, kind, assets);
        foreach (var claim in claims) DspCore.Diagnostics.ClaimExclusiveDomain(mod.Guid, claim.Domain.Id, claim.Reason);
        foreach (var partner in partners) DspCore.Diagnostics.DeclareDomainCompatibleWith(mod.Guid, partner.Domain.Id, partner.Partner);
        if (blockUpload) mod.SetCompetitiveUploadBlocked(true);
        if (disableAchievements) mod.SetVanillaAchievementsEnabled(false, reason);
        return mod;
    }
}
