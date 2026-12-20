using System;
using System.Collections.Generic;
using UnityEngine;

namespace DSPCore;

/// <summary>
/// 自定义矿脉注册与查询入口，自动处理 LDB.veins 扩容、矿脉生成上限、着色纹理与沙盒菜单挂载。
/// Author-facing entry point for registering and querying custom veins, including LDB expansion, generation bounds, tint textures, and sandbox slots.
/// </summary>
public static class Veins
{
    /// <summary>在 Awake 预留固定槽位，供后续数据阶段注册。Reserves a fixed slot in Awake for registration during a later data phase.</summary>
    public static void ReserveFixed(string ownerModGuid, string id, int veinId) => DspCore.Veins.ReserveFixed(ownerModGuid, id, veinId);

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

    /// <summary>
    /// 注册一个自定义矿脉描述并返回其分配的矿脉类型 ID（15..63）。
    /// Registers a custom vein descriptor and returns its allocated vein type ID (15..63).
    /// </summary>
    /// <remarks>
    /// 同时设置 <see cref="VeinDescriptor.FixedVeinId"/> 与 <see cref="VeinDescriptor.PreferredVeinId"/> 时以固定 ID 为准。
    /// When both <see cref="VeinDescriptor.FixedVeinId"/> and <see cref="VeinDescriptor.PreferredVeinId"/> are set, the fixed ID wins.
    /// </remarks>
    public static int Register(VeinDescriptor descriptor)
    {
        return DspCore.Veins.Register(descriptor);
    }

    /// <summary>
    /// 用精简参数注册一个自定义矿脉并返回分配的矿脉类型 ID（可强转为 EVeinType）。
    /// Registers a custom vein with concise parameters and returns its allocated vein type ID (castable to EVeinType).
    /// </summary>
    public static int AddVein(
        string id,
        string ownerModGuid,
        string name,
        string description,
        int miningItemId,
        Color32 color,
        string iconPath = "",
        string iconTag = "",
        int? preferredVeinId = null,
        int miningTime = 60,
        int miningEffect = 1,
        int modelIndex = 1,
        bool showInSandbox = true,
        Action<VeinProto>? configure = null,
        int? fixedVeinId = null)
    {
        return DspCore.Veins.Register(new VeinDescriptor(id, ownerModGuid, name, description, miningItemId, iconPath, iconTag)
        {
            Color = color,
            PreferredVeinId = preferredVeinId,
            MiningTime = miningTime,
            MiningEffect = miningEffect,
            ModelIndex = modelIndex,
            ShowInSandbox = showInSandbox,
            Configure = configure,
            FixedVeinId = fixedVeinId
        });
    }

    /// <summary>
    /// 无锁读取当前生效的矿脉类型上限（未注册自定义矿脉时为原版 15），适合每帧与 UI 热路径调用。
    /// Reads the currently active vein type limit without locking (vanilla 15 when no custom vein is registered), safe for per-frame and UI hot paths.
    /// </summary>
    public static int GetActiveVeinTypeCount()
    {
        return VeinRuntime.GetActiveVeinTypeCount();
    }

    /// <summary>获取已分配的最大矿脉编号加一。Gets one plus the highest allocated vein ID.</summary>
    public static int GetVeinTypeCount()
    {
        return DspCore.Veins.VeinTypeCount;
    }

    /// <summary>
    /// 按模组 GUID 与矿脉稳定键查询分配的矿脉 ID。
    /// Tries to resolve the allocated vein ID for a mod GUID and stable vein key.
    /// </summary>
    public static bool TryGetVeinId(string ownerModGuid, string id, out int veinId)
    {
        return DspCore.Veins.TryGetVeinId(ownerModGuid, id, out veinId);
    }

    /// <summary>
    /// 获取所有已分配 ID 的自定义矿脉声明快照。
    /// Gets a snapshot of all registered custom veins and their allocated IDs.
    /// </summary>
    public static IReadOnlyList<(int VeinId, VeinDescriptor Descriptor)> GetAll()
    {
        return DspCore.Veins.GetAllocated();
    }
}
