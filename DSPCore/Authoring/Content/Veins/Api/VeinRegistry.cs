using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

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
    private readonly Dictionary<int, Color32> colorOverrides = new();

    internal void SetColor(string ownerModGuid, EVeinType type, Color32 color)
    {
        int id = (int)type;
        if (id <= 0 || id >= VanillaVeinTypeCount) throw new ArgumentOutOfRangeException(nameof(type));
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
    private readonly Dictionary<string, int> reserved = new(StringComparer.Ordinal);
    private readonly string?[] reservedOwners = new string?[MaxVeinId + 1];

    /// <summary>在动态分配前预留固定编号，实际注册后才对查询可见。Reserves an ID before dynamic allocation and publishes it only on registration.</summary>
    public void ReserveFixed(string ownerModGuid, string id, int veinId)
    {
        if (veinId is < VanillaVeinTypeCount or > MaxVeinId) throw new ArgumentOutOfRangeException(nameof(veinId));
        if (string.IsNullOrWhiteSpace(ownerModGuid) || ownerModGuid.Contains(':') ||
            !TryNormalizeKey(ownerModGuid, id, true, out string key)) throw new ArgumentException("Expected a vein key matching its owner.", nameof(id));
        lock (sync)
        {
            if (resolvedIds.TryGetValue(key, out int existing) || reserved.TryGetValue(key, out existing))
            {
                if (existing != veinId) throw new InvalidOperationException($"Vein {key} already has ID {existing}.");
                return;
            }
            CheckSlot(key, veinId);
            reserved.Add(key, veinId);
            reservedOwners[veinId] = key;
        }
    }

    private void CheckSlot(string key, int id)
    {
        string? owner = reservedOwners[id];
        if (byResolvedId.TryGetValue(id, out var other)) owner = MakeKey(other.OwnerModGuid, other.Id);
        if (owner != null && owner != key) throw new InvalidOperationException(FormatFixedConflict(id, owner, key));
    }

    private bool Occupied(int id) => reservedOwners[id] != null || byResolvedId.ContainsKey(id);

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

        if (descriptor.OwnerModGuid.Contains(':'))
            throw new ArgumentException("A qualified vein ID must match its owner and contain a local key.", nameof(descriptor));
        if (!TryNormalizeKey(descriptor.OwnerModGuid, descriptor.Id, requireOwner: true, out string key))
            throw new ArgumentException("A qualified vein ID must match its owner and contain a local key.", nameof(descriptor));
        lock (sync)
        {
            if (descriptor.FixedVeinId is int claimedId) CheckSlot(key, claimedId);
            if (!resolvedIds.TryGetValue(key, out int previous)) reserved.TryGetValue(key, out previous);
            if (previous != 0 && descriptor.FixedVeinId is int requested && requested != previous)
                throw new InvalidOperationException($"Vein {key} already has ID {previous}; cannot move it to {requested}.");
            int slot = descriptor.FixedVeinId ?? previous;
            // Only the game registry owns the profile. Independent registries allocate locally.
            if (ReferenceEquals(this, DspCore.Veins) && !resolvedIds.ContainsKey(key))
            {
                string local = key.Substring(descriptor.OwnerModGuid.Length + 1);
                int? required = slot == 0 ? null : slot;
                var unavailable = reserved.Where(p => p.Key != key).Select(p => p.Value).ToArray();
                slot = StableProtoIdRuntime.ResolveForRegistration(ProtoKind.Vein, descriptor.OwnerModGuid,
                    ProtoStableId.Of(local, required ?? descriptor.PreferredVeinId ?? 0), 0, unavailable, fixedVeinId: required);
            }
            if (slot == 0 && descriptor.PreferredVeinId is int preferred && !Occupied(preferred))
                slot = preferred;
            if (slot == 0)
            {
                slot = VanillaVeinTypeCount;
                while (slot <= MaxVeinId && Occupied(slot)) slot++;
                if (slot > MaxVeinId) throw new InvalidOperationException($"No available vein slot for {key}.");
            }

            if (reserved.Remove(key)) reservedOwners[slot] = null;
            resolvedIds[key] = slot;
            byResolvedId[slot] = descriptor;
            publishedTypeCount = byResolvedId.Keys.Max() + 1;
            return slot;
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
                return byResolvedId.Count > 0;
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
        string owner = ownerModGuid?.Trim() ?? string.Empty;
        if (owner.Contains(':')) return false;
        if (!TryNormalizeKey(owner, id, requireOwner: false, out string key, out bool qualified)) return false;
        lock (sync)
        {
            if (qualified)
            {
                if (owner.Length > 0 && !key.StartsWith(owner + ":", StringComparison.Ordinal)) return false;
                return resolvedIds.TryGetValue(key, out veinId);
            }
            if (owner.Length > 0) return resolvedIds.TryGetValue(key, out veinId);
            if (resolvedIds.TryGetValue(key, out veinId)) return true;
            string suffix = ":" + key;
            foreach (var pair in resolvedIds)
            {
                if (!pair.Key.EndsWith(suffix, StringComparison.Ordinal)) continue;
                if (veinId != 0)
                {
                    veinId = 0;
                    return false;
                }
                veinId = pair.Value;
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
            reserved.Clear();
            Array.Clear(reservedOwners, 0, reservedOwners.Length);
            resolvedIds.Clear();
            byResolvedId.Clear();
            colorOverrides.Clear();
            publishedTypeCount = VanillaVeinTypeCount;
        }
    }

    private static string FormatFixedConflict(int veinId, string firstKey, string secondKey)
    {
        return $"Vein ID {veinId} is already occupied by {firstKey}; {secondKey} cannot claim it as a fixed ID.";
    }

    private static bool TryNormalizeKey(string ownerModGuid, string id, bool requireOwner, out string key)
    {
        return TryNormalizeKey(ownerModGuid, id, requireOwner, out key, out _);
    }

    private static bool TryNormalizeKey(string ownerModGuid, string id, bool requireOwner, out string key, out bool qualified)
    {
        key = string.Empty;
        qualified = false;
        string owner = ownerModGuid?.Trim() ?? string.Empty;
        if (owner.Length == 0 && requireOwner) return false;
        if (string.IsNullOrWhiteSpace(id)) return false;
        string raw = id.Trim();
        int separator = raw.IndexOf(':');
        if (separator >= 0)
        {
            string prefix = raw.Substring(0, separator).Trim();
            string local = raw.Substring(separator + 1).Trim();
            if (prefix.Length == 0 || local.Length == 0) return false;
            if (owner.Length > 0 && !string.Equals(prefix, owner, StringComparison.Ordinal)) return false;
            key = prefix + ":" + local;
            qualified = true;
            return true;
        }
        if (raw.Length == 0) return false;
        if (owner.Length > 0)
        {
            key = owner + ":" + raw;
            return true;
        }
        key = raw;
        return true;
    }

    private static string MakeKey(string ownerModGuid, string id)
    {
        int separator = id.IndexOf(':');
        if (separator >= 0) return id.Substring(0, separator).Trim() + ":" + id.Substring(separator + 1).Trim();
        return string.IsNullOrWhiteSpace(ownerModGuid) ? id.Trim() : ownerModGuid.Trim() + ":" + id.Trim();
    }
}
