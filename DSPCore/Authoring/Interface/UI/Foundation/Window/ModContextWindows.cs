using System;
using UnityEngine;

namespace DSPCore;

/// <summary>用已绑定的模组身份创建窗口和扩展建筑检查器。Creates windows and extends building inspectors under the bound mod identity.</summary>
public static class ModContextWindows
{
    /// <summary>创建归本模组管理的窗口，稍后调用 Open 显示。Creates a window owned by this mod for a later call to Open.</summary>
    public static T CreateWindow<T>(this ModContext mod, string name, string title = "") where T : UiWindow
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        name = ModContext.RequireText(name, nameof(name));
        try { return UiWindowManager.CreateWindow<T>(mod, name, title); }
        catch (Exception ex)
        {
            UiWindowManager.ReportFailure(mod, name, "creation", ex);
            throw;
        }
    }

    /// <summary>按建筑物品编号绑定检查窗口，释放句柄即解除绑定。Binds an inspection window by building item ID until the handle is disposed.</summary>
    /// <param name="mod">窗口所属的模组。The mod that owns the window.</param>
    /// <param name="itemId">当前游戏中的物品编号，范围为 1 到 11999。The current item ID from 1 through 11999.</param>
    /// <param name="bind">打开前接收窗口、工厂和实体编号。Receives the window, factory and entity ID before opening.</param>
    public static IDisposable BindBuildingWindow<T>(this ModContext mod, int itemId,
        Action<T, PlanetFactory, int> bind) where T : UiWindow
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (bind == null) throw new ArgumentNullException(nameof(bind));
        if (itemId is <= 0 or >= 12000) throw new ArgumentOutOfRangeException(nameof(itemId));
        return BuildingWindowRuntime.RegisterWindow(mod, itemId, bind);
    }

    /// <summary>检查建筑时解析本地或跨模组物品键，释放句柄即解除绑定。Resolves a local or cross-mod item key on inspection until the handle is disposed.</summary>
    /// <param name="mod">窗口所属的模组。The mod that owns the window.</param>
    /// <param name="buildingKey">本地稳定键或 otherMod:key。A local stable key or otherMod:key.</param>
    /// <param name="bind">打开前接收窗口、工厂和实体编号。Receives the window, factory and entity ID before opening.</param>
    public static IDisposable BindBuildingWindow<T>(this ModContext mod, string buildingKey,
        Action<T, PlanetFactory, int> bind) where T : UiWindow
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (bind == null) throw new ArgumentNullException(nameof(bind));
        return BuildingWindowRuntime.RegisterWindow(mod, ModContext.RequireText(buildingKey, nameof(buildingKey)), bind);
    }

    /// <summary>向指定类型的原版建筑检查器挂载子面板，回调可返回卸载操作，释放句柄即注销。Mounts a child panel on a vanilla building inspector with optional cleanup returned by the callback and unregisters on disposal.</summary>
    public static IDisposable BindBuildingInspector<TInspector>(this ModContext mod,
        Func<TInspector, RectTransform, PlanetFactory, int, Action?> mount) where TInspector : ManualBehaviour
    {
        if (mod == null) throw new ArgumentNullException(nameof(mod));
        if (mount == null) throw new ArgumentNullException(nameof(mount));
        return BuildingWindowRuntime.RegisterInspector(mod, mount);
    }
}
