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
    public static void KeyBind(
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
        DspCore.KeyBinds.Register(new KeyBindDescriptor(id, mod.Guid, displayName, defaultKey, action, conflictGroup, canOverride, callback));
        KeyBindRuntime.EnsureRegisteredToVanilla();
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
