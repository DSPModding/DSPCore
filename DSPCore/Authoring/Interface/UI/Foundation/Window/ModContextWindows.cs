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

    /// <summary>检查本模组稳定物品键对应的建筑时，先绑定实体再打开窗口，释放句柄即解除绑定。Binds the inspected entity before opening the window for a local stable item key and unregisters on disposal.</summary>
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
