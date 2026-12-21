using System;
using System.Collections.Generic;

namespace DSPCore;

/// <summary>
/// 作者侧按键绑定入口。
/// Author-facing key binding entry point.
/// </summary>
public static class KeyBinds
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
    /// <param name="action">触发方式。Trigger action.</param>
    /// <param name="conflictGroup">冲突组。Conflict group.</param>
    /// <param name="canOverride">玩家是否可以重绑定。Whether players can rebind it.</param>
    /// <returns>跟随玩家改键的轮询句柄。A polling handle that follows player rebindings.</returns>
    public static KeyBindHandle KeyBind(
        this ModContext mod,
        string id,
        string displayName,
        string defaultKey,
        Action callback,
        CoreKeyAction action = CoreKeyAction.Press,
        int conflictGroup = 0,
        bool canOverride = true)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (callback == null) throw new ArgumentNullException(nameof(callback));
        return Register(mod, id, displayName, defaultKey, callback, action, conflictGroup, canOverride);
    }

    /// <summary>注册仅由作者轮询的按键。Registers a key for polling without a callback.</summary>
    public static KeyBindHandle KeyBind(
        this ModContext mod,
        string id,
        string displayName,
        string defaultKey,
        CoreKeyAction action = CoreKeyAction.Press,
        int conflictGroup = 0,
        bool canOverride = true)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        return Register(mod, id, displayName, defaultKey, null, action, conflictGroup, canOverride);
    }

    private static KeyBindHandle Register(ModContext mod, string id, string displayName, string defaultKey,
        Action? callback, CoreKeyAction action, int conflictGroup, bool canOverride)
    {
        var descriptor = new KeyBindDescriptor(id?.Trim() ?? string.Empty, mod.Guid, displayName, defaultKey,
            action, conflictGroup, canOverride, callback);
        DspCore.KeyBinds.Register(descriptor);
        KeyBindRuntime.EnsureRegisteredToVanilla();
        return new KeyBindHandle(descriptor.OwnerModGuid, descriptor.Id);
    }

    /// <summary>
    /// 获取所有按键声明。
    /// Gets all key binding declarations.
    /// </summary>
    public static IReadOnlyCollection<KeyBindDescriptor> GetAll()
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
