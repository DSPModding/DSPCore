using System;

namespace DSPCore;

/// <summary>管理绑定模组的战斗回调。Manages combat callbacks for the bound mod.</summary>
public static class ModContextCombat
{
    /// <summary>替换本模组整组战斗回调，释放句柄仅移除本次注册。Replaces this mod's combat callbacks and returns a handle for this registration only.</summary>
    public static IDisposable RegisterCombatHooks(this ModContext mod, Action<CombatHooks> configure)
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (configure == null) throw new ArgumentNullException(nameof(configure));
        var hooks = new CombatHooks(mod.Guid);
        configure(hooks);
        return CombatHooks.Register(hooks);
    }
}
