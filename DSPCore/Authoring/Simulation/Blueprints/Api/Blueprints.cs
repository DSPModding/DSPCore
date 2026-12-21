using System;

namespace DSPCore;

/// <summary>设置蓝图参数的校验、落地和编号转换。Configures validation, construction and ID mapping for blueprint parameters.</summary>
public sealed class BlueprintOptions
{
    internal BlueprintOptions() { }

    /// <summary>判断能否粘贴到目标实体。Checks whether the target entity can accept the payload.</summary>
    public Func<PlanetFactory, int, int[], bool>? CanPaste { get; set; }

    /// <summary>预建筑建成后将参数应用到新实体。Applies parameters to the new entity after construction.</summary>
    public Action<PlanetFactory, int, int[]>? ApplyPrebuild { get; set; }

    /// <summary>在蓝图分享副本上转换原型编号。Maps prototype IDs on a copy for blueprint sharing.</summary>
    public Action<int[], Func<ProtoKind, int, int>>? RemapIds { get; set; }
}

/// <summary>注册蓝图和建筑参数。Registers blueprint and building parameters.</summary>
public static class Blueprints
{
    /// <summary>按稳定编号注册整数参数块，复制时返回空引用可跳过该块。Registers an integer block by stable ID and skips copying it when the callback returns null.</summary>
    public static void RegisterBlueprint(this ModContext mod, string blockId, Func<PlanetFactory, int, int[]?> copy,
        Action<PlanetFactory, int, int[]> paste, Action<BlueprintOptions>? configure = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (copy == null) throw new ArgumentNullException(nameof(copy));
        if (paste == null) throw new ArgumentNullException(nameof(paste));
        blockId = ModContext.RequireText(blockId, nameof(blockId));
        var options = new BlueprintOptions();
        configure?.Invoke(options);
        var canPaste = options.CanPaste;
        var applyPrebuild = options.ApplyPrebuild;
        DspCore.Blueprints.Register(new BuildingParameterDescriptor(blockId, mod.Guid,
            (factory, objectId) => copy(factory, objectId) is { } data ? new BuildingParameterBlock(blockId, data) : null,
            (factory, entityId, block) => paste(factory, entityId, block.Data),
            canPaste == null ? null : (factory, entityId, block) => canPaste(factory, entityId, block.Data),
            applyPrebuild == null ? null : (factory, entityId, block) => applyPrebuild(factory, entityId, block.Data))
        {
            RemapIds = options.RemapIds
        });
    }
}
