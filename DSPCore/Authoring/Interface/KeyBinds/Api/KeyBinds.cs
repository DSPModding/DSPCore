using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>配置按键触发方式和原版改键行为。Configures the key trigger and vanilla rebinding behavior.</summary>
public sealed class KeyBindOptions
{
    internal KeyBindOptions() { }

    /// <summary>默认在按下时触发。Triggers on press by default.</summary>
    public CoreKeyAction Action { get; set; } = CoreKeyAction.Press;

    /// <summary>原版按键页使用的冲突组，默认为零。Vanilla conflict group, defaulting to zero.</summary>
    public int ConflictGroup { get; set; }

    /// <summary>默认允许玩家改键。Allows player rebinding by default.</summary>
    public bool CanOverride { get; set; } = true;
}

public static partial class ModExtensions
{
    /// <summary>
    /// 注册一个可重绑定按键。
    /// Registers a rebindable key binding.
    /// </summary>
    /// <param name="mod">已绑定的模组。Bound mod.</param>
    /// <param name="id">按键 ID。Key binding id.</param>
    /// <param name="displayName">显示名称本地化键或文本。Display name localization key or text.</param>
    /// <param name="defaultKey">默认按键文本。Default key text.</param>
    /// <param name="callback">触发回调。Trigger callback.</param>
    /// <param name="configure">登记前配置触发和改键选项。Configures trigger and rebinding options before registration.</param>
    /// <returns>跟随玩家改键的轮询句柄。A polling handle that follows player rebindings.</returns>
    public static KeyBindHandle BindKey(this ModContext mod, string id, string displayName, string defaultKey,
        Action callback, Action<KeyBindOptions>? configure = null)
    {
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        return Register(mod, id, displayName, defaultKey, callback, configure);
    }

    /// <summary>注册仅由作者轮询的按键。Registers a key for polling without a callback.</summary>
    public static KeyBindHandle BindKey(this ModContext mod, string id, string displayName, string defaultKey,
        Action<KeyBindOptions>? configure = null) => Register(mod, id, displayName, defaultKey, null, configure);

    private static KeyBindHandle Register(ModContext mod, string id, string displayName, string defaultKey,
        Action? callback, Action<KeyBindOptions>? configure)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Key binding id cannot be empty.", nameof(id));
        var options = new KeyBindOptions();
        configure?.Invoke(options);
        if (!KeyBindRuntime.TryParseCombineKey(defaultKey, options.Action, out _))
            throw new ArgumentException($"Invalid default key '{defaultKey}'.", nameof(defaultKey));
        var descriptor = new KeyBindDescriptor(id.Trim(), mod.Guid, displayName, defaultKey,
            options.Action, options.ConflictGroup, options.CanOverride, callback);
        DspCore.KeyBinds.Register(descriptor);
        KeyBindRuntime.EnsureRegisteredToVanilla();
        return new KeyBindHandle(descriptor.OwnerModGuid, descriptor.Id);
    }
}

internal static class KeyBinds
{
    /// <summary>
    /// 获取所有按键声明。
    /// Gets all key binding declarations.
    /// </summary>
    internal static IReadOnlyCollection<KeyBindDescriptor> GetAll()
    {
        return DspCore.KeyBinds.GetAll();
    }
}

/// <summary>按模组和本地 ID 查询当前按键。Polls a binding by mod and local ID.</summary>
public sealed class KeyBindHandle
{
    private readonly string owner;
    private readonly string id;

    internal KeyBindHandle(string owner, string id)
    {
        this.owner = owner;
        this.id = id;
    }

    /// <summary>获取当前生效的组合键副本。Gets a copy of the effective binding.</summary>
    public CombineKey CurrentKey => KeyBindRuntime.GetCurrentKey(owner, id);

    /// <summary>按住组合键时为真。Returns true while the binding is held.</summary>
    public bool IsPressed => KeyBindRuntime.Poll(owner, id, CoreKeyAction.Hold);

    /// <summary>本帧按下组合键时为真。Returns true on the frame the binding is pressed.</summary>
    public bool WasPressed => KeyBindRuntime.Poll(owner, id, CoreKeyAction.Press);

    /// <summary>本帧释放组合键时为真。Returns true on the frame the binding is released.</summary>
    public bool WasReleased => KeyBindRuntime.Poll(owner, id, CoreKeyAction.Release);
}
