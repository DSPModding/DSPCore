using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 管理可重绑定按键声明。
/// Manages rebindable key binding declarations.
/// </summary>
internal sealed class KeyBindRegistry
{
    private readonly Dictionary<string, KeyBindDescriptor> keyBinds = new(StringComparer.Ordinal);
    private KeyBindDescriptor[] snapshot = Array.Empty<KeyBindDescriptor>();
    private IReadOnlyCollection<KeyBindDescriptor> declarations = Array.Empty<KeyBindDescriptor>();
    private int version;

    internal int Version => version;

    /// <summary>
    /// 注册一个可重绑定按键；所属模组 GUID 与按键 ID 必须非空，同一模组的同一 ID 会替换旧声明。
    /// Registers a rebindable key binding; the owner mod GUID and key binding id must be non-empty, and the same mod and id replaces the previous declaration.
    /// </summary>
    /// <param name="descriptor">按键描述。Key binding descriptor.</param>
    public void Register(KeyBindDescriptor descriptor)
    {
        if (descriptor == null)
        {
            throw new ArgumentNullException(nameof(descriptor));
        }

        if (string.IsNullOrWhiteSpace(descriptor.OwnerModGuid) || string.IsNullOrWhiteSpace(descriptor.Id))
        {
            throw new ArgumentException("Key binding owner mod GUID and id cannot be empty.", nameof(descriptor));
        }

        keyBinds[KeyOf(descriptor)] = descriptor;
        snapshot = CopyValues();
        declarations = Array.AsReadOnly(snapshot);
        version++;
    }

    /// <summary>
    /// 获取所有按键声明。
    /// Gets all key binding declarations.
    /// </summary>
    /// <returns>按键描述快照。Snapshot of key binding descriptors.</returns>
    public IReadOnlyCollection<KeyBindDescriptor> GetAll()
    {
        return declarations;
    }

    internal KeyBindDescriptor[] GetSnapshot()
    {
        return snapshot;
    }

    private KeyBindDescriptor[] CopyValues()
    {
        var result = new KeyBindDescriptor[keyBinds.Count];
        keyBinds.Values.CopyTo(result, 0);
        return result;
    }

    private static string KeyOf(KeyBindDescriptor descriptor)
    {
        return descriptor.OwnerModGuid.Trim() + "\u001f" + descriptor.Id.Trim();
    }
}
