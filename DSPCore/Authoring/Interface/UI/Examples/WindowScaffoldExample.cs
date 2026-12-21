using UnityEngine;

namespace DSPCore.Examples;

/// <summary>
/// 展示如何用 DSPCore UI 框架创建一个自定义窗口。
/// Demonstrates how to create a custom window with the DSPCore UI framework.
/// </summary>
public sealed class WindowScaffoldExample
{
    private readonly OptionEntry<bool> enableFeatureConfig;
    private ExampleWindow? window;

    public WindowScaffoldExample(OptionEntry<bool> enableFeatureConfig)
    {
        this.enableFeatureConfig = enableFeatureConfig;
    }

    /// <summary>
    /// 创建并登记窗口；调用方仍然负责选择合适的打开时机。
    /// Creates and registers the window; the caller still chooses when to open it.
    /// </summary>
    public void CreateWindow(ModContext mod)
    {
        if (window != null && !window.destroyed) return;
        window = mod.CreateWindow<ExampleWindow>("example-window", "Example");
        window.Configure(enableFeatureConfig);
    }

    /// <summary>
    /// 从模组自己的按钮、快捷键或菜单回调里打开窗口。
    /// Opens the window from the mod's own button, key bind, or menu callback.
    /// </summary>
    public void OpenWindow()
    {
        if (window != null && !window.destroyed) window.Open();
    }

    private sealed class ExampleWindow : UiWindow
    {
        public void Configure(OptionEntry<bool> config)
        {
            RectTransform root = GetComponent<RectTransform>();
            var statusRows = new[]
            {
                new UiFormRowDescriptor("Feature", config.Value.ToString()),
                new UiFormRowDescriptor("Owner", "ExampleMod"),
            };

            var layout = GridDsl.Grid(
                rows: [GridDsl.Px(72f), GridDsl.Fr(1f), GridDsl.Px(56f)],
                cols: [GridDsl.Fr(1f)],
                rowGap: UiPageLayout.Gap,
                children:
                [
                    GridDsl.Header("Example", "DSPCore UI scaffold").At(0, 0),
                    GridDsl.ContentCard(rows: [GridDsl.Px(40f), GridDsl.Fr(1f)], children:
                    [
                        GridDsl.CheckBoxNode(config, "Enable", onChanged: value => Debug.Log(value),
                            tooltip: new UiGridTooltip("Enable", "Enable this feature.")).At(0, 0).Name("enable"),
                        GridDsl.FormCard("Initial settings", statusRows).At(1, 0).Margin(4f)
                    ]).At(1, 0).Padding(12f),
                    GridDsl.StatusFooter("Concrete behavior remains in the owning mod.", "Close", Close).At(2, 0)
                ]);

            GridDsl.BuildLayout(this, root, layout);
        }
    }
}
