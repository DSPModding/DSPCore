using System;

namespace DSPCore;

/// <summary>
/// 蓝图和建筑参数能力的短入口。
/// Short entry point for blueprint and building parameter capabilities.
/// </summary>
public static class Blueprints
{
    /// <summary>
    /// 注册一个使用整数负载的建筑参数块适配器。
    /// Registers a building parameter block adapter using integer payloads.
    /// </summary>
    /// <param name="mod">已绑定的模组。Bound mod.</param>
    /// <param name="blockId">参数块稳定 ID。Stable block ID.</param>
    /// <param name="copy">从实体或预建筑复制整数负载。Copies integer payload from an entity or prebuild.</param>
    /// <param name="paste">把整数负载粘贴到实体。Pastes integer payload to an entity.</param>
    /// <param name="canPaste">可选粘贴检查。Optional paste check.</param>
    /// <param name="applyPrebuild">可选预建筑落地回调。Optional prebuild apply callback.</param>
    /// <param name="remapIds">在分享副本上转换原型编号。Maps prototype IDs on a copy for sharing.</param>
    public static void Blueprint(
        this ModContext mod,
        string blockId,
        Func<PlanetFactory, int, int[]?> copy,
        Action<PlanetFactory, int, int[]> paste,
        Func<PlanetFactory, int, int[], bool>? canPaste = null,
        Action<PlanetFactory, int, int[]>? applyPrebuild = null,
        Action<int[], Func<ProtoKind, int, int>>? remapIds = null)
    {
        if (copy == null) throw new ArgumentNullException(nameof(copy));
        if (paste == null) throw new ArgumentNullException(nameof(paste));
        blockId = ModContext.RequireText(blockId, nameof(blockId));
        mod.BlueprintBlock(blockId,
            (factory, objectId) =>
            {
                var data = copy(factory, objectId);
                return data == null ? null : new BuildingParameterBlock(blockId, data);
            },
            (factory, entityId, block) => paste(factory, entityId, block.Data),
            canPaste == null ? null : (factory, entityId, block) => canPaste(factory, entityId, block.Data),
            applyPrebuild == null ? null : (factory, entityId, block) => applyPrebuild(factory, entityId, block.Data),
            remapIds);
    }

    /// <summary>注册直接处理完整建筑参数块的回调。Registers callbacks that handle complete building parameter blocks.</summary>
    public static void BlueprintBlock(
        this ModContext mod,
        string blockId,
        Func<PlanetFactory, int, BuildingParameterBlock?> copy,
        Action<PlanetFactory, int, BuildingParameterBlock> paste,
        Func<PlanetFactory, int, BuildingParameterBlock, bool>? canPaste = null,
        Action<PlanetFactory, int, BuildingParameterBlock>? applyPrebuild = null,
        Action<int[], Func<ProtoKind, int, int>>? remapIds = null)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.Blueprints.Register(new BuildingParameterDescriptor(blockId, mod.Guid, copy, paste, canPaste, applyPrebuild)
        {
            RemapIds = remapIds
        });
    }
}
