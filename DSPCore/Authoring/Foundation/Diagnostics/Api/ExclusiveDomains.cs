using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>模组声明的类型，默认为普通模组。The declared mod kind, defaulting to Standard.</summary>
internal enum ModKind
{
    /// <summary>普通模组，仍参与资源冲突检查。A regular mod subject to resource conflict checks.</summary>
    Standard = 1,
    /// <summary>独占原版整体重制域。Claims exclusive ownership of the vanilla overhaul domain.</summary>
    VanillaOverhaul = 2
}

/// <summary>提供模组共用的独占域标识。Provides shared identifiers for exclusive mod domains.</summary>
public sealed class ExclusiveDomain
{
    private ExclusiveDomain(string id) => Id = id;

    /// <summary>用于诊断的域标识。Domain identifier used in diagnostics.</summary>
    public string Id { get; }
    /// <summary>星系生成。Galaxy generation.</summary>
    public static ExclusiveDomain GalaxyGeneration { get; } = new(ExclusiveDomains.GalaxyGeneration);
    /// <summary>科技树重制。Technology tree overhaul.</summary>
    public static ExclusiveDomain TechTreeOverhaul { get; } = new(ExclusiveDomains.TechTreeOverhaul);

    /// <summary>创建自定义独占域，整体重制使用 AsVanillaOverhaul 声明。Creates a custom domain, reserving total conversions for AsVanillaOverhaul.</summary>
    public static ExclusiveDomain Custom(string id)
    {
        id = ModContext.RequireText(id, nameof(id));
        if (id.StartsWith("resource:", StringComparison.OrdinalIgnoreCase) || id.Equals(ExclusiveDomains.VanillaOverhaul, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Reserved domain. Use mod.AsVanillaOverhaul() for a total conversion.", nameof(id));
        if (id.Equals(GalaxyGeneration.Id, StringComparison.OrdinalIgnoreCase)) return GalaxyGeneration;
        if (id.Equals(TechTreeOverhaul.Id, StringComparison.OrdinalIgnoreCase)) return TechTreeOverhaul;
        return new ExclusiveDomain(id);
    }
}

internal static class ExclusiveDomains
{
    /// <summary>原版整体重制。Overhaul of the base game.</summary>
    public const string VanillaOverhaul = "vanilla:overhaul";
    /// <summary>星系生成。Galaxy generation.</summary>
    public const string GalaxyGeneration = "vanilla:galaxy-gen";
    /// <summary>科技树重制。Technology tree overhaul.</summary>
    public const string TechTreeOverhaul = "vanilla:tech-tree";
}

/// <summary>记录一个模组的独占域声明快照。Captures one mod's exclusive domain claim.</summary>
internal sealed class ExclusiveDomainClaim
{
    internal ExclusiveDomainClaim(string domain, string owner, string? reason, IReadOnlyList<string> compatible)
    {
        DomainId = domain;
        OwnerModGuid = owner;
        Reason = reason;
        CompatibleModGuids = compatible;
    }

    /// <summary>独占域标识。The exclusive domain ID.</summary>
    public string DomainId { get; }
    /// <summary>声明方模组 GUID。The claiming mod GUID.</summary>
    public string OwnerModGuid { get; }
    /// <summary>作者提供的独占原因。The author's optional rationale.</summary>
    public string? Reason { get; }
    /// <summary>声明方在此域中认可的兼容模组。Mods the owner accepts in this domain.</summary>
    public IReadOnlyList<string> CompatibleModGuids { get; }

    internal string Describe() => Reason == null ? OwnerModGuid : $"{OwnerModGuid} ({Reason})";
}

/// <summary>同一独占域内尚未声明兼容的一对模组。A pair of claims without declared compatibility in one domain.</summary>
internal sealed class ExclusiveDomainConflict
{
    internal ExclusiveDomainConflict(ExclusiveDomainClaim first, ExclusiveDomainClaim second)
    {
        First = first;
        Second = second;
    }

    /// <summary>双方声明的独占域。The shared exclusive domain.</summary>
    public string DomainId => First.DomainId;
    /// <summary>第一份声明。The first claim.</summary>
    public ExclusiveDomainClaim First { get; }
    /// <summary>第二份声明。The second claim.</summary>
    public ExclusiveDomainClaim Second { get; }
}
