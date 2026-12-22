using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者侧货物材质与图标图集诊断入口。
/// Author-facing cargo-material and icon-atlas diagnostics entry point.
/// </summary>
public static class Icons
{
    /// <summary>按物品编号登记货物材质。Registers a cargo material by item ID.</summary>
    public static void RegisterCargoIconDesc(this ModContext mod, int itemId, IconToolNew.IconDesc desc)
    {
        if (mod == null) throw new System.ArgumentNullException(nameof(mod));
        CargoIconColors.Register(itemId, desc);
    }

    /// <summary>
    /// 获取当前运行时图标图集单边网格数（原版为 25，超出 625 个图标时自动扩容至 32/40/50/64）。
    /// Gets the active runtime IconSet atlas grid count per axis (25 in vanilla, auto-expanded to 32/40/50/64 when exceeding 625 icons).
    /// </summary>
    public static int AtlasGridCount => IconSetAtlasRuntime.GridCount;

    /// <summary>
    /// 获取当前运行时图标图集总槽位容量（GridCount × GridCount）。
    /// Gets the active runtime IconSet atlas total slot capacity (GridCount x GridCount).
    /// </summary>
    public static int AtlasCapacity => IconSetAtlasRuntime.AtlasCapacity;

    /// <summary>
    /// 获取当前运行时图标图集已使用的唯一图标数量。
    /// Gets the number of unique icons currently packed in the runtime IconSet atlas.
    /// </summary>
    public static int AtlasUsedCount => IconSetAtlasRuntime.UsedCount;

    internal static void Register(IconDescriptor descriptor)
    {
        DspCore.Icons.Register(descriptor);
    }

    internal static bool TryGet(string id, out IconDescriptor descriptor)
    {
        return DspCore.Icons.TryGet(id, out descriptor);
    }

    internal static IReadOnlyCollection<IconDescriptor> GetAll()
    {
        return DspCore.Icons.GetAll();
    }
}

public sealed partial class ModResourcePack
{
    /// <summary>为本模组登记资源 DLL 中的单个图标。Registers one icon from a resource DLL for this mod.</summary>
    public void IconFromAssemblyFile(string id, string dllPathOrFileName, string resourceName, string? fallbackIconId = null) =>
        Icons.Register(new IconDescriptor(id, OwnerModGuid, IconAssetPaths.AssemblyFile(dllPathOrFileName, resourceName), fallbackIconId));

    /// <summary>将资源 DLL 中的图标绑定到目标原型。Binds an icon from a resource DLL to a target proto.</summary>
    internal void BindAssemblyIconToProto(string id, string dllPathOrFileName, string resourceName,
        ProtoKind targetKind, int targetProtoId, string? fallbackIconId = null) =>
        Icons.Register(new IconDescriptor(
            id,
            OwnerModGuid,
            IconAssetPaths.AssemblyFile(dllPathOrFileName, resourceName),
            fallbackIconId,
            targetKind,
            targetProtoId));
}
