using System;
using System.Collections.Generic;
using UnityEngine;

namespace DSPCore;

public static partial class ModExtensions
{
    /// <summary>用本地键、产物、详情分类与颜色创建矿脉声明，调用 Register 后分配编号。Starts a vein declaration with a local key, product, detail category and color and allocates its ID on Register.</summary>
    public static VeinBuilder CreateVein(this ModContext mod, string key, int miningItemId, VeinCategory category, Color32 color)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return new VeinBuilder(new VeinDescriptor(mod, key, key, miningItemId, category, color));
    }

    /// <summary>
    /// 同一模组可重复设置原版矿脉颜色，不同模组修改同一矿脉将阻止进入游戏。
    /// Repeated tint changes by one owner are allowed. Competing owners block entry into the game.
    /// </summary>
    public static void SetVeinColor(this ModContext mod, EVeinType type, Color32 color)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        DspCore.Veins.SetColor(mod.Guid, type, color);
    }

    /// <summary>按当前模组的本地键查询矿脉编号。Looks up a vein ID by its local key within this mod.</summary>
    public static bool TryGetVeinId(this ModContext mod, string id, out int veinId)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return DspCore.Veins.TryGetVeinId(mod.Guid, id, out veinId);
    }
}

public static partial class ProtoIds
{
    /// <summary>无锁读取当前矿脉枚举上限，原版为 15。Reads the current vein enumeration bound without locking, defaulting to 15.</summary>
    public static int GetVeinTypeCount() => VeinRuntime.GetActiveVeinTypeCount();

    /// <summary>按完整键或唯一短键查询矿脉编号，短键歧义时返回 false。Looks up a qualified or unique short key and returns false for ambiguous names.</summary>
    public static bool TryGetVeinId(string key, out int veinId) => DspCore.Veins.TryGetVeinId(string.Empty, key, out veinId);
}

internal static class Veins
{
    /// <summary>按已分配的编号升序获取矿脉声明快照。Gets a snapshot of custom veins in ascending ID order.</summary>
    internal static IReadOnlyList<(int VeinId, VeinDescriptor Descriptor)> GetAll() => DspCore.Veins.GetAllocated();
}
