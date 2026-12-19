using System;
using System.Collections.Concurrent;

namespace DSPCore;

internal static class PatchRuntime
{
    private readonly struct PatchIdentity : IEquatable<PatchIdentity>
    {
        public PatchIdentity(string? ownerModGuid, string? id)
        {
            OwnerModGuid = ownerModGuid ?? string.Empty;
            Id = id ?? string.Empty;
        }

        public string OwnerModGuid { get; }

        public string Id { get; }

        public bool Equals(PatchIdentity other) =>
            string.Equals(OwnerModGuid, other.OwnerModGuid, StringComparison.Ordinal) &&
            string.Equals(Id, other.Id, StringComparison.Ordinal);

        public override bool Equals(object? obj) => obj is PatchIdentity other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (StringComparer.Ordinal.GetHashCode(OwnerModGuid) * 397) ^ StringComparer.Ordinal.GetHashCode(Id);
            }
        }
    }

    // 以所属模组 GUID 和补丁 ID 共同作为身份，不同模组可以独立使用同名补丁；无锁集合允许并发注册。
    private static readonly ConcurrentDictionary<PatchIdentity, byte> AppliedPatches = new();
    private static volatile object? activeHarmony;

    public static void ApplyRegisteredPatches(object harmony)
    {
        activeHarmony = harmony;
        foreach (var descriptor in DspCore.Patches.GetAll())
        {
            Apply(descriptor);
        }
    }

    public static void ApplyIfReady(PatchDescriptor descriptor)
    {
        if (activeHarmony == null)
        {
            return;
        }

        Apply(descriptor);
    }

    internal static void ResetForTests()
    {
        AppliedPatches.Clear();
        activeHarmony = null;
    }

    private static void Apply(PatchDescriptor descriptor)
    {
        var identity = new PatchIdentity(descriptor.OwnerModGuid, descriptor.Id);
        // 条件和安装回调都可能再次注册同一补丁，先占用身份，条件禁用或条件求值失败时释放。
        if (!AppliedPatches.TryAdd(identity, 0))
        {
            return;
        }

        string? disabledReason;
        try
        {
            var requiredPluginGuid = descriptor.RequiredPluginGuid;
            if (!string.IsNullOrWhiteSpace(requiredPluginGuid) &&
                !PatchConditions.PluginLoaded(requiredPluginGuid!, descriptor.MinimumPluginVersion))
            {
                disabledReason = PatchConditions.GetPluginRequirementReason(requiredPluginGuid!, descriptor.MinimumPluginVersion);
            }
            else if (descriptor.IsEnabled != null && !descriptor.IsEnabled())
            {
                disabledReason = descriptor.GetDisabledReason?.Invoke() ?? "condition returned false";
            }
            else
            {
                disabledReason = null;
            }
        }
        catch (Exception ex)
        {
            AppliedPatches.TryRemove(identity, out _);
            DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            DspCore.Logger?.LogError($"DSPCore patch {descriptor.Id} condition failed: {ex}");
            return;
        }

        if (disabledReason != null)
        {
            AppliedPatches.TryRemove(identity, out _);
            DspCore.Logger?.LogInfo($"DSPCore patch {descriptor.Id} disabled: {disabledReason}");
            return;
        }

        try
        {
            descriptor.Apply();
            DspCore.Logger?.LogInfo($"DSPCore patch {descriptor.Id} applied.");
        }
        catch (Exception ex)
        {
            // 应用失败后保留身份，避免同一个补丁反复执行产生副作用。
            DspCore.Errors.ReportException(descriptor.OwnerModGuid, ex);
            DspCore.Logger?.LogError($"DSPCore patch {descriptor.Id} failed: {ex}");
        }
    }
}

// 用于一次性补丁注册：防止重入重复注册，失败后释放以便后续重试。
internal sealed class PatchRegistrationGate
{
    private readonly object syncRoot = new();
    private bool registered;
    private bool registering;

    internal bool IsRegistered
    {
        get
        {
            lock (syncRoot)
            {
                return registered;
            }
        }
    }

    internal bool TryBegin()
    {
        lock (syncRoot)
        {
            if (registered || registering)
            {
                return false;
            }

            registering = true;
            return true;
        }
    }

    internal void Complete()
    {
        lock (syncRoot)
        {
            registered = true;
            registering = false;
        }
    }

    internal void Abort()
    {
        lock (syncRoot)
        {
            registering = false;
        }
    }

    internal void ResetForTests()
    {
        lock (syncRoot)
        {
            registered = false;
            registering = false;
        }
    }
}
