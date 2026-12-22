using System;
using UnityEngine;

namespace DSPCore.Examples;

/// <summary>为本模组的精炼机打开独立窗口，并给原版制造台检查器添加编号。Opens a dedicated refinery window and adds entity numbers to vanilla assembler inspectors.</summary>
public sealed class BuildingWindowExample : IDisposable
{
    private readonly IDisposable refinery;
    private readonly IDisposable assemblers;

    /// <summary>在插件初始化时登记两项独立的绑定。Registers two independent bindings at plugin startup.</summary>
    public BuildingWindowExample(ModContext mod)
    {
        refinery = mod.BindBuildingWindow<RefineryWindow>("refinery", BindRefinery);

        assemblers = mod.BindBuildingInspector<UIAssemblerWindow>((inspector, panel, factory, entityId) =>
        {
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0, 1);
            panel.anchoredPosition = new Vector2(0, 32);
            panel.sizeDelta = new Vector2(260, 30);
            var label = UiPageLayout.AddCenteredText(panel, 0, 0, 260, 30,
                $"{factory.planet.displayName} · #{entityId}", 16, UiTextTone.Body, TextAnchor.MiddleLeft, "entity-id");
            Action refresh = () => label.text = $"{factory.planet.displayName} · #{entityId}";
            RefreshRequested += refresh;
            return () => RefreshRequested -= refresh;
        });
    }

    private static void BindRefinery(RefineryWindow window, PlanetFactory factory, int entityId)
    {
        window.SetTitle($"{factory.planet.displayName} · #{entityId}");
        var root = (RectTransform)window.transform;
        root.sizeDelta = new Vector2(300, 112);
        root.anchoredPosition = new Vector2(0, 260);
        window.AddText(root, 22, 68, $"Item #{factory.entityPool[entityId].protoId}");
    }

    private event Action? RefreshRequested;

    /// <summary>星球改名后由模组刷新挂载的标签。Refreshes the mounted label after the mod renames the planet.</summary>
    public void RefreshPlanetName() => RefreshRequested?.Invoke();

    /// <summary>插件卸载时移除两项绑定。Removes both bindings at plugin shutdown.</summary>
    public void Dispose()
    {
        assemblers.Dispose();
        refinery.Dispose();
    }

    private sealed class RefineryWindow : UiWindow { }
}
