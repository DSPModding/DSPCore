using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DSPCore;

/// <summary>
/// 管理自定义矿脉声明与运行时稳定槽位分配（15..63）。
/// Manages custom vein declarations and stable runtime ID allocation (15..63).
/// </summary>
internal sealed class VeinRegistry
{
    /// <summary>原版矿脉数量上限（1..14 为原版矿脉，总槽位数 15）。Vanilla vein type count (IDs 1..14, count 15).</summary>
    public const int VanillaVeinTypeCount = 15;

    /// <summary>自定义矿脉最大允许 ID（受限于字节枚举与着色纹理槽位）。Maximum supported custom vein ID.</summary>
    public const int MaxVeinId = 63;

    private readonly object sync = new();
    private readonly Dictionary<int, Color32> colorOverrides = new();

    internal void SetColor(string ownerModGuid, EVeinType type, Color32 color)
    {
        int id = (int)type;
        if (id <= 0 || id >= VanillaVeinTypeCount) throw new ArgumentOutOfRangeException(nameof(type));
        ProtoRegistrationRuntime.CheckDeferredMutation();
        if (!DspCore.Diagnostics.ClaimResource(ownerModGuid, "vein:" + id, type.ToString())) return;
        lock (sync) colorOverrides[id] = color;
    }

    internal int ApplyColorOverrides(Color32[] colors)
    {
        int mask = 0;
        lock (sync)
        {
            foreach (var pair in colorOverrides)
            {
                colors[pair.Key] = pair.Value;
                mask |= 1 << pair.Key;
            }
        }
        return mask;
    }

    private readonly Dictionary<string, int> resolvedIds = new(StringComparer.Ordinal);
    private readonly Dictionary<int, VeinDescriptor> byResolvedId = new();
    private volatile int publishedTypeCount = VanillaVeinTypeCount;

    internal int Register(VeinDescriptor descriptor)
    {
        ProtoRegistrationRuntime.CheckDeferredMutation();
        string key = descriptor.OwnerModGuid + ":" + descriptor.Id;
        lock (sync)
        {
            if (!resolvedIds.TryGetValue(key, out int slot))
            {
                slot = StableProtoIdRuntime.ResolveForRegistration(ProtoKind.Vein, descriptor.OwnerModGuid,
                    new ProtoStableId(descriptor.Id), 0, byResolvedId.Keys);
                resolvedIds.Add(key, slot);
            }
            byResolvedId[slot] = descriptor;
            publishedTypeCount = Math.Max(publishedTypeCount, slot + 1);
            return slot;
        }
    }

    /// <summary>
    /// 无锁读取的矿脉类型数量快照，供运行时与 UI 枚举上限使用。
    /// Lock-free snapshot of the vein type count consumed by runtime and UI enum bounds.
    /// </summary>
    internal int PublishedTypeCount => publishedTypeCount;

    internal bool TryGetVeinId(string owner, string id, out int veinId)
    {
        veinId = 0;
        if (string.IsNullOrWhiteSpace(id)) return false;
        string local = id.Trim();
        int separator = local.IndexOf(':');
        if (separator >= 0)
        {
            string prefix = local.Substring(0, separator).Trim();
            local = local.Substring(separator + 1).Trim();
            if (prefix.Length == 0 || local.Length == 0 || (owner.Length > 0 && owner != prefix)) return false;
            owner = prefix;
        }
        lock (sync)
        {
            if (owner.Length > 0) return resolvedIds.TryGetValue(owner + ":" + local, out veinId);
            foreach (var pair in byResolvedId)
            {
                if (pair.Value.Id != local) continue;
                if (veinId != 0)
                {
                    veinId = 0;
                    return false;
                }
                veinId = pair.Key;
            }
            return veinId != 0;
        }
    }

    /// <summary>
    /// 按分配的矿脉 ID 查找对应的自定义矿脉描述。
    /// Tries to find the custom vein descriptor assigned to a vein ID.
    /// </summary>
    public bool TryGetDescriptor(int veinId, out VeinDescriptor descriptor)
    {
        lock (sync)
        {
            return byResolvedId.TryGetValue(veinId, out descriptor!);
        }
    }

    /// <summary>
    /// 获取所有已分配 ID 的自定义矿脉声明快照（按 ID 升序）。
    /// Gets a snapshot of all registered custom veins ordered by allocated ID.
    /// </summary>
    public IReadOnlyList<(int VeinId, VeinDescriptor Descriptor)> GetAllocated()
    {
        lock (sync)
        {
            return byResolvedId
                .OrderBy(pair => pair.Key)
                .Select(pair => (pair.Key, pair.Value))
                .ToArray();
        }
    }

    internal void ResetForTests()
    {
        lock (sync)
        {
            resolvedIds.Clear();
            byResolvedId.Clear();
            colorOverrides.Clear();
            publishedTypeCount = VanillaVeinTypeCount;
        }
    }
}
