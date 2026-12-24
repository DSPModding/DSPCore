using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace DSPCore;

/// <summary>查询供原版资源加载使用的虚拟图标。 Looks up virtual icons served through the vanilla resource loader.</summary>
internal static class VirtualIcons
{
    private static readonly object PendingGate = new();
    private static readonly List<WeakReference<Proto>> PendingIconPaths = new();
    private static ConditionalWeakTable<Proto, Binding> Bindings = new();

    private sealed class Binding(IconDescriptor icon, string path)
    {
        internal readonly IconDescriptor Icon = icon;
        internal string Path = path;
    }

    /// <summary>按完整虚拟路径获取缓存的精灵。 Gets a cached sprite by its full virtual path.</summary>
    public static bool TryGet(string path, out Sprite sprite)
    {
        if (string.IsNullOrEmpty(path))
        {
            sprite = null!;
            return false;
        }

        return VirtualIconRegistry.TryResolve(path, out sprite);
    }

    /// <summary>获取当前虚拟图标挂载的快照。 Gets a snapshot of the current virtual icon mounts.</summary>
    internal static IReadOnlyList<VirtualIconMount> GetMounts() => VirtualIconRegistry.GetMounts();

    internal static void ValidatePathPrefix(string pathPrefix)
    {
        if (string.IsNullOrWhiteSpace(pathPrefix) || !pathPrefix.EndsWith("/", StringComparison.Ordinal)
            || pathPrefix.StartsWith("/", StringComparison.Ordinal) || pathPrefix.IndexOf('\\') >= 0)
        {
            throw new ArgumentException("Virtual icon prefixes must be relative, use '/', and end with '/'.", nameof(pathPrefix));
        }
    }

    internal static void AssignIconPath(Proto proto, IconDescriptor icon, string? fallbackPath)
    {
        if (fallbackPath != null)
        {
            if (string.IsNullOrWhiteSpace(fallbackPath)) throw new ArgumentException("A fallback path cannot be blank.", nameof(fallbackPath));
            var file = DspCore.Resources.ResolvePath(icon.OwnerModGuid, fallbackPath);
            icon = icon with { Fallback = new IconDescriptor(icon.Id, icon.OwnerModGuid, file) { VirtualPath = fallbackPath } };
        }

        var path = icon.VirtualPath;
        var available = path != null && (TryGet(path, out _) || Resources.Load<Sprite>(path) != null || Resources.Load<Texture2D>(path) != null);
        lock (PendingGate)
        {
            DspCore.Icons.Register(icon);
            Bindings.Remove(proto);
            var resolved = available || (path != null && TryGet(path, out _));
            var binding = new Binding(icon, resolved ? path! : string.Empty);
            Bindings.Add(proto, binding);
            SetIconPath(proto, binding.Path);
            if (path != null && !resolved) PendingIconPaths.Add(new WeakReference<Proto>(proto));
        }
    }

    // A later data phase may have changed the public field directly.
    internal static string? GetOverridePath(Proto proto)
    {
        var path = GetIconPath(proto);
        return Bindings.TryGetValue(proto, out var binding) && path != binding.Path ? path : null;
    }

    internal static bool ApplyResolvedPath(Proto proto, IconDescriptor icon, string path)
    {
        lock (PendingGate)
        {
            if (!Bindings.TryGetValue(proto, out var binding)) return true;
            if (!ReferenceEquals(binding.Icon, icon) || GetIconPath(proto) != binding.Path) return false;
            SetIconPath(proto, binding.Path = path);
            return true;
        }
    }

    internal static string? GetIconPath(Proto proto) => proto switch
    {
        ItemProto item => item.IconPath,
        RecipeProto recipe => recipe.IconPath,
        TechProto tech => tech.IconPath,
        SignalProto signal => signal.IconPath,
        _ => null
    };

    internal static void ApplyPendingIconPaths()
    {
        lock (PendingGate)
        {
            if (PendingIconPaths.Count == 0) return;
            var retained = 0;
            for (var i = 0; i < PendingIconPaths.Count; i++)
            {
                var entry = PendingIconPaths[i];
                if (!entry.TryGetTarget(out var proto) || !Bindings.TryGetValue(proto, out var binding)
                    || binding.Icon.VirtualPath is not { } path || binding.Path == path || GetIconPath(proto) != binding.Path) continue;
                if (TryGet(path, out _)) SetIconPath(proto, binding.Path = path);
                else PendingIconPaths[retained++] = entry;
            }
            if (retained < PendingIconPaths.Count) PendingIconPaths.RemoveRange(retained, PendingIconPaths.Count - retained);
        }
    }

    internal static void ClearPendingIconPaths()
    {
        lock (PendingGate)
        {
            PendingIconPaths.Clear();
            Bindings = new();
        }
    }

    private static void SetIconPath(Proto proto, string path)
    {
        switch (proto)
        {
            case ItemProto item: item.IconPath = path; break;
            case RecipeProto recipe: recipe.IconPath = path; break;
            case TechProto tech: tech.IconPath = path; break;
            case SignalProto signal: signal.IconPath = path; break;
        }
    }
}
