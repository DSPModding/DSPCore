using BepInEx.Configuration;
using DSPCore;

internal static class OptionRegistrationExample
{
    // 对已有配置保留原生类型。Keep the original types for existing entries.
    public static void BindExisting<TMode>(ModContext mod, ConfigEntry<int> rows, ConfigEntry<TMode> mode)
        where TMode : struct, System.Enum
    {
        var settings = mod.OptionsSection("Display").ShowInSettings();
        settings.BindExisting(rows, new OptionUi { Tooltip = "Display.Rows.Help" });
        settings.BindExisting(mode);
    }

    public static void Register(ModContext mod)
    {
        var page = mod.OptionsPage("Example").ShowInSettings();
        var settings = page.Section("Example");

        // Every Bind* method registers the descriptor and returns a fluent handle.
        // The handle converts implicitly to the current typed value.
        bool enabled = settings.BindBool("Enabled", true, "Enable example behavior.")
            .DisplayName("Enable Example")
            .Tooltip("Example toggle tooltip.")
            .Order(10)
            .CanReset();

        OptionEntry<int> rowCount = settings.BindInt("Rows", 2, "Example row count.")
            .Tooltip("Display.Rows.Help");

        // 点击即复制已生效的行数。Copy the applied row count on click.
        settings.AddButton("copy-rows", "Example.CopyRows",
            () => UnityEngine.GUIUtility.systemCopyBuffer = rowCount.Value.ToString());

        float uiScale = settings.BindFloat("UiScale", 1.0f, "Example UI scale.");

        OptionEntry<ExampleDisplayMode> displayMode = settings.BindEnum(
            "DisplayMode",
            ExampleDisplayMode.Normal,
            "Example display mode.");

        int maxRows = settings.BindIntRange(
                "MaxRows",
                3,
                "Maximum example rows shown in the UI.",
                1,
                6)
            .DisplayName("Maximum Rows")
            .Order(20)
            .CanReset();

        float opacity = settings.BindFloatRange(
            "Opacity",
            0.8f,
            "Example panel opacity.",
            0.2f,
            1.0f,
            0.05f);

        string mode = settings.BindString("Mode", "Normal", "Example mode.");

        var pattern = settings.BindChoice("Pattern", "auto", new[]
            {
                new OptionChoice("auto", "Automatic"),
                new OptionChoice("manual", "Manual")
            }, "Example processing pattern.")
            .EnabledWhen(() => !Multiplayer.IsMultiplayerActive)
            .VisibleWhen(() => true)
            .ReadOnlyWhen(() => false)
            .ShowInSettings(displayName: "Processing Pattern", order: 30, canReset: true);

        pattern.OnChanged(value => rowCount.Value = value == "manual" ? 2 : 1);
    }

    public static void OpenFromButtonOrKey()
    {
        // Call OpenWindow only from a button, key bind, or custom UI callback after UIRoot exists.
        // Calling it during early plugin startup logs a warning and does not open the vanilla option window.
        Options.OpenWindow();
    }

    public static string ExportForClipboard()
    {
        // ExportText returns a machine-readable text block that can be stored,
        // copied, or passed back to Options.ImportText later.
        return Options.ExportText();
    }

    public static OptionImportReport ImportFromClipboard(string exportedText)
    {
        // ImportText only applies values for currently registered and bound options.
        // Unknown lines and unavailable config entries are reported instead of being ignored.
        return Options.ImportText(exportedText);
    }

    private enum ExampleDisplayMode
    {
        Compact,
        Normal,
        Detailed
    }
}
