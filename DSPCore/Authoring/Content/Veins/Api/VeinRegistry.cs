using System;
using System.Collections.Generic;
using System.Linq;

namespace DSPCore;

/// <summary>
/// 管理自定义矿脉声明与运行时连续槽位分配（15..63）。
/// Manages custom vein declarations and contiguous runtime ID allocation (15..63).
/// </summary>
public sealed class VeinRegistry
{
    /// <summary>原版矿脉数量上限（1..14 为原版矿脉，总槽位数 15）。Vanilla vein type count (IDs 1..14, count 15).</summary>
    public const int VanillaVeinTypeCount = 15;

    /// <summary>自定义矿脉最大允许 ID（受限于字节枚举与着色纹理槽位）。Maximum supported custom vein ID.</summary>
    public const int MaxVeinId = 63;

    private readonly object sync = new();
    private readonly List<VeinDescriptor> ordered = new();
    private readonly Dictionary<string, VeinDescriptor> byKey = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> resolvedIds = new(StringComparer.Ordinal);
    private readonly Dictionary<int, VeinDescriptor> byResolvedId = new();
    private volatile int publishedTypeCount = VanillaVeinTypeCount;

    /// <summary>
    /// 注册或替换一个自定义矿脉声明，并返回分配的矿脉 ID（15..63）。
    /// Registers or replaces a custom vein declaration and returns its allocated vein ID (15..63).
    /// </summary>
    public int Register(VeinDescriptor descriptor)
    {
        if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
        if (descriptor.PreferredVeinId is int pref && (pref < VanillaVeinTypeCount || pref > MaxVeinId))
        {
            throw new ArgumentOutOfRangeException(nameof(descriptor), pref,
                $"PreferredVeinId must be between {VanillaVeinTypeCount} and {MaxVeinId}.");
        }
        if (descriptor.FixedVeinId is int fixedId && (fixedId < VanillaVeinTypeCount || fixedId > MaxVeinId))
        {
            throw new ArgumentOutOfRangeException(nameof(descriptor), fixedId,
                $"FixedVeinId must be between {VanillaVeinTypeCount} and {MaxVeinId}.");
        }

        string key = MakeKey(descriptor.OwnerModGuid, descriptor.Id);
        lock (sync)
        {
            if (descriptor.FixedVeinId is int claimedId && byResolvedId.TryGetValue(claimedId, out var other))
            {
                string otherKey = MakeKey(other.OwnerModGuid, other.Id);
                if (!string.Equals(otherKey, key, StringComparison.Ordinal))
                    throw new InvalidOperationException(FormatFixedConflict(claimedId, otherKey, key));
            }

            if (!byKey.ContainsKey(key) && ordered.Count >= MaxVeinId - VanillaVeinTypeCount + 1)
                throw new InvalidOperationException($"No available vein slot for {key}.");

            if (byKey.ContainsKey(key))
            {
                int idx = ordered.FindIndex(d => string.Equals(MakeKey(d.OwnerModGuid, d.Id), key, StringComparison.Ordinal));
                if (idx >= 0) ordered[idx] = descriptor;
            }
            else
            {
                ordered.Add(descriptor);
            }

            byKey[key] = descriptor;
            RebuildAllocationsLocked();
            return resolvedIds[key];
        }
    }

    /// <summary>
    /// 获取当前矿脉类型总数（无自定义矿脉时为 15，存在自定义矿脉时为最大 ID + 1），无锁读取。
    /// Gets the current vein type count (15 when no custom veins are registered, otherwise max ID + 1) without locking.
    /// </summary>
    public int VeinTypeCount => publishedTypeCount;

    /// <summary>
    /// 无锁读取的矿脉类型数量快照，供运行时与 UI 枚举上限使用。
    /// Lock-free snapshot of the vein type count consumed by runtime and UI enum bounds.
    /// </summary>
    internal int PublishedTypeCount => publishedTypeCount;

    /// <summary>当前是否注册了至少一个自定义矿脉。Whether at least one custom vein is registered.</summary>
    public bool HasCustomVeins
    {
        get
        {
            lock (sync)
            {
                return ordered.Count > 0;
            }
        }
    }

    /// <summary>
    /// 按所属模组与矿脉键查找已分配的矿脉 ID。
    /// Resolves the allocated vein ID for a mod GUID and vein key.
    /// </summary>
    public bool TryGetVeinId(string ownerModGuid, string id, out int veinId)
    {
        veinId = 0;
        if (string.IsNullOrWhiteSpace(id)) return false;
        string key = MakeKey(ownerModGuid ?? string.Empty, id.Trim());
        lock (sync)
        {
            if (resolvedIds.TryGetValue(key, out veinId)) return true;
            if (string.IsNullOrWhiteSpace(ownerModGuid))
            {
                foreach (var pair in resolvedIds)
                {
                    if (pair.Key.EndsWith(":" + id.Trim(), StringComparison.Ordinal))
                    {
                        veinId = pair.Value;
                        return true;
                    }
                }
            }
            return false;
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
            ordered.Clear();
            byKey.Clear();
            resolvedIds.Clear();
            byResolvedId.Clear();
            publishedTypeCount = VanillaVeinTypeCount;
        }
    }

    private void RebuildAllocationsLocked()
    {
        resolvedIds.Clear();
        byResolvedId.Clear();

        // 固定 ID 先占位，重复即报错并指出双方归属，不做静默换号。
        // Fixed IDs claim their slots first; duplicates fail loudly with both owners instead of being reassigned.
        foreach (var d in ordered)
        {
            if (d.FixedVeinId is not int fixedId) continue;
            if (byResolvedId.TryGetValue(fixedId, out var existing))
            {
                throw new InvalidOperationException(FormatFixedConflict(
                    fixedId, MakeKey(existing.OwnerModGuid, existing.Id), MakeKey(d.OwnerModGuid, d.Id)));
            }

            byResolvedId[fixedId] = d;
            resolvedIds[MakeKey(d.OwnerModGuid, d.Id)] = fixedId;
        }

        var unpinned = new List<VeinDescriptor>();
        foreach (var d in ordered)
        {
            if (d.FixedVeinId != null) continue;
            if (d.PreferredVeinId is int pref && !byResolvedId.ContainsKey(pref))
            {
                byResolvedId[pref] = d;
                resolvedIds[MakeKey(d.OwnerModGuid, d.Id)] = pref;
            }
            else
            {
                unpinned.Add(d);
            }
        }

        int next = VanillaVeinTypeCount;
        foreach (var d in unpinned)
        {
            while (byResolvedId.ContainsKey(next) && next <= MaxVeinId)
            {
                next++;
            }

            if (next > MaxVeinId)
            {
                throw new InvalidOperationException($"Exceeded maximum DSPCore custom vein capacity ({MaxVeinId}).");
            }

            byResolvedId[next] = d;
            resolvedIds[MakeKey(d.OwnerModGuid, d.Id)] = next;
            next++;
        }

        int maxAssigned = VanillaVeinTypeCount - 1;
        foreach (var assignedId in byResolvedId.Keys)
        {
            if (assignedId > maxAssigned) maxAssigned = assignedId;
        }

        publishedTypeCount = maxAssigned + 1;
    }

    private static string FormatFixedConflict(int veinId, string firstKey, string secondKey)
    {
        return $"Vein ID {veinId} is fixed by both {firstKey} and {secondKey}; fixed vein IDs are never reassigned.";
    }

    private static string MakeKey(string ownerModGuid, string id)
    {
        return id.Contains(':') || string.IsNullOrWhiteSpace(ownerModGuid)
            ? id
            : ownerModGuid.Trim() + ":" + id;
    }
}
