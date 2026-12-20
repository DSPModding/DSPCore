using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 描述一条对原版或自定义星球主题（ThemeProto）执行矿脉分布或环境参数修改的规则。
/// Describes a modifier rule applied to one or all planet themes (ThemeProto) for vein distribution or environment adjustments.
/// </summary>
/// <param name="OwnerModGuid">所属模组 GUID。Owning mod GUID.</param>
/// <param name="ThemeId">目标主题 ID；为 null 时作用于所有主题。Target theme ID, or null to target all themes.</param>
/// <param name="Modifier">主题修改回调。Theme modification callback.</param>
/// <param name="Priority">执行优先级（数值越小越先执行）。Execution priority (lower runs earlier).</param>
internal sealed record PlanetThemeModifierDescriptor(
    string OwnerModGuid,
    int? ThemeId,
    Action<ThemeProto> Modifier,
    int Priority = 0);

/// <summary>
/// 管理星球主题与矿脉分布修改器声明。
/// Manages planet theme and vein distribution modifier declarations.
/// </summary>
internal sealed class PlanetThemeRegistry
{
    private readonly object sync = new();
    private readonly List<(int Order, PlanetThemeModifierDescriptor Descriptor)> modifiers = new();
    private int nextOrder;

    /// <summary>
    /// 注册一条星球主题修改器。
    /// Registers a planet theme modifier.
    /// </summary>
    public void Register(PlanetThemeModifierDescriptor descriptor)
    {
        if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid)) throw new ArgumentException("Owner mod GUID cannot be empty.", nameof(descriptor));
        if (descriptor.Modifier == null) throw new ArgumentNullException(nameof(descriptor.Modifier));

        lock (sync)
        {
            modifiers.Add((nextOrder++, descriptor));
        }
    }

    /// <summary>
    /// 按优先级与注册顺序获取全部星球主题修改器快照。
    /// Gets all registered planet theme modifiers ordered by priority and registration order.
    /// </summary>
    public IReadOnlyList<PlanetThemeModifierDescriptor> GetOrdered()
    {
        lock (sync)
        {
            return modifiers
                .OrderBy(item => item.Descriptor.Priority)
                .ThenBy(item => item.Order)
                .Select(item => item.Descriptor)
                .ToArray();
        }
    }

    internal void ResetForTests()
    {
        lock (sync)
        {
            modifiers.Clear();
            nextOrder = 0;
        }
    }
}

/// <summary>
/// 星球主题与矿脉分布修改入口；在自定义矿脉加载完成后按优先级自动执行。
/// Author-facing entry point for modifying planet themes and vein distributions after custom veins are applied.
/// </summary>
public static class ModPlanetThemeExtensions
{
    /// <summary>
    /// 注册针对指定星球主题 ID 的矿脉分布或环境参数修改回调。
    /// Registers a modifier callback targeting a specific planet theme ID.
    /// </summary>
    public static void ModifyPlanetTheme(this ModContext mod, int themeId, Action<ThemeProto> modifier, int priority = 0)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.PlanetThemes.Register(new PlanetThemeModifierDescriptor(mod.Guid, themeId, modifier, priority));
    }

    /// <summary>
    /// 注册作用于所有星球主题的矿脉分布或环境参数修改回调。
    /// Registers a modifier callback applied to all planet themes.
    /// </summary>
    public static void ModifyAllPlanetThemes(this ModContext mod, Action<ThemeProto> modifier, int priority = 0)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.PlanetThemes.Register(new PlanetThemeModifierDescriptor(mod.Guid, null, modifier, priority));
    }
}
