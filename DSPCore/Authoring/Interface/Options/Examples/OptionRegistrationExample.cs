using BepInEx.Configuration;
using DSPCore;

internal static class OptionRegistrationExample
{
    // 对已有配置保留原生类型。Keep the original types for existing entries.
    public static void BindExisting<TMode>(ModContext mod, ConfigEntry<int> rows, ConfigEntry<TMode> mode)
        where TMode : struct, System.Enum
    {
        var settings = mod.OptionsSection("Display").ForSettingsPage();
        settings.BindExisting(rows, new OptionUi { Tooltip = "Display.Rows.Help" });
        settings.BindExisting(mode);
    }

    public static void Register(ModContext mod)
    {
        var settings = mod.OptionsSection("Example").ForSettingsPage();

        // Short entries register the descriptor and return the current BepInEx config value.
        // Use them for ordinary bool, int, float, and string settings.
        bool enabled = settings.Bool(
            key: "Enabled",
            defaultValue: true,
            description: "Enable example behavior.",
            ui: new OptionUi(
                DisplayName: "Enable Example")
            {
                Order = 10,
                CanReset = true
            });

        OptionEntry<int> rowCount = settings.BindInt(
            key: "Rows",
            defaultValue: 2,
            description: "Example row count.",
            ui: new OptionUi { Tooltip = "Display.Rows.Help" });

        float uiScale = settings.Float(
            key: "UiScale",
            defaultValue: 1.0f,
            description: "Example UI scale.");

        OptionEntry<ExampleDisplayMode> displayMode = settings.BindEnum(
            key: "DisplayMode",
            defaultValue: ExampleDisplayMode.Normal,
            description: "Example display mode.");

        int maxRows = settings.IntRange(
            key: "MaxRows",
            defaultValue: 3,
            description: "Maximum example rows shown in the UI.",
            minimum: 1,
            maximum: 6,
            ui: new OptionUi(
                DisplayName: "Maximum Rows")
            {
                Order = 20,
                CanReset = true
            });

        float opacity = settings.FloatRange(
            key: "Opacity",
            defaultValue: 0.8f,
            description: "Example panel opacity.",
            minimum: 0.2f,
            maximum: 1.0f,
            step: 0.05f);

        string mode = settings.String(
            key: "Mode",
            defaultValue: "Normal",
            description: "Example mode.");
    }

    public static void OpenFromButtonOrKey()
    {
        // Call OpenWindow only from a button, key bind, or custom UI callback after UIRoot exists.
        // Calling it during early plugin startup logs a warning and does not open the vanilla option window.
        Options.OpenWindow();
    }

    public static string ExportForClipboard()
    {
        // ExportText returns a stable machine-readable text block that can be stored,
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
