using BepInEx.Configuration;
using DSPCore;

internal static class OptionRegistrationExample
{
    // 对已有配置保留原生类型。Keep the original types for existing entries.
    public static void BindExisting<TMode>(ModContext mod, ConfigEntry<int> rows, ConfigEntry<TMode> mode)
        where TMode : struct, System.Enum
    {
        var settings = mod.OptionsSection("Display").ShowInSettings();
        settings.BindExisting(rows, 1, 6).Tooltip("Display.Rows.Help");
        settings.BindExisting(mode);
    }

    // 卸载时释放订阅。Dispose the returned subscription on unload.
    public static System.IDisposable Register(ModContext mod)
    {
        var settings = mod.OptionsSection("Display").ShowInSettings();
        var rows = settings.BindIntRange("Rows", 3, (1, 6), "Rows shown in the panel.")
            .Tooltip("Display.Rows.Help").CanReset();
        var mode = settings.BindEnum("Mode", ExampleDisplayMode.Normal);
        settings.AddButton("copy-rows", "Example.CopyRows",
            () => UnityEngine.GUIUtility.systemCopyBuffer = rows.Value.ToString());
        return mode.OnChanged(value => rows.Value = value == ExampleDisplayMode.Compact ? 1 : 3);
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

    public static (int AppliedCount, int SkippedCount, System.Collections.Generic.IReadOnlyList<string> SkippedKeys) ImportFromClipboard(string exportedText)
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
